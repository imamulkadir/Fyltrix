using System.Windows;
using System.Windows.Controls;

namespace Fyltrix.UI;

/// <summary>A right-click menu action the user can hide (Settings → Context menu).</summary>
/// <param name="Id">What settings store. Never change it.</param>
/// <param name="Commands">The <see cref="CommandId"/>s of the menu items it stands for.</param>
public sealed record MenuAction(string Id, string Name, params string[] Commands);

/// <summary>The right-click actions that can be hidden. Open and Refresh always stay.</summary>
public static class ContextMenuActions
{
    public static readonly IReadOnlyList<MenuAction> All = new MenuAction[]
    {
        new("newtab", "Open in new tab", "open-new-tab"),
        new("openwith", "Open with…", "open-with", "open-default-app"),
        new("runas", "Run as administrator", "run-as-administrator"),
        new("ide", "Open in IDE (VS Code, IntelliJ…)", "open-in-ide"),
        new("explorer", "Show / open in File Explorer", "show-in-explorer", "open-explorer"),
        new("browser", "Open in browser (web folders)", "open-browser"),
        new("playin", "Play in another player (web folders)", "play-in"),
        new("download", "Download (web folders)", "download"),
        new("terminal", "Command Prompt and PowerShell", "open-terminal", "open-command-prompt", "open-powershell"),
        new("gitbash", "Open Git Bash here", "open-git-bash"),
        new("location", "Open file location", "open-location"),
        new("quickview", "Quick view", "quick-view"),
        new("compare", "Compare", "compare", "compare-folders"),
        new("cut", "Cut", "cut"),
        new("copy", "Copy", "copy"),
        new("paste", "Paste", "paste"),
        new("sendto", "Send to → Desktop (create shortcut)", "send-to", "send-to-desktop"),
        new("copypath", "Copy path", "copy-path", "copy-folder-path", "copy-archive-path"),
        new("rename", "Rename", "rename"),
        new("delete", "Delete", "delete"),
        new("deletepermanently", "Delete permanently", "delete-permanently"),
        new("unblock", "Unblock (downloaded-file mark)", "unblock"),
        new("favourite", "Add to Favourites", "favourite-add", "favourite-add-folder", "favourite-remove"),
        new("compress", "Compress / Archive", "archive-menu"),
        new("extract", "Extract", "extract-to-folder", "extract-to", "extract-all-here", "extract-all-to"),
        new("tags", "Tags and labels", "tags", "label"),
        new("foldericon", "Folder icon", "folder-icon"),
        new("batchrename", "Batch rename…", "batch-rename"),
        new("duplicates", "Find duplicates…", "duplicates-here", "duplicates-in"),
        new("foldersizes", "Folder sizes…", "folder-sizes"),
        new("checksums", "Checksums…", "checksums"),
        new("convert", "Convert…", "convert"),
        new("pdf", "PDF tools", "pdf-tools", "pdf-merge"),
        new("share", "Share on this network…", "share"),
        new("actions", "Custom actions", "custom-actions"),
        new("advancedsearch", "Advanced search here…", "search-here"),
        new("properties", "Properties", "properties"),
    };

    /// <summary>The hideable action a menu item belongs to, or null.</summary>
    internal static string? IdFor(MenuItem item) => CommandId.Of(item) is { } command ? All.FirstOrDefault(a => a.Commands.Contains(command))?.Id : null;
}

public sealed partial class MainWindow
{
    /// <summary>Takes out the actions hidden in Settings, then tidies the groups and separators.</summary>
    internal ContextMenu FilterMenu(ContextMenu menu)
    {
        MenuGroup.Settle(menu, new HashSet<string>(Settings.HiddenMenuActions, StringComparer.OrdinalIgnoreCase));
        return menu;
    }

    // ------------------------------------------------------------------ toolbar

    /// <summary>The toolbar's buttons and separators in order (id null for a separator), so Settings can hide some.</summary>
    private readonly List<(string? Id, string Name, FrameworkElement Element)> _toolbar = new();
    private readonly ToolbarRow _toolbarRow = new() { VerticalAlignment = VerticalAlignment.Top, ClipToBounds = true };
    internal ToolbarRow ToolbarRowForTest => _toolbarRow;

    /// <summary>The … button: hidden in Settings it still comes while the row has no room for everything.</summary>
    private void ShowMoreButton()
    {
        if (_folderMenuButton is not { } more) return;
        bool hidden = Settings.HiddenToolbarButtons.Contains("more", StringComparer.OrdinalIgnoreCase);
        _toolbarRow.MoreOnlyWhenNeeded = hidden;
        more.Visibility = hidden && _toolbarRow.Left.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _toolbarRow.InvalidateMeasure();
    }

