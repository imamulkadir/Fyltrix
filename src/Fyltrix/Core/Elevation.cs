using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Fyltrix.Core;

/// <summary>
/// "Run as administrator", as File Explorer offers it: only for file types that register Windows' <c>runas</c> shell
/// verb (programs, batch files, management consoles, Control Panel items…), and for shortcuts whose target does. The
/// launch goes through ShellExecuteEx with that verb, so Windows shows its normal UAC consent or credential prompt and
/// applies a shortcut's own arguments and working folder. Fyltrix itself is never elevated, and nothing runs without
/// the user's explicit choice.
/// </summary>
public static class Elevation
{
    private const uint ASSOCSTR_COMMAND = 1;
    private const int S_OK = 0, S_FALSE = 1;
    /// <summary>Associations change rarely (installs/uninstalls); a short cache keeps context menus instant while still
    /// noticing such changes.</summary>
    internal static TimeSpan CacheLifetime = TimeSpan.FromMinutes(2);
    private static readonly Dictionary<string, (bool HasVerb, DateTime At)> Verbs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();

    /// <summary>True when Windows can run <paramref name="path"/> elevated (a single existing file whose type, or whose
    /// shortcut target's type, registers the <c>runas</c> verb). Folders, documents, broken shortcuts and shortcuts to
    /// non-programs return false.</summary>
    public static bool CanRunAsAdministrator(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            var extension = Path.GetExtension(path);
            if (extension.Length == 0) return false;
            if (!extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase)) return HasRunAsVerb(extension);
            var target = ShortcutTarget(path);
            if (string.IsNullOrEmpty(target) || !File.Exists(target)) return false; // broken shortcut, folder, URL or packaged app
            var targetExtension = Path.GetExtension(target);
            return targetExtension.Length > 0 && !targetExtension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) && HasRunAsVerb(targetExtension);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
    }

    /// <summary>Whether the file type registers the <c>runas</c> verb (looked up through Windows' association API).</summary>
    internal static bool HasRunAsVerb(string extension)
    {
        lock (Gate)
            if (Verbs.TryGetValue(extension, out var cached) && DateTime.UtcNow - cached.At < CacheLifetime) return cached.HasVerb;
        uint length = 0;
        int hr = Native.AssocQueryString(0, ASSOCSTR_COMMAND, extension, "runas", null, ref length);
        bool has = (hr == S_OK || hr == S_FALSE) && length > 1;
        lock (Gate) Verbs[extension] = (has, DateTime.UtcNow);
        return has;
    }

    /// <summary>The file a shortcut points to, read without resolving or searching (no UI, no network lookups).
    /// Null for shortcuts to non-files (packaged apps, special folders, URLs) or unreadable shortcuts.</summary>
    internal static string? ShortcutTarget(string shortcut)
    {
        object? link = null;
        try
        {
            link = new ShellLinkCoClass();
            ((IPersistFile)link).Load(shortcut, 0 /* STGM_READ */);
            var buffer = new StringBuilder(32768);
            ((IShellLinkW)link).GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0);
            var target = buffer.ToString();
            return target.Length == 0 ? null : Environment.ExpandEnvironmentVariables(target);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException or InvalidCastException or ArgumentException) { return null; }
        finally { if (link != null) Marshal.FinalReleaseComObject(link); }
    }

    public const int ErrorCancelled = 1223; // the user declined the UAC prompt

    /// <summary>Asks Windows to run <paramref name="path"/> elevated (it shows the UAC prompt). Returns 0 on success, or
    /// the Win32 error (e.g. <see cref="ErrorCancelled"/> when the user declined).</summary>
    public static int RunAsAdministrator(string path, IntPtr owner)
    {
        var info = new Native.SHELLEXECUTEINFO
        {
            cbSize = Marshal.SizeOf<Native.SHELLEXECUTEINFO>(),
            fMask = SEE_MASK_NOASYNC | SEE_MASK_FLAG_NO_UI,
            hwnd = owner,
            lpVerb = "runas",
            lpFile = path,
            // A program starts in its own folder, as from Explorer; a shortcut supplies its own working folder.
            lpDirectory = Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase) ? null : Path.GetDirectoryName(path),
            nShow = SW_SHOWNORMAL,
        };
        return Native.ShellExecuteEx(ref info) ? 0 : Marshal.GetLastWin32Error();
    }

    /// <summary>A short, non-technical explanation of a failed elevated launch.</summary>
    public static string Explain(int error) => error switch
    {
        2 or 3 => "the program or the shortcut's target can't be found",
        5 => "access was denied",
        1155 or 1156 => "Windows has no administrator launch for this file type",
        1260 => "it is blocked by a policy on this PC",
        _ => $"Windows reported error {error}",
    };

    private const uint SEE_MASK_NOASYNC = 0x00000100, SEE_MASK_FLAG_NO_UI = 0x00000400;
    private const int SW_SHOWNORMAL = 1;

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        // (remaining IShellLinkW members are not used)
    }
}
