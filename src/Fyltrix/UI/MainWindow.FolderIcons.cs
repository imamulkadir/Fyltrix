using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Picking a folder's icon, and keeping it with the folder when it is renamed or moved.</summary>
public sealed partial class MainWindow
{
    /// <summary>The icon for these folders: by their name, or one of the set. Null while Windows' icons are shown.</summary>
    private MenuItem? FolderIconMenu(IReadOnlyList<string> folders)
    {
        if (folders.Count == 0 || folders.Any(f => FolderIcons.For(f) == null)) return null;
        var picked = folders.Select(f => FolderIcons.Picked(f)?.Id).Distinct().ToList();
        MenuItem Entry(string header, FolderIcons.Kind? shown, string? id)
        {
            var item = Theme.ImageMenuItem(header, shown == null ? null : FolderIcons.Draw(FolderIcons.Style, shown, Theme.IsLight), () => PickFolderIcon(folders, id)).Id("folder-icon");
            if (picked.Count == 1 && picked[0] == id) { item.FontWeight = FontWeights.SemiBold; System.Windows.Automation.AutomationProperties.SetItemStatus(item, "chosen"); }
            return item;
        }
        var byName = folders.Select(f => FolderIcons.ByName(FolderView.NameOf(f))).Distinct().ToList();
        return MenuGroup.Create("Folder icon", "\uE8B7", "group-folder-icon",
            new object?[] { Entry("Chosen by name", byName.Count == 1 ? byName[0] : null, null), new Separator(), Entry(FolderIcons.Plain.Name, FolderIcons.Plain, FolderIcons.Plain.Id) }
                .Concat(FolderIcons.Kinds.Select(k => (object?)Entry(k.Name, k, k.Id))).ToArray());
    }

    /// <param name="id">A kind of <see cref="FolderIcons"/>, or null for the one that follows from the name.</param>
    internal void PickFolderIcon(IReadOnlyList<string> folders, string? id)
    {
        foreach (var folder in folders)
            if (id == null) Settings.FolderIconPicks.Remove(AppSettings.ViewKey(folder));
            else Settings.FolderIconPicks[AppSettings.ViewKey(folder)] = id;
        Settings.Save();
        ShowFolderIcons();
        RebuildSidebar();
    }

    /// <summary>Draws the folders in the lists again when their icons, or the colours for them, have changed.</summary>
    private void ShowFolderIcons(bool always = false)
    {
        if (!FolderIcons.Use(Settings) && !always) return;
        foreach (var view in FolderViews)
            foreach (var picture in VisualTree.FindDescendants<ThumbnailImage>(view.List)) picture.FolderIconsChanged();
    }

    /// <summary>Folders were renamed or moved here: a picked icon stays with its folder, and with those inside it.</summary>
    private void FolderIconsFollow(IEnumerable<(string from, string to)> moved)
    {
        bool any = false;
        foreach (var (from, to) in moved) any |= Settings.MoveFolderIcons(from, to);
        if (!any) return;
        Settings.Save();
        ShowFolderIcons();
        RebuildSidebar();
    }
}
