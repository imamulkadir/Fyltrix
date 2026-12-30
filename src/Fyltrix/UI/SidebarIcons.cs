using System.Collections.Concurrent;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.Core.Media;

namespace Fyltrix.UI;

/// <summary>The sidebar's icon colours (Settings → Sidebar).</summary>
internal static class SidebarIcons
{
    /// <summary>The colour of a line icon in the multicolour style: one per kind of place, so they are told apart at a glance.</summary>
    internal static string Colour(string glyph, string themeColour)
    {
        if (glyph == LocationIcons.Favourite) return "IconGold";
        if (glyph == LocationIcons.Recent) return "IconSlate";
        if (glyph == LocationIcons.Drive) return "IconSlate";
        if (glyph == LocationIcons.ThisPC) return "IconBlue";
        if (glyph == LocationIcons.Tag) return "IconTeal";
        return LocationIcons.QuickAccess().FirstOrDefault(p => p.Glyph == glyph)?.Name switch
        {
            "Home" => "IconOrange", "Desktop" => "IconTeal", "Downloads" => "IconGreen", "Documents" => "IconBlue",
            "Pictures" => "IconPurple", "Music" => "IconPink", "Videos" => "IconRed",
            _ => themeColour,
        };
    }

    private const string ThisPCShellName = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    /// <summary>Windows 11's Home. The user's own folder, which Home opens, has only the icon of any folder.</summary>
    private const string HomeShellName = "::{F874310E-B6B7-47DC-BC84-B9E6B38F5903}";
    private static readonly string HomePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    /// <summary>Windows' icons by path; null when Windows has none. Kept for the session: they rarely change.</summary>
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    internal static bool TryGetWindows(string path, out ImageSource? icon) => Cache.TryGetValue(path, out icon);

    /// <summary>Loads Windows' icons for these places off the UI thread: a network folder can take seconds to answer.</summary>
    internal static Task LoadWindowsAsync(IReadOnlyList<string> paths) => FileOps.RunOnShellThreadAsync(() =>
    {
        foreach (var path in paths)
            Cache.GetOrAdd(path, p =>
            {
                if (Core.Web.WebFolder.Is(p)) return null; // Windows would give the browser's
                if (AppSettings.SameFolder(p, HomePath)) return ShellThumbnails.GetIcon(HomeShellName, 32); // none before Windows 11: then the line icon of a house
                try { return ShellThumbnails.GetIcon(p == FolderView.ThisPC ? ThisPCShellName : p, 32); }
                catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
            });
        return true;
    });
}
