using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Fyltrix.Core;

/// <summary>One item of "Send to → Desktop (create shortcut)": the shortcut created, or why it couldn't be.</summary>
public sealed record ShortcutResult(string Source, string? Created, string? Error);

/// <summary>
/// "Send to → Desktop (create shortcut)", as File Explorer does it: a real Windows shortcut (.lnk, written through the
/// Shell's own IShellLink/IPersistFile) on the user's actual Desktop (resolved with the Known Folder API, so OneDrive
/// and redirected desktops work). The originals are only read. Existing desktop items are never replaced: each shortcut
/// gets a free name ("Report - Shortcut.lnk", "Report - Shortcut (2).lnk"…). Each link is read back and kept only when it
/// points exactly at its original. Call from an STA thread (Fyltrix uses its shell thread).
/// </summary>
public static class DesktopShortcuts
{
    /// <summary>Tests: the Desktop folder to use instead of the real one (never the owner's Desktop in automated tests).</summary>
    internal static Func<string?>? DesktopForTest;

    /// <summary>The current user's Desktop folder (FOLDERID_Desktop), or null when Windows can't provide one.</summary>
    public static string? DesktopFolder()
    {
        if (DesktopForTest is { } test) return test();
        try
        {
            var id = new Guid("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"); // FOLDERID_Desktop
            if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var path) == 0 && !string.IsNullOrEmpty(path)) return path;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
        var fallback = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        return fallback.Length > 0 ? fallback : null;
    }

    /// <summary>The shortcut's file name, as Windows names it: "Report - Shortcut.lnk" for a file or folder; a shortcut
    /// is sent as itself ("App.lnk"), without a second " - Shortcut".</summary>
    public static string ShortcutFileName(string source, bool isDirectory)
    {
        var name = Path.GetFileName(source.TrimEnd('\\', '/'));
        if (!isDirectory && Path.GetExtension(name).Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return name;
        var stem = isDirectory ? name : Path.GetFileNameWithoutExtension(name);
        if (stem.Length == 0) stem = name; // ".gitignore"
        return stem + " - Shortcut.lnk";
    }

    /// <summary>Creates one shortcut per source, in order, in <paramref name="desktop"/>. Each item succeeds or fails on
    /// its own; nothing is overwritten and nothing already created is removed because a later item failed.</summary>
    public static List<ShortcutResult> Create(IEnumerable<string> sources, string desktop)
    {
        var results = new List<ShortcutResult>();
        foreach (var source in sources)
        {
            string? reserved = null;
            try
            {
                bool isDir = Directory.Exists(source);
                if (!isDir && !File.Exists(source)) { results.Add(new(source, null, "it no longer exists")); continue; }
                if (!Directory.Exists(desktop)) { results.Add(new(source, null, "the Desktop folder couldn't be found")); continue; }
                bool isLink = !isDir && Path.GetExtension(source).Equals(".lnk", StringComparison.OrdinalIgnoreCase);
                reserved = Reserve(desktop, ShortcutFileName(source, isDir));
                if (isLink) CloneLink(source, reserved);
                else WriteLink(source, reserved, workingDirectory: isDir ? null : Path.GetDirectoryName(source));
                // Keep it only when Windows reads back exactly this target (a path Windows can't store would be cut short).
                if (!isLink && !string.Equals(Read(reserved).Target, source, StringComparison.OrdinalIgnoreCase))
                    throw new PathTooLongException("its path is too long for a Windows shortcut");
                results.Add(new(source, reserved, null));
                reserved = null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException or ArgumentException or NotSupportedException)
            {
                // Windows shortcuts store paths up to MAX_PATH: a longer one is refused by the Shell
                results.Add(new(source, null, source.Length >= 260 && ex is COMException or ArgumentException or PathTooLongException
                    ? "its path is too long for a Windows shortcut" : Explain(ex)));
            }
            finally
            {
                if (reserved != null) try { File.Delete(reserved); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
        return results;
    }

    private static string Explain(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "Fyltrix isn't allowed to create files on the Desktop",
        PathTooLongException p when p.Message.StartsWith("its ") => p.Message,
        PathTooLongException => "its path is too long for a Windows shortcut",
        COMException c when (uint)c.HResult == 0x80070005 => "Fyltrix isn't allowed to create files on the Desktop",
        COMException => "Windows couldn't create the shortcut",
        _ => ex.Message.TrimEnd('.'),
    };

    /// <summary>Claims a free name by creating the file exclusively (so a name taken meanwhile is never overwritten).</summary>
    private static string Reserve(string desktop, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        for (int i = 1; i < 10000; i++)
        {
            var path = Path.Combine(desktop, i == 1 ? fileName : $"{stem} ({i}).lnk");
            if (File.Exists(path) || Directory.Exists(path)) continue;
            try { using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { } return path; }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path)) { } // taken meanwhile: next number
        }
        throw new IOException("no free shortcut name was found");
    }

    private static void WriteLink(string target, string linkPath, string? workingDirectory)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            var shell = (IShellLinkW)link;
            shell.SetPath(target);
            if (!string.IsNullOrEmpty(workingDirectory)) shell.SetWorkingDirectory(workingDirectory);
            ((IPersistFile)link).Save(linkPath, true);
        }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }
    }

    /// <summary>A shortcut sent to the Desktop: the same link (target, arguments, folder, icon), saved under the new name.
    /// It is not resolved, so a broken shortcut stays as it was rather than being "repaired" to another file.</summary>
    private static void CloneLink(string source, string linkPath)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            ((IPersistFile)link).Load(source, 0 /* STGM_READ */);
            ((IPersistFile)link).Save(linkPath, true);
        }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }
    }

    /// <summary>A shortcut's stored target and working folder (read without resolving).</summary>
    internal static (string? Target, string? WorkingDirectory) Read(string linkPath)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            ((IPersistFile)link).Load(linkPath, 0);
            var shell = (IShellLinkW)link;
            var target = new StringBuilder(32768); shell.GetPath(target, target.Capacity, IntPtr.Zero, 0x4 /* SLGP_RAWPATH */);
            var dir = new StringBuilder(32768); shell.GetWorkingDirectory(dir, dir.Capacity);
            return (target.Length == 0 ? null : target.ToString(), dir.Length == 0 ? null : dir.ToString());
        }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, [MarshalAs(UnmanagedType.LPWStr)] out string path);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    internal class ShellLinkCoClass { }

    // The complete IShellLinkW vtable, in order (members are called by slot).
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    internal interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
