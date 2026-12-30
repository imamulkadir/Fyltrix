using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Fyltrix.Core;

/// <summary>
/// The icon of the program Windows opens a file type with (Details rows show it for PDFs and videos). Read through
/// Windows' association API only: nothing is launched. Desktop programs give their .exe icon; Store apps give their
/// registered logo. When no specific program can be found (no default set, the "Open with" picker, a generic host),
/// the answer is null and the caller keeps the file-type icon.
/// </summary>
public static class OpeningApp
{
    private const uint ASSOCF_NOTRUNCATE = 0x20, ASSOCF_INIT_IGNOREUNKNOWN = 0x400;
    private const uint ASSOCSTR_EXECUTABLE = 2, ASSOCSTR_APPICONREFERENCE = 23;
    private const int S_OK = 0;
    /// <summary>Associations change rarely (a new default app); a short cache keeps rows instant while noticing that.</summary>
    internal static TimeSpan CacheLifetime = TimeSpan.FromMinutes(2);
    /// <summary>Tests: replaces the lookup (extension → icon, or null for "no specific program").</summary>
    internal static Func<string, ImageSource?>? IconForTest;
    private static readonly Dictionary<string, (ImageSource? Icon, DateTime At)> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();
    // Hosts that stand for "no specific program" (the picker, or a generic launcher): their icon would mislead.
    private static readonly HashSet<string> GenericHosts = new(StringComparer.OrdinalIgnoreCase)
        { "OpenWith.exe", "rundll32.exe", "dllhost.exe", "explorer.exe", "cmd.exe", "LaunchWinApp.exe", "ApplicationFrameHost.exe" };

    /// <summary>The opening program's small icon for files with <paramref name="extension"/> (".pdf"), or null.</summary>
    public static ImageSource? Icon(string extension)
    {
        if (extension.Length < 2) return null;
        if (IconForTest is { } test) return test(extension);
        lock (Gate)
            if (Cache.TryGetValue(extension, out var hit) && DateTime.UtcNow - hit.At < CacheLifetime) return hit.Icon;
        ImageSource? icon = null;
        try { icon = Lookup(extension); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                      or COMException or InvalidOperationException or FileFormatException) { icon = null; }
        lock (Gate) Cache[extension] = (icon, DateTime.UtcNow);
        return icon;
    }

    /// <summary>Programs known to play from an address. Others would get something they take for a file name.</summary>
    private static readonly string[] Players = ["potplayer", "vlc", "mpc-hc", "mpc-be", "mpv", "smplayer", "kmplayer", "gom", "wmplayer"];

    /// <summary>The player files of this type open with, when it can play from an address.</summary>
    internal static (string Name, string Program)? Player(string extension)
    {
        if (PlayerForTest is { } test) return test(extension);
        var exe = extension.Length < 2 ? null : Query(ASSOCSTR_EXECUTABLE, extension);
        return exe != null && Players.Any(p => Path.GetFileName(exe).StartsWith(p, StringComparison.OrdinalIgnoreCase)) && File.Exists(exe) ? (NameOf(exe), exe) : null;
    }

    /// <summary>VLC, when it is installed without being the default.</summary>
    internal static (string Name, string Program)? Vlc()
    {
        if (PlayerForTest != null) return null;
        using var vlc = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\vlc.exe");
        return (vlc?.GetValue("") as string)?.Trim('"') is { } exe && File.Exists(exe) ? ("VLC", exe) : null;
    }

    private static string NameOf(string exe)
    {
        var file = Path.GetFileName(exe);
        if (file.StartsWith("PotPlayer", StringComparison.OrdinalIgnoreCase)) return "PotPlayer";
        if (file.Equals("vlc.exe", StringComparison.OrdinalIgnoreCase)) return "VLC";
        var name = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).ProductName?.Trim();
        return string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(exe) : name;
    }
    internal static Func<string, (string, string)?>? PlayerForTest;

    private static ImageSource? Lookup(string extension)
    {
        var exe = Query(ASSOCSTR_EXECUTABLE, extension);
        if (exe != null && !GenericHosts.Contains(Path.GetFileName(exe))
            && !exe.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) && File.Exists(exe))
            return ShellInfo.Icon(exe, false);
        // A Store app (or an app registered by reference): its logo, resolved by Windows to an image file in the package.
        if (Query(ASSOCSTR_APPICONREFERENCE, extension) is { } reference && reference.StartsWith('@'))
        {
            var buffer = new char[1024];
            if (SHLoadIndirectString(reference, buffer, (uint)buffer.Length, IntPtr.Zero) == S_OK)
            {
                var file = new string(buffer, 0, Array.IndexOf(buffer, '\0') is var n and >= 0 ? n : buffer.Length);
                if (file.Length > 0 && File.Exists(file) && Path.GetExtension(file).ToLowerInvariant() is ".png" or ".ico" or ".jpg" or ".bmp")
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 48; // small, sharp at 16 px up to 300 % scaling
                    bmp.UriSource = new Uri(file);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
        }
        return null;
    }

    private static string? Query(uint what, string extension)
    {
        uint length = 0;
        uint flags = ASSOCF_NOTRUNCATE | ASSOCF_INIT_IGNOREUNKNOWN;
        int hr = Native.AssocQueryString(flags, what, extension, null, null, ref length);
        if ((hr != S_OK && hr != 1) || length <= 1 || length > 32768) return null;
        var buffer = new char[length];
        if (Native.AssocQueryString(flags, what, extension, null, buffer, ref length) != S_OK) return null;
        var text = new string(buffer, 0, (int)Math.Max(0, length - 1)).TrimEnd('\0').Trim();
        return text.Length == 0 ? null : Environment.ExpandEnvironmentVariables(text.Trim('"'));
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string pszSource, [Out] char[] pszOutBuf, uint cchOutBuf, IntPtr ppvReserved);
}