    private void ShowMoreMenu(UIElement anchor)
    {
        if (View == null) return;
        var menu = BuildMoreMenu();
        menu.PlacementTarget = anchor;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    /// <summary>First the commands that have no room in the toolbar, with their icons and names; then the folder's own menu.</summary>
    internal ContextMenu BuildMoreMenu()
    {
        var folder = View!.BuildBackgroundMenu();
        if (_toolbarRow.Left.Count == 0) return folder;
        var menu = new ContextMenu();
        foreach (var b in _toolbarRow.Left) menu.Items.Add(CommandOf(b));
        menu.Items.Add(new Separator());
        if (Settings.HiddenToolbarButtons.Contains("more", StringComparer.OrdinalIgnoreCase)) { menu.Items.RemoveAt(menu.Items.Count - 1); return menu; }
        foreach (var item in Take(folder)) menu.Items.Add(item);
        return menu;
    }

    private static List<object> Take(ItemsControl from) { var all = from.Items.Cast<object>().ToList(); from.Items.Clear(); return all; }

    /// <summary>A toolbar button as a menu entry that does the same. Those that open a menu become submenus.</summary>
    private MenuItem CommandOf(Button button)
    {
        var id = _toolbar.FirstOrDefault(t => ReferenceEquals(t.Element, button)).Id;
        var texts = (button.Content as StackPanel)?.Children.OfType<TextBlock>().ToList() ?? new();
        var picture = (button.Content as StackPanel)?.Children.OfType<Image>().FirstOrDefault()?.Source;
        string glyph = texts.Count > 0 ? texts[0].Text : "", label = picture != null && texts.Count > 0 ? texts[0].Text : texts.Count > 1 ? texts[1].Text : System.Windows.Automation.AutomationProperties.GetName(button);
        if (id == "favourite" && button.ToolTip is string tip) label = tip; // add or remove
        IEnumerable<object>? inside = !button.IsEnabled ? null : id switch
        {
            "new" => NewMenuItems(), "tools" => ToolsMenuItems(), "sort" => SortMenuItems(), "view" => Take(BuildViewMenu()), _ => null,
        };
        if (inside != null) return Theme.SubMenu(label, glyph, inside);
        var keys = id switch { "compare" => "Compare files", "terminal" => "Open terminal here", _ => label };
        if (picture != null) return Theme.ImageMenuItem(label, picture, () => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)), ShortcutMap.Command(keys) != null ? Keys(keys) : null, button.IsEnabled);
        return Theme.MenuItem(label, glyph, () => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)), ShortcutMap.Command(keys) != null ? Keys(keys) : null, button.IsEnabled);
    }

    private readonly StackPanel _toolbarExtras = new() { Orientation = Orientation.Horizontal };

    /// <summary>The toolbar buttons Settings lists (id, name).</summary>
    internal IReadOnlyList<(string Id, string Name)> ToolbarButtons => _toolbar.Where(t => t.Id != null && t.Id != "settings").Select(t => (t.Id!, t.Name)).ToList();

    /// <summary>Commands that can be added to the toolbar: the command palette's (every existing command), by title.</summary>
    internal IReadOnlyList<string> ToolbarCommandChoices() =>
        PaletteEntries("").Where(e => e.Category is not ("Go to" or "Place" or "Drive" or "Recent" or "Favourite" or "Clipboard"))
            .Select(e => e.Id).Where(id => !Core.ToolbarCommands.HasButton(id)).Distinct().OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Shows and hides toolbar buttons as Settings says, and puts the extra commands at the end. Back, Forward, Up,
    /// Refresh and the address bar are in the navigation bar and always there.</summary>
    internal void ApplyToolbar()
    {
        var hidden = new HashSet<string>(Settings.HiddenToolbarButtons, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, _, el) in _toolbar)
            if (id != null)
            {
                el.Visibility = id != "settings" && hidden.Contains(id) ? Visibility.Collapsed : Visibility.Visible;
                if (el is Button button) ApplyToolbarLabel(button, id);
            }
        // a separator shows only between two visible groups
        bool seenButton = false;
        FrameworkElement? pendingSep = null;
        foreach (var (id, _, el) in _toolbar)
        {
            if (id == null)
            {
                el.Visibility = Visibility.Collapsed;
                if (seenButton) pendingSep = el;
                continue;
            }
            if (el.Visibility != Visibility.Visible) continue;
            if (pendingSep != null) { pendingSep.Visibility = Visibility.Visible; pendingSep = null; }
            seenButton = true;
        }
        ShowMoreButton();
        ShowDownloads(); // these two buttons come and go
        ShowDownloadButton(View, View?.SelectedItems.Count > 0);

        _toolbarExtras.Children.Clear();
        foreach (var title in Settings.ToolbarExtras)
        {
            var (image, glyph) = CommandIcons.For(title, Settings, _templates);
            var b = Theme.SmallButton(glyph, title, title == "Active shares…" ? "Share" : title + " (added in Settings → Toolbar)");
            if (image != null) { var parts = ((StackPanel)b.Content).Children; parts.RemoveAt(0); parts.Insert(0, FolderIcons.Image(image, 16)); }
            b.Tag = CommandId.ForSaved(title);
            b.MinWidth = Metrics.Now.ToolbarButtonWidth;
            b.MinHeight = Metrics.Now.ToolbarButtonHeight;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            ApplyToolbarLabel(b, "extra");
            var t = title;
            b.Click += (_, _) => RunCommand(t);
            _toolbarExtras.Children.Add(b);
        }
        _toolbarExtras.Visibility = _toolbarExtras.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateToolbarStates();
    }

    private void ApplyToolbarLabel(Button button, string id)
    {
        if (button.Content is StackPanel panel && panel.Children.Count > 1)
            panel.Children[1].Visibility = Settings.ShowToolbarLabel(id) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Runs a command palette command by its title, as it applies right now (selection, folder…).</summary>
    internal void RunCommand(string title)
    {
        var entry = PaletteEntries("").FirstOrDefault(e => string.Equals(e.Id, CommandId.ForSaved(title), StringComparison.OrdinalIgnoreCase));
        if (entry == null) { SetStatus($"'{title}' isn't available here."); return; }
        entry.Run();
    }

    internal IReadOnlyList<(string? Id, FrameworkElement Element)> ToolbarForTest => _toolbar.Select(t => (t.Id, t.Element)).ToList();
    internal StackPanel ToolbarExtrasForTest => _toolbarExtras;
}
