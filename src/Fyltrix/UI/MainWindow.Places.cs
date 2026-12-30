using Fyltrix.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>Favourites and Recent: add, remove one, clear all. Only Fyltrix' own lists change — never the folders.</summary>
public sealed partial class MainWindow
{
    private Button? _favButton;

    internal bool IsFavourite(string path) => Settings.Favourites.Any(f => Core.AppSettings.SameFolder(f, path));

    private void ToggleFavourite(string path)
    {
        if (IsFavourite(path)) RemoveFavourite(path);
        else AddFavourite(path);
    }

    internal void RemoveFavourite(string path)
    {
        if (Settings.Favourites.RemoveAll(f => Core.AppSettings.SameFolder(f, path)) == 0) return;
        Settings.Save();
        PlacesChanged();
        SetStatus($"Removed '{Path.GetFileName(path.TrimEnd('\\'))}' from Favourites (the folder itself is unchanged).");
    }

    internal void ClearFavourites(bool confirm = true)
    {
        if (Settings.Favourites.Count == 0) return;
        if (confirm && !Dialogs.Confirm(this, "Clear Favourites",
                $"Remove all {Settings.Favourites.Count} favourites?\n\nOnly the list is cleared; the folders themselves are not touched.")) return;
        Settings.Favourites.Clear();
        Settings.Save();
        PlacesChanged();
        SetStatus("Favourites cleared.");
    }

    internal void RemoveRecent(string path)
    {
        if (Settings.RecentFolders.RemoveAll(f => Core.AppSettings.SameFolder(f, path)) == 0) return;
        Settings.Save();
        PlacesChanged();
    }

    internal void ClearRecent(bool confirm = true)
    {
        if (Settings.RecentFolders.Count == 0) return;
        if (confirm && !Dialogs.Confirm(this, "Clear Recent", $"Clear the list of recent folders?\n\nOnly {ProductBranding.Name}'s history is cleared; no files or folders are touched.")) return;
        Settings.RecentFolders.Clear();
        Settings.Save();
        PlacesChanged();
        SetStatus("Recent cleared.");
    }

    /// <summary>Favourites or Recent changed: redraw the sidebar and the toolbar star.</summary>
    private void PlacesChanged()
    {
        RebuildSidebar();
        UpdateFavouriteButton();
        FollowIndexSettings();
    }

    /// <summary>The toolbar star is filled (and removes) when the open folder is a favourite, outlined (and adds) otherwise.</summary>
    private void UpdateFavouriteButton()
    {
        if (_favButton == null) return;
        var path = View?.CurrentPath;
        bool canFavourite = View != null && !View.IsThisPC && !View.IsSearchResults && !View.IsArchive;
        bool on = canFavourite && IsFavourite(path!);
        _favButton.IsEnabled = canFavourite;
        if (_favButton.Content is StackPanel { Children: [TextBlock icon, ..] })
        {
            icon.Text = on ? LocationIcons.Favourite : LocationIcons.FavouriteOutline;
            icon.Foreground = Theme.Brush(on ? LocationIcons.Brush : "Fg1");
        }
        _favButton.ToolTip = on ? "Remove this folder from Favourites" : "Add this folder to Favourites";
    }

    internal Button? FavouriteButton => _favButton;

    // ---------- benchmark / test hooks ----------
    internal Preview.PreviewPane PreviewForTest => _preview;
    internal int TabCountForTest => _tabs.Count;
    internal void SaveSettingsForTest() => SaveSettings();
    internal void CloseTabForTest(int index) => CloseTab(_tabs[index]);
    internal void SetPreviewVisibleForTest(bool visible) => SetPreviewVisible(visible);

    internal List<Visibility> TabIconsVisibility => _tabs.Select(t => t.Icon.Visibility).ToList();

    /// <summary>Tests: each tab's icon glyph and brush.</summary>
    internal List<(string Glyph, Brush Brush)> TabIcons => _tabs.Select(t => (t.Icon.Text, t.Icon.Foreground)).ToList();
    internal (string Glyph, Brush Brush) ActiveTabIcon => (_active!.Icon.Text, _active.Icon.Foreground);
}
