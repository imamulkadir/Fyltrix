using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Fyltrix.Core;

/// <summary>Shell icons and type names ("Microsoft Edge PDF Document"), cached per extension.</summary>
public static class ShellInfo
{
    // Used from folder listings on background threads, so the caches are locked. Bounded: most keys are an extension (a few
    // hundred at most), but .exe/.lnk/.ico/.url icons are per file, which would otherwise grow with every folder visited.
    private static readonly Dictionary<string, ImageSource?> IconCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> TypeCache = new(StringComparer.OrdinalIgnoreCase);
    internal const int MaxIcons = 3000, MaxTypes = 2000;
    internal static bool UsesPerFileIcon(string path) => PerFileIcon.Contains(Path.GetExtension(path));

    internal static int CachedIcons { get { lock (IconCache) return IconCache.Count; } }
    private static readonly HashSet<string> PerFileIcon = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".lnk", ".ico", ".url", ".cpl", ".msc", ".appref-ms" };

    /// <summary>Windows' first icon calls in a process fail when several threads make them at once (tabs reopened at startup), so
    /// icons and names by type are asked for one at a time. They don't touch the disk, so nobody waits long.</summary>
    private static readonly object ShellGate = new();

    /// <param name="assumeType">Use the generic icon for the extension (for items that don't exist on disk, e.g. archive entries or New-menu templates).</param>
    public static ImageSource? Icon(string path, bool isDirectory, bool large = false, bool assumeType = false)
    {
        string key;
        bool useAttributes;
        if (isDirectory)
        {
            bool isRoot = !assumeType && Path.GetPathRoot(path)?.TrimEnd('\\').Length == path.TrimEnd('\\').Length;
            key = isRoot ? "drive:" + path : "<dir>";
            useAttributes = !isRoot;
        }
        else
        {
            var ext = Path.GetExtension(path);
            if (PerFileIcon.Contains(ext) && !assumeType) { key = path; useAttributes = false; }
            else { key = ext.Length == 0 ? "<noext>" : ext; useAttributes = true; }
        }
        key = (large ? "L|" : "S|") + key;
        lock (IconCache) if (IconCache.TryGetValue(key, out var cached)) return cached;

        if (useAttributes)
            lock (ShellGate)
            {
                lock (IconCache) if (IconCache.TryGetValue(key, out var meanwhile)) return meanwhile;
                return Fetch(path, isDirectory, large, true) is { } found ? Keep(key, found) : null; // a failure is not remembered: the next row asks again
            }
        // a file's own icon may be slow (a shortcut to a network folder): not one at a time, but only once Windows' icons work
        Icon("folder", true, large, assumeType: true);
        return Keep(key, Fetch(path, isDirectory, large, false));
    }

    private static ImageSource? Keep(string key, ImageSource? img)
    {
        lock (IconCache)
        {
            if (IconCache.Count >= MaxIcons) IconCache.Clear(); // rebuilt on demand (each icon is one quick shell call)
            IconCache[key] = img;
        }
        return img;
    }

    private static ImageSource? Fetch(string path, bool isDirectory, bool large, bool useAttributes)
    {
        ImageSource? img = null;
        try
        {
            var info = new Native.SHFILEINFO();
            uint flags = Native.SHGFI_ICON | (large ? Native.SHGFI_LARGEICON : Native.SHGFI_SMALLICON);
            if (useAttributes) flags |= Native.SHGFI_USEFILEATTRIBUTES;
            uint attrs = isDirectory ? Native.FILE_ATTRIBUTE_DIRECTORY : Native.FILE_ATTRIBUTE_NORMAL;
            var res = Native.SHGetFileInfo(path, attrs, ref info, (uint)Marshal.SizeOf<Native.SHFILEINFO>(), flags);
            if (res != IntPtr.Zero && info.hIcon != IntPtr.Zero)
            {
                try
                {
                    var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    img = src;
                }
                finally { Native.DestroyIcon(info.hIcon); }
            }
        }
        catch { /* no icon */ }
        return img;
    }

    public static string TypeName(string path, bool isDirectory)
    {
        if (isDirectory) return "File folder";
        var ext = Path.GetExtension(path);
        lock (TypeCache) if (TypeCache.TryGetValue(ext, out var t)) return t;
        string name = "";
        try
        {
            var info = new Native.SHFILEINFO();
            lock (ShellGate) Native.SHGetFileInfo(string.IsNullOrEmpty(ext) ? "file" : "file" + ext, Native.FILE_ATTRIBUTE_NORMAL, ref info,
                (uint)Marshal.SizeOf<Native.SHFILEINFO>(), Native.SHGFI_TYPENAME | Native.SHGFI_USEFILEATTRIBUTES);
            name = info.szTypeName ?? "";
        }
        catch { }
        if (string.IsNullOrWhiteSpace(name))
            return string.IsNullOrEmpty(ext) ? "File" : ext.TrimStart('.').ToUpperInvariant() + " File"; // not remembered: Windows may answer next time
        lock (TypeCache)
        {
            if (TypeCache.Count >= MaxTypes) TypeCache.Clear();
            TypeCache[ext] = name;
        }
        return name;
    }
}
