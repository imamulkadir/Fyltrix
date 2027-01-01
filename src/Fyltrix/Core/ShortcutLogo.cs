using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;

namespace Fyltrix.Core;

/// <summary>
/// Keeps the logo of Fyltrix's own shortcuts and taskbar pins up to date. They took it from the launcher, which an update never
/// replaces, and Windows goes on showing a remembered icon as long as the file has the same name. So the logo is kept in a file
/// of its own whose name changes with the picture, and the shortcuts point to it.
/// Only the icon of a shortcut is written, only if it opens this installed copy, and never an icon the user has chosen.
/// </summary>
internal static class ShortcutLogo
{
    /// <summary>Writes the logo file if it isn't there. Returns its path, or null when that isn't possible.</summary>
    public static string? EnsureFile(string folder, byte[] logo)
    {
        var path = Path.Combine(folder, FileName(logo));
        try
        {
            if (IsComplete(path, logo)) return path;
            Directory.CreateDirectory(folder);
            var temp = Path.Combine(folder, Path.GetRandomFileName());
            try
            {
                File.WriteAllBytes(temp, logo);
                File.Move(temp, path, overwrite: true); // never half a file under the final name
            }
            finally { File.Delete(temp); }
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (IsComplete(path, logo)) return path; // another Fyltrix was faster
            Diagnostics.Log("Logo file", ex);
            return null;
        }
    }

    /// <summary>The logo file if it is already there.</summary>
    public static string? Existing(string folder, byte[] logo) => Path.Combine(folder, FileName(logo)) is var path && IsComplete(path, logo) ? path : null;

    internal static string FileName(byte[] logo) => "Fyltrix-" + Convert.ToHexString(SHA256.HashData(logo))[..12].ToLowerInvariant() + ".ico";

    private static bool IsComplete(string path, byte[] logo)
    {
        try { return new FileInfo(path) is { Exists: true } file && file.Length == logo.Length; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>The places of this user's own shortcuts: Start menu, Desktop and what is pinned to the taskbar.</summary>
    public static IEnumerable<string> Folders()
    {
        var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        if (programs.Length > 0) { yield return Path.Combine(programs, ProductBranding.Name); yield return programs; }
        if (DesktopShortcuts.DesktopFolder() is { } desktop) yield return desktop;
        var data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (data.Length > 0) yield return Path.Combine(data, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    }

    /// <summary>Points the shortcuts of this copy to the logo file. Returns those that were changed. Call from an STA thread.</summary>
    /// <param name="root">The folder of the installed copy, with the launcher in it.</param>
    public static List<string> Update(IEnumerable<string> folders, string root, string logoFile)
    {
        var changed = new List<string>();
        foreach (var folder in folders)
        {
            string[] links;
            try { links = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.lnk") : Array.Empty<string>(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var link in links)
                try { if (UpdateOne(link, root, logoFile)) changed.Add(link); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or ArgumentException or InvalidCastException)
                {
                    Diagnostics.Info("Shortcut logo", ex.GetType().Name + ": " + ex.Message, link);
                }
        }
        return changed;
    }

    private static bool UpdateOne(string path, string root, string logoFile)
    {
        var before = Read(path);
        if (!IsThisCopy(before.Target, root) || !IsOurs(before.Icon, root, Path.GetDirectoryName(logoFile)!)) return false;
        if (before.Icon.Equals(logoFile, StringComparison.OrdinalIgnoreCase) && before.Index == 0) return false;

        var original = File.ReadAllBytes(path);
        object? link = null;
        try
        {
            link = new DesktopShortcuts.ShellLinkCoClass();
            ((IPersistFile)link).Load(path, 2 /* STGM_READWRITE */);
            ((DesktopShortcuts.IShellLinkW)link).SetIconLocation(logoFile, 0);
            ((IPersistFile)link).Save(path, true);
        }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }

        var after = Read(path);
        if (after != before with { Icon = logoFile, Index = 0 })
        {
            File.WriteAllBytes(path, original); // anything else about it must not change
            throw new IOException("the shortcut did not keep its other settings and was put back");
        }
        SHChangeNotify(0x2000 /* SHCNE_UPDATEITEM */, 0x0005 /* SHCNF_PATHW */, path, IntPtr.Zero);
        return true;
    }

    internal sealed record Link(string Target, string Arguments, string Folder, string Icon, int Index);

    internal static Link Read(string path)
    {
        object? link = null;
        try
        {
            link = new DesktopShortcuts.ShellLinkCoClass();
            ((IPersistFile)link).Load(path, 0);
            var shell = (DesktopShortcuts.IShellLinkW)link;
            string Text(Action<StringBuilder> get) { var b = new StringBuilder(4096); get(b); return b.ToString(); }
            int index = 0;
            return new Link(Text(b => shell.GetPath(b, b.Capacity, IntPtr.Zero, 0x4 /* SLGP_RAWPATH */)), Text(b => shell.GetArguments(b, b.Capacity)),
                Text(b => shell.GetWorkingDirectory(b, b.Capacity)), Text(b => shell.GetIconLocation(b, b.Capacity, out index)), index);
        }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }
    }

    /// <summary>True when one of the shortcuts opens something in this folder, or has its icon from there. Call from an STA thread.</summary>
    internal static bool PointsInto(IEnumerable<string> folders, string folder)
    {
        folder = Full(folder) + "\\";
        foreach (var place in folders.Where(Directory.Exists))
            foreach (var link in Directory.GetFiles(place, "*.lnk"))
                try { var l = Read(link); if (new[] { l.Target, l.Icon }.Any(p => p.Length > 0 && Full(p).StartsWith(folder, StringComparison.OrdinalIgnoreCase))) return true; }
                catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or NotSupportedException) { } // not a shortcut that can be read, so none of ours
        return false;
    }

    /// <summary>The launcher, or the program of one of its versions: old pins open that.</summary>
    private static bool IsThisCopy(string target, string root)
    {
        if (target.Length == 0) return false;
        target = Full(target);
        root = Full(root);
        if (!Path.GetFileName(target).Equals("Fyltrix.exe", StringComparison.OrdinalIgnoreCase)) return false;
        var folder = Path.GetDirectoryName(target) ?? "";
        return folder.Equals(root, StringComparison.OrdinalIgnoreCase)
            || Path.GetFileName(folder).StartsWith("app-", StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetDirectoryName(folder), root, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>No icon of its own, one from this copy, or an earlier logo file. Anything else is the user's choice.</summary>
    private static bool IsOurs(string icon, string root, string logoFolder)
    {
        if (icon.Length == 0) return true;
        icon = Full(icon);
        return IsThisCopy(icon, root) || string.Equals(Path.GetDirectoryName(icon), Full(logoFolder), StringComparison.OrdinalIgnoreCase)
            && Path.GetFileName(icon).StartsWith("Fyltrix-", StringComparison.OrdinalIgnoreCase);
    }

    private static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)));

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern void SHChangeNotify(int what, uint flags, string item, IntPtr other);
}
