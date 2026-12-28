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
    /// <summary>Windows' icons by path; null when Windows has none. Kept for the session: they rarely change.</summary>
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    internal static bool TryGetWindows(string path, out ImageSource? icon) => Cache.TryGetValue(path, out icon);

    /// <summary>Loads Windows' icons for these places off the UI thread: a network folder can take seconds to answer.</summary>
    internal static Task LoadWindowsAsync(IReadOnlyList<string> paths) => FileOps.RunOnShellThreadAsync(() =>
    {
        foreach (var path in paths)
            Cache.GetOrAdd(path, p =>
            {
                try { return ShellThumbnails.GetIcon(p == FolderView.ThisPC ? ThisPCShellName : p, 32); }
                catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
            });
        return true;
    });
}
