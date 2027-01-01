using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Fyltrix.Core;
using Fyltrix.Core.Tools;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace Fyltrix.UI;

/// <summary>
/// The sidebar: Quick access, Favourites, Recent, Tags and This PC. <see cref="SidebarData"/> decides what it lists; the rows are
/// then drawn either in full or, when the sidebar is collapsed, as a narrow rail of icons with tooltips. Both use the same row
/// code, so clicks, context menus and drag-and-drop are identical.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>One place, tag or label in the sidebar.</summary>
    private sealed record SidebarPlace(string Text, string Glyph, string GlyphBrush)
    {
        /// <summary>The folder it opens; null for tags and labels, which have <see cref="Open"/>.</summary>
        public string? Path { get; init; }
        public Action? Open { get; init; }
        /// <summary>A label's colour, drawn as a dot instead of the glyph.</summary>
        public string? Dot { get; init; }
        public int FavouriteIndex { get; init; } = -1;
        public bool IsRecent { get; init; }
        public FileItem? Drive { get; init; }
        /// <summary>The section this row heads: a place that can be opened, with an arrow that shows or hides what is below it.</summary>
        public string? Folds { get; init; }
    }

    private sealed record SidebarSection(string Name, List<SidebarPlace> Places)
    {
        /// <summary>Shown instead of an empty list.</summary>
        public string? Hint { get; init; }
        public string? ClearTip { get; init; }
        public Action? Clear { get; init; }
        /// <summary>Instead of a title: This PC, with its drives below.</summary>
        public SidebarPlace? Head { get; init; }
    }

    /// <summary>The section this row opens and folds up: its title, or the place that heads it.</summary>
    private static string? SectionOf(object? tag) => tag switch { SidebarSection s => s.Name, SidebarPlace { Folds: { } name } => name, _ => null };
    private bool IsOpen(string section) => !Settings.CollapsedSections.Contains(section, StringComparer.OrdinalIgnoreCase);

    private readonly StackPanel _sidebar = new();
    private readonly Border _sidebarPanel = new() { CornerRadius = Metrics.Now.RadiusPanel, BorderThickness = new Thickness(1) };
    private readonly ScrollViewer _sidebarScroll = new();
    private GridSplitter _sidebarSplitter = null!;
    private Button _sidebarToggle = null!;
    /// <summary>Holds the toggle above the icons while the sidebar is collapsed.</summary>
    private readonly Border _railTop = new();

    // =====================================================================================
    // What it lists
    // =====================================================================================

    /// <summary>The sections to show, in order, from settings, tags and the last known drives.</summary>
    private List<SidebarSection> SidebarData()
    {
        var sections = new List<SidebarSection>();
        if (Settings.ShowQuickAccess)
            sections.Add(new("Quick access", LocationIcons.QuickAccess()
                .Where(p => !Settings.HiddenQuickAccess.Contains(p.Name, StringComparer.OrdinalIgnoreCase))
                .Select(p => new SidebarPlace(p.Name, p.Glyph, p.Brush) { Path = p.Path }).ToList()));
        if (Settings.ShowFavourites)
            sections.Add(new("Favourites", Settings.Favourites
                .Select((f, i) => new SidebarPlace(FolderView.NameOf(f), LocationIcons.Favourite, LocationIcons.Brush) { Path = f, FavouriteIndex = i }).ToList())
            {
                Hint = "Right-click a folder \u2192 Add to Favourites",
                ClearTip = "Clear all Favourites…", Clear = Settings.Favourites.Count > 0 ? () => ClearFavourites() : null,
            });
        var recents = Settings.ShowRecent ? Settings.RecentFolders.Where(Directory.Exists).Take(6).ToList() : new List<string>();
        if (recents.Count > 0)
            sections.Add(new("Recent", recents.Select(r => new SidebarPlace(FolderView.NameOf(r), LocationIcons.Recent, "Fg2") { Path = r, IsRecent = true }).ToList())
            { ClearTip = "Clear Recent…", Clear = () => ClearRecent() });
        var labels = Enum.GetValues<ColorLabel>().Where(l => l != ColorLabel.None && TagStore.Shared.PathsWithLabel(l).Count > 0)
            .Select(l => new SidebarPlace(l.ToString(), "", "Fg3") { Dot = TagStore.Color(l), Open = () => ShowTagged($"Label: {l}", TagStore.Shared.PathsWithLabel(l)) });
        var tags = TagStore.Shared.AllTags()
            .Select(t => new SidebarPlace("#" + t, LocationIcons.Tag, "Fg3") { Open = () => ShowTagged($"Tag: {t}", TagStore.Shared.PathsWithTag(t)) });
        if (labels.Concat(tags).ToList() is { Count: > 0 } marked) sections.Add(new("Tags", marked));
        sections.Add(new("This PC", _driveCache!
            .Select(d => new SidebarPlace(d.Name, LocationIcons.Drive, "Fg2") { Path = d.FullPath, Drive = d }).ToList())
            { Head = new SidebarPlace("This PC", LocationIcons.ThisPC, "Fg2") { Path = FolderView.ThisPC, Folds = "This PC" } });
        return sections;
    }

    /// <summary>The drives under This PC in the sidebar, with their usage once known. Never read on the UI thread: drive
    /// queries can take seconds (network, sleeping USB disks), so they run in the background with This PC's time limit.</summary>
    private List<FileItem>? _driveCache;
    private int _driveRefresh;

    private async Task RefreshSidebarDrives()
    {
        int version = ++_driveRefresh;
        DriveQueryCount++;
        var drives = await Task.Run(QueryDrives);
        if (version != _driveRefresh) return; // a newer refresh (or This PC's own list) came in meanwhile
        // This PC passes the list it just loaded to SetSidebarDrives too, so opening it updates the sidebar without asking twice.
        SetSidebarDrives(drives);
    }

    // =====================================================================================
    // Drawing it
    // =====================================================================================

    private UIElement BuildSidebar()
    {
        _sidebarToggle = Theme.SmallButton("\uE90C", "", "");
        _sidebarToggle.Padding = new Thickness(0);
        ToolTipService.SetPlacement(_sidebarToggle, PlacementMode.Right);
        _sidebarToggle.Click += (_, _) => ToggleSidebar();

        _sidebar.Margin = Metrics.Now.SidebarPadding;
        _sidebarScroll.Content = _sidebar;
        DockPanel.SetDock(_railTop, Dock.Top);
        _sidebarPanel.Child = new DockPanel { Children = { _railTop, _sidebarScroll } };
        AutomationProperties.SetName(_sidebarPanel, "Sidebar");
        ShowSidebarState();
        return _sidebarPanel;
    }

    /// <summary>Everything about the panel, apart from its rows and width, that depends on whether it is collapsed.</summary>
    private void ShowSidebarState()
    {
        bool rail = Settings.SidebarCollapsed;
        _sidebarToggle.ToolTip = rail ? "Expand sidebar" : "Collapse sidebar";
        AutomationProperties.SetName(_sidebarToggle, (string)_sidebarToggle.ToolTip);
        _sidebarPanel.Background = rail ? Theme.Brush("Bg0") : Theme.Brush("Bg1");
        _sidebarPanel.BorderBrush = rail ? Theme.Brush("Bg0") : Theme.Brush("Line");
        // a scroll bar would cover the icons; the wheel still scrolls
        _sidebarScroll.VerticalScrollBarVisibility = rail ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
    }

    private void RebuildSidebar(bool refreshDrives = false)
    {
        if (_driveCache == null)
        {
            // names straight away (no disk access), sizes and labels when the background query answers
            _driveCache = DriveInfo.GetDrives().Select(d => new FileItem(d.Name, true, -1, DateTime.MinValue, false, $"Drive ({d.Name.TrimEnd(Path.DirectorySeparatorChar)})") { IsDrive = true }).ToList();
            refreshDrives = true;
        }
        if (refreshDrives) _ = RefreshSidebarDrives();

        bool rail = Settings.SidebarCollapsed;
        var keyboard = RowWithKeyboard is { } had && _sidebar.Children.Contains(had) ? RowKey(had.Tag) : null;
        DropFavourite(keep: false); // its row is about to go
        _sidebar.Children.Clear();
        _sidebarDriveRows.Clear();
        _selectedSidebarRow = null;
        PlaceToggle(rail);
        var data = SidebarData();
        LoadWindowsIcons(data);
        foreach (var section in data)
        {
            bool open = IsOpen(section.Name);
            if (rail)
            {
                // a folded section stays folded; the line stands for the title
                if (section.Head == null && (!open || section.Places.Count == 0)) continue;
                if (_sidebar.Children.Count > 0)
                    _sidebar.Children.Add(new Border { Height = 1, Width = 28, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4, 6, 0, 6), Background = Theme.Brush("Line") });
                if (section.Head != null) _sidebar.Children.Add(SidebarRow(section.Head, rail));
                if (!open) continue;
            }
            else if (section.Head != null)
            {
                if (_sidebar.Children.Count > 0) _sidebar.Children.Add(new Border { Height = 1, Margin = new Thickness(0, 10, 0, 5), Background = Theme.Brush("Line") });
                _sidebar.Children.Add(SidebarRow(section.Head, rail));
                if (!open) continue;
            }
            else
            {
                _sidebar.Children.Add(SectionTitle(section, open));
                if (!open) continue;
                if (section.Places.Count == 0 && section.Hint != null)
                    _sidebar.Children.Add(new TextBlock { Text = section.Hint, Foreground = Theme.Brush("Fg3"), FontSize = Metrics.Now.TextSmall, Margin = new Thickness(8, 2, 4, 6), TextWrapping = TextWrapping.Wrap });
            }
            foreach (var place in section.Places) _sidebar.Children.Add(SidebarRow(place, rail));
        }
        UpdateSidebarSelection();
        if (_menuRowKey != null) foreach (var row in SidebarRowElements) PaintSidebarRow(row);
        if (keyboard != null) (SidebarStops.FirstOrDefault(r => RowKey(r.Tag) == keyboard) ?? SidebarStops.FirstOrDefault())?.Focus(); // the row that had it was replaced
    }

    /// <summary>The toggle's place: at the end of the first section's title, or above the icons when collapsed.</summary>
    private void PlaceToggle(bool rail)
    {
        if (_sidebarToggle.Parent is Panel title) title.Children.Remove(_sidebarToggle);
        _railTop.Child = null;
        _sidebarToggle.Width = rail ? Metrics.Now.RailRowWidth : 28;
        _sidebarToggle.Height = rail ? Metrics.Now.RailRowHeight : 26;
        _sidebarToggle.Margin = rail ? new Thickness(Metrics.Now.SidebarPadding.Left, 5, 0, 2) : new Thickness(2, 0, 0, 0);
        _sidebarToggle.HorizontalAlignment = rail ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        if (rail) _railTop.Child = _sidebarToggle;
    }

    private Task _windowsIcons = Task.CompletedTask;
    internal Task WindowsIconsForTest => _windowsIcons;

    /// <summary>With Windows' icons chosen: loads those not known yet, then draws again. Until then the line icons show.</summary>
    private void LoadWindowsIcons(List<SidebarSection> data)
    {
        if (Settings.SidebarIcons != SidebarIconStyle.Windows || !_windowsIcons.IsCompleted) return;
        var missing = data.SelectMany(s => s.Head == null ? s.Places : s.Places.Prepend(s.Head)).Select(p => p.Path).OfType<string>().Where(p => !SidebarIcons.TryGetWindows(p, out _)).Distinct().ToList();
        if (missing.Count > 0) _windowsIcons = Load();
        async Task Load()
        {
            await SidebarIcons.LoadWindowsAsync(missing);
            if (!_commandsClosed) _ = Dispatcher.BeginInvoke(new Action(() => RebuildSidebar())); // also picks up places added meanwhile
        }
    }

    private FrameworkElement SidebarIcon(SidebarPlace place, bool rail)
    {
        if (place.Dot != null)
            return new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(place.Dot)), Margin = new Thickness(5, 0, 5, 0) };
        if (Settings.SidebarIcons == SidebarIconStyle.Windows && place.Path is { } path && SidebarIcons.TryGetWindows(path, out var image) && image != null)
        {
            var picture = new Image { Source = image, Width = rail ? 20 : 18, Height = rail ? 20 : 18, Margin = new Thickness(rail ? 0 : 1, 0, rail ? 0 : 1, 0) };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            return picture;
        }
        if (place.FavouriteIndex >= 0 && Settings.SidebarIcons != SidebarIconStyle.Windows && FolderIcons.For(place.Path!, place.Text) is { } folder)
            return new Grid { Width = Metrics.Now.IconColumn, Height = rail ? 20 : Metrics.Now.IconSize + 3, Children = { FolderIcons.Image(folder, rail ? 20 : 17) } };
        var glyph = Theme.Icon(place.Glyph, rail ? Metrics.Now.RailIconSize : Metrics.Now.IconSize, SidebarIconBrush(place));
        glyph.Width = Metrics.Now.IconColumn;
        glyph.TextAlignment = TextAlignment.Center;
        return glyph;
    }

    private string SidebarIconBrush(SidebarPlace place) =>
        Settings.SidebarIcons == SidebarIconStyle.ThemeColour ? place.GlyphBrush : SidebarIcons.Colour(place.Glyph, place.GlyphBrush);

    /// <summary>A section title: click it to fold the section up, with an optional small action at its right (e.g. Clear).</summary>
    private FrameworkElement SectionTitle(SidebarSection section, bool open)
    {
        var title = new TextBlock { Text = section.Name, Foreground = Theme.Brush("Fg2"), FontSize = Metrics.Now.TextSmall, VerticalAlignment = VerticalAlignment.Center };
        var line = new DockPanel { LastChildFill = true, MinHeight = 20 };
        if (_sidebar.Children.Count == 0)
        {
            DockPanel.SetDock(_sidebarToggle, Dock.Right);
            line.Children.Add(_sidebarToggle);
        }
        var chevron = Theme.Icon(open ? "\uE70D" : "\uE76C", 8, "Fg3");
        chevron.Margin = new Thickness(6, 0, 4, 0);
        DockPanel.SetDock(chevron, Dock.Right);
        line.Children.Add(chevron);
        Button? clear = null;
        if (section.Clear != null && open)
        {
            clear = new Button
            {
                Content = Theme.Icon(LocationIcons.Clear, 11, "Fg3"), ToolTip = section.ClearTip, Padding = new Thickness(5, 3, 5, 3),
                Focusable = false, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand,
            };
            AutomationProperties.SetName(clear, section.ClearTip?.TrimEnd('…') ?? "");
            clear.Click += (_, _) => section.Clear();
            DockPanel.SetDock(clear, Dock.Right);
            line.Children.Add(clear);
        }
        line.Children.Add(title);
        var row = new ChromeRow
        {
            Kind = System.Windows.Automation.Peers.AutomationControlType.Button,
            Child = line, Tag = section, Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, _sidebar.Children.Count == 0 ? 4 : 8, 0, 3), Padding = new Thickness(8, 0, 0, 1),
            BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1), ToolTip = open ? $"Hide the {section.Name} list" : $"Show the {section.Name} list",
        };
        AutomationProperties.SetName(row, section.Name);
        AutomationProperties.SetItemStatus(row, open ? "open" : "closed");
        row.Press = () => ToggleSection(section.Name);
        // quiet until the pointer is over the title; a folded section always shows that it can be opened
        void Quiet(bool quiet) { chevron.Opacity = quiet && open ? 0.45 : 1; if (clear != null) clear.Opacity = quiet ? 0.45 : 1; }
        Quiet(true);
        row.MouseEnter += (_, _) => Quiet(false);
        row.MouseLeave += (_, _) => Quiet(true);
        row.MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && VisualTree.FindAncestor<Button>(d) != null) return; // the Clear button
            row.Press();
            e.Handled = true;
        };
        return row;
    }

    private Border SidebarRow(SidebarPlace place, bool rail)
    {
        var icon = SidebarIcon(place, rail);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.Tag = IconTag;
        var drive = place.Drive is { HasUsage: true } d ? d : null;
        DriveLooks.Row? usage = null;
        FrameworkElement content = icon;
        if (!rail && drive != null)
        {
            usage = DriveLooks.Make(Settings.DriveLook, icon, place.Text, drive); // exact figures in the tooltip
            content = usage.Content;
        }
        else if (!rail)
        {
            var line = new DockPanel { LastChildFill = true };
            if (place.Folds is { } section)
            {
                if (_sidebar.Children.Count == 0) { DockPanel.SetDock(_sidebarToggle, Dock.Right); line.Children.Add(_sidebarToggle); } // no title above that has it
                line.Children.Add(FoldArrow(section));
            }
            line.Children.Add(icon);
            line.Children.Add(new TextBlock { Text = place.Text, Margin = new Thickness(Metrics.Now.IconGap, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Theme.Brush("Fg1") });
            content = line;
        }
        var row = new ChromeRow
        {
            Child = content, Tag = place, CornerRadius = Metrics.Now.RadiusControl, Background = Brushes.Transparent, Cursor = Cursors.Hand,
            AllowDrop = place.Path is { } folder && folder != FolderView.ThisPC, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
        };
        AutomationProperties.SetName(row, place.Text);
        if (rail)
        {
            row.Width = Metrics.Now.RailRowWidth;
            row.Height = Metrics.Now.RailRowHeight;
            row.HorizontalAlignment = HorizontalAlignment.Left;
            icon.HorizontalAlignment = HorizontalAlignment.Center;
            row.ToolTip = drive?.Tip ?? place.Text; // the label that isn't shown
            ToolTipService.SetPlacement(row, PlacementMode.Right);
            ToolTipService.SetHorizontalOffset(row, 6);
            ToolTipService.SetInitialShowDelay(row, 250);
        }
        else
        {
            var room = Metrics.Now.RowPadding; // without the border, which only shows while its menu is open
            row.Padding = new Thickness(Math.Max(0, room.Left - 1), Math.Max(0, room.Top - 1), Math.Max(0, room.Right - 1), Math.Max(0, room.Bottom - 1));
            if (place.Folds != null) row.Padding = new Thickness(0, row.Padding.Top, row.Padding.Right, row.Padding.Bottom); // the arrow stands there
            // the drives belong to This PC
            if (usage is { FillsRow: true }) { row.Padding = new Thickness(0); row.Margin = new Thickness(FoldArrowWidth, 1, 0, 1); }
            else if (place.Drive != null) row.Padding = new Thickness(row.Padding.Left + FoldArrowWidth, row.Padding.Top, row.Padding.Right, row.Padding.Bottom);
            row.ToolTip = drive?.Tip ?? (place.Path is { Length: > 0 } path ? path : place.Path != null ? place.Text : null);
        }
        if (place.Folds is { } heads) AutomationProperties.SetItemStatus(row, IsOpen(heads) ? "open" : "closed");
        if (drive != null) _sidebarDriveRows[drive.FullPath] = new DriveRow(row, usage, drive); // updated in place when only the figures change

        row.MouseEnter += (_, _) => PaintSidebarRow(row);
        row.MouseLeave += (_, _) => PaintSidebarRow(row);
        if (place.Path is { } target) AttachPlace(row, place, target);
        else
        {
            row.Press = () => place.Open?.Invoke();
            row.MouseLeftButtonUp += (_, _) => row.Press();
        }
        return row;
    }

    private const string IconTag = "icon";
    private const double FoldArrowWidth = 20;

    /// <summary>Shows or hides what is below the row; the row itself opens its folder.</summary>
    private FrameworkElement FoldArrow(string section)
    {
        bool open = IsOpen(section);
        var arrow = Theme.Icon(open ? "\uE70D" : "\uE76C", 9, "Fg2");
        arrow.HorizontalAlignment = HorizontalAlignment.Center;
        arrow.VerticalAlignment = VerticalAlignment.Center;
        var place = new Border { Width = FoldArrowWidth, Child = arrow, Background = Brushes.Transparent, ToolTip = open ? "Hide the drives" : "Show the drives" };
        AutomationProperties.SetName(place, (string)place.ToolTip);
        place.MouseEnter += (_, _) => arrow.Foreground = Theme.Brush("Fg1");
        place.MouseLeave += (_, _) => arrow.Foreground = Theme.Brush("Fg2");
        place.MouseLeftButtonUp += (_, e) => { e.Handled = true; ToggleSection(section); };
        return place;
    }

    /// <summary>What a folder or drive in the sidebar does: open, open in a new tab, context menu, and accept dropped files.</summary>
    private void AttachPlace(ChromeRow row, SidebarPlace place, string path)
    {
        row.Press = () => { if (FolderTab() is { } view) { view.Navigate(path); view.FocusList(); } }; // from Settings: back to the folder tab
        row.Menu = () => SidebarMenu(place, path);
        row.MouseLeftButtonUp += (_, _) => { if (!DropFavourite(keep: true)) row.Press(); };
        if (place.FavouriteIndex >= 0) DragsFavourite(row);
        row.MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) AddTab(path, activate: true); };
        row.MouseRightButtonUp += (_, e) =>
        {
            OpenRowMenu(row, PlacementMode.MousePoint);
            e.Handled = true;
        };
        row.DragOver += (_, e) =>
        {
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (Core.Web.WebFolder.Is(path)) return; // nothing can be put there
            if (WebItems.In(e.Data)) { if (path != FolderView.ThisPC) e.Effects = DragDropEffects.Copy; }
            else if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                e.Effects = FolderView.ChooseEffect(e, files, path);
            if (e.Effects != DragDropEffects.None) row.Background = new SolidColorBrush(Theme.Brush("Accent").Color) { Opacity = .4 }; // the files would go here
        };
        row.DragLeave += (_, _) => PaintSidebarRow(row);
        row.Drop += (_, e) =>
        {
            e.Handled = true;
            PaintSidebarRow(row);
            if (Core.Web.WebFolder.Is(path)) return;
            if (WebItems.Read(e.Data) is { } fromWeb) { if (path != FolderView.ThisPC) DropWeb(fromWeb, path); return; }
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && RecentFolder is { } view)
                DropFiles(view, files, path, FolderView.ChooseEffect(e, files, path));
        };
    }

    /// <summary>The row whose right-click menu is open, by its key: the rows can be made anew meanwhile, for example when a drive comes or goes.</summary>
    private string? _menuRowKey;
    internal ContextMenu? RowMenuForTest { get; private set; }

    /// <summary>Opens the row's menu, and marks the row as long as it is open: it is about this row, not about the folder shown.</summary>
    private void OpenRowMenu(ChromeRow row, PlacementMode placement)
    {
        if (row.Menu?.Invoke() is not { } menu) return;
        menu.PlacementTarget = row;
        menu.Placement = placement;
        if (row.Tag is SidebarPlace && RowKey(row.Tag) is { } key)
        {
            void Mark(string? now) { _menuRowKey = now; foreach (var r in SidebarRowElements) PaintSidebarRow(r); }
            menu.Opened += (_, _) => Mark(key);
            menu.Closed += (_, _) => { if (_menuRowKey == key) Mark(null); }; // another row's menu may be open already
        }
        RowMenuForTest = menu;
        menu.IsOpen = true;
    }

    private ContextMenu SidebarMenu(SidebarPlace place, string path)
    {
        var m = new ContextMenu();
        m.Items.Add(Theme.MenuItem("Open", "\uE8E5", () => View?.Navigate(path)).Id("open"));
        m.Items.Add(Theme.MenuItem("Open in new tab", "\uE8A7", () => AddTab(path, activate: true)).Id("open-new-tab"));
        if (Core.Web.WebFolder.Is(path)) m.Items.Add(Theme.MenuItem("Open in browser", LocationIcons.Web, () => Shell.Open(path + "/")).Id("open-browser"));
        else if (path != FolderView.ThisPC)
        {
            m.Items.Add(Theme.MenuItem("Open in File Explorer", "\uE838", () => Shell.ShowInExplorer(path)).Id("open-explorer"));
            AddIdeMenuItem(m, path);
        }
        if (place.FavouriteIndex is >= 0 and var index)
        {
            m.Items.Add(new Separator());
            m.Items.Add(Theme.MenuItem("Move up", "\uE70E", () => MoveFavourite(index, index - 1), enabled: index > 0).Id("favourite-up"));
            m.Items.Add(Theme.MenuItem("Move down", "\uE70D", () => MoveFavourite(index, index + 1), enabled: index < Settings.Favourites.Count - 1).Id("favourite-down"));
            m.Items.Add(Theme.MenuItem("Sort by name", "\uE8CB", SortFavourites, enabled: !FavouritesByName().SequenceEqual(Settings.Favourites)).Id("favourites-sort"));
            if (Settings.SidebarIcons != SidebarIconStyle.Windows && FolderIconMenu([path]) is { } icons) m.Items.Add(icons);
            m.Items.Add(Theme.MenuItem("Remove from Favourites", LocationIcons.FavouriteOutline, () => RemoveFavourite(path)).Id("favourite-remove"));
            m.Items.Add(Theme.MenuItem("Clear all Favourites…", LocationIcons.Clear, () => ClearFavourites()).Id("favourites-clear"));
        }
        else if (path != FolderView.ThisPC)
        {
            m.Items.Add(new Separator());
            m.Items.Add(IsFavourite(path)
                ? Theme.MenuItem("Remove from Favourites", LocationIcons.FavouriteOutline, () => RemoveFavourite(path)).Id("favourite-remove")
                : Theme.MenuItem("Add to Favourites", LocationIcons.FavouriteOutline, () => AddFavourite(path)).Id("favourite-add"));
        }
        if (place.IsRecent)
        {
            m.Items.Add(Theme.MenuItem("Remove from Recent", LocationIcons.Clear, () => RemoveRecent(path)).Id("recent-remove"));
            m.Items.Add(Theme.MenuItem("Clear Recent…", LocationIcons.Clear, () => ClearRecent()).Id("recent-clear"));
        }
        return FilterMenu(m); // actions hidden in Settings
    }

    /// <summary>Folds a sidebar section up or opens it again (remembered when "Remember sidebar state" is on).</summary>
    internal void ToggleSection(string section)
    {
        if (Settings.CollapsedSections.RemoveAll(s => string.Equals(s, section, StringComparison.OrdinalIgnoreCase)) == 0)
            Settings.CollapsedSections.Add(section);
        if (Settings.RememberSidebarState) Settings.Save();
        RebuildSidebar();
    }

    // ---- the open folder's row ----

    private Border? _selectedSidebarRow;

    /// <summary>Marks the row of the folder the active tab shows: the first one that matches, so a favourite rather than its
    /// entry under Recent. Search results and archives have no row.</summary>
    private void UpdateSidebarSelection()
    {
        var open = View is { IsSearchResults: false, IsArchive: false } view ? view.CurrentPath : null;
        var row = open == null ? null : _sidebar.Children.OfType<Border>()
            .FirstOrDefault(r => r.Tag is SidebarPlace { Path: { } path } && AppSettings.SameFolder(path, open));
        if (ReferenceEquals(row, _selectedSidebarRow)) return;
        var before = _selectedSidebarRow;
        _selectedSidebarRow = row;
        if (before != null) PaintSidebarRow(before);
        if (row != null) PaintSidebarRow(row);
    }

    private void PaintSidebarRow(Border row)
    {
        bool selected = ReferenceEquals(row, _selectedSidebarRow);
        bool menu = _menuRowKey != null && RowKey(row.Tag) == _menuRowKey;
        row.Background = selected ? Theme.Brush("Sel") : menu ? new SolidColorBrush(Theme.Brush("Accent").Color) { Opacity = .22 } : row.IsMouseOver ? Theme.Brush("Hover") : Brushes.Transparent;
        bool moving = _pressedFavourite is { Moving: true } pressed && ReferenceEquals(pressed.Row, row);
        if (moving && !selected) row.Background = Theme.Brush("Bg3"); // the others pass below it
        row.BorderBrush = menu || moving ? Theme.Brush("Accent") : Brushes.Transparent;
        if (row.Tag is SidebarPlace { Dot: null } place && SidebarIcon(row) is TextBlock icon)
            icon.Foreground = Theme.Brush(selected && Settings.SidebarIcons == SidebarIconStyle.ThemeColour ? "Fg1" : SidebarIconBrush(place));
        if (row.Tag is SidebarPlace { Drive.FullPath: { } drive } && _sidebarDriveRows.TryGetValue(drive, out var ui) && ReferenceEquals(ui.Row, row)) ui.Usage?.Show(ui.Drive, selected);
    }

    private static UIElement? SidebarIcon(Border row) => IconIn(row.Child);
    private static UIElement? IconIn(UIElement? e) => e switch
    {
        FrameworkElement { Tag: IconTag } => e,
        Panel panel => panel.Children.OfType<UIElement>().Select(IconIn).FirstOrDefault(i => i != null),
        Decorator holder => IconIn(holder.Child),
        _ => null,
    };

    // =====================================================================================
    // Collapsing it
    // =====================================================================================

    /// <summary>The width while the sidebar opens or closes.</summary>
    private static readonly DependencyProperty SidebarWidthProperty = DependencyProperty.Register("SidebarWidth", typeof(double), typeof(MainWindow),
        new PropertyMetadata(0.0, (d, e) => ((MainWindow)d)._sidebarCol.Width = new GridLength((double)e.NewValue)));
    private int _sidebarMove;
    internal bool SidebarMoving { get; private set; }
    /// <summary>Windows' "Show animations" setting (Accessibility → Visual effects); tests replace it.</summary>
    internal Func<bool> AnimationsEnabled { get; set; } = () => SystemParameters.ClientAreaAnimation;

    private double SidebarOpenWidth => Math.Clamp(Settings.SidebarWidth, 140, 500);
    private double SidebarTargetWidth => Settings.SidebarCollapsed ? Metrics.Now.RailWidth : SidebarOpenWidth;
    private double SidebarMinWidth => Settings.SidebarCollapsed ? Metrics.Now.RailWidth : Metrics.Now.SidebarMinWidth;

    /// <summary>Collapses the sidebar to a rail of icons, or opens it again. The open tab, its selection and its scroll
    /// position stay as they are.</summary>
    internal void ToggleSidebar()
    {
        if (_fullScreen != null) return;
        RememberSidebarWidth();
        Settings.SidebarCollapsed = !Settings.SidebarCollapsed;
        _shown = _shown with { Rail = Settings.SidebarCollapsed };
        SettingsTab?.SidebarToggled();
        Settings.Save();
        MoveSidebar();
    }

    /// <summary>Shows the sidebar as the setting says, moving it there.</summary>
    private void MoveSidebar()
    {
        ShowSidebarState();
        RebuildSidebar();

        // thumbnails re-flow when the list gets wider: keep the first one in view, not the pixel offset
        var tiles = View?.TilePanel;
        int first = tiles?.FirstInView ?? -1;
        int move = ++_sidebarMove;
        double from = _sidebarCol.ActualWidth, to = SidebarTargetWidth;
        _sidebarCol.MinWidth = Metrics.Now.RailWidth;
        _sidebarSplitter.IsEnabled = false;
        SidebarMoving = true;
        SetValue(SidebarWidthProperty, to); // where the animation leaves it
        if (!IsLoaded || !AnimationsEnabled())
        {
            BeginAnimation(SidebarWidthProperty, null);
            _sidebarCol.Width = new GridLength(to);
            Finish();
            return;
        }
        var animation = new DoubleAnimation(from, to, Metrics.Now.SidebarMoveTime) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
        animation.Completed += (_, _) => { if (move == _sidebarMove) Finish(); };
        BeginAnimation(SidebarWidthProperty, animation);

        void Finish()
        {
            SettleSidebar();
            if (first < 0) return;
            UpdateLayout();
            if (ReferenceEquals(View?.TilePanel, tiles)) tiles!.ShowFirst(first);
        }
    }

    /// <summary>Puts the sidebar at its final width at once (the animation ended, or full screen starts).</summary>
    private void SettleSidebar()
    {
        _sidebarMove++;
        BeginAnimation(SidebarWidthProperty, null);
        _sidebarCol.Width = new GridLength(SidebarTargetWidth);
        _sidebarCol.MinWidth = SidebarMinWidth;
        _sidebarSplitter.IsEnabled = !Settings.SidebarCollapsed;
        SidebarMoving = false;
    }

    /// <summary>Keeps the width the user gave the open sidebar; the rail's width is not one.</summary>
    private void RememberSidebarWidth()
    {
        if (!Settings.SidebarCollapsed && !SidebarMoving && _fullScreen == null && _sidebarCol.ActualWidth > 0) Settings.SidebarWidth = _sidebarCol.ActualWidth;
    }

    // ---------- test hooks ----------
    internal void RebuildSidebarForTest() => RebuildSidebar();
    internal void ShowDrivesForTest(IEnumerable<FileItem> drives) => SetSidebarDrives(drives);
    internal Border SidebarPanelForTest => _sidebarPanel;
    internal Task RefreshSidebarDrivesForTest() => RefreshSidebarDrives();
    internal Button SidebarToggle => _sidebarToggle;
    internal double SidebarColumnWidth => _sidebarCol.ActualWidth;
    internal bool SidebarSplitterEnabled => _sidebarSplitter.IsEnabled;
    /// <summary>All rows, top to bottom, in whichever state the sidebar is.</summary>
    internal List<Border> SidebarRowElements => _sidebar.Children.OfType<Border>().Where(b => b.Tag is SidebarPlace).ToList();
    internal static string SidebarRowName(Border row) => ((SidebarPlace)row.Tag).Text;
    internal string? SelectedSidebarRow => _selectedSidebarRow is { } r ? SidebarRowName(r) : null;
    internal ContextMenu SidebarMenuForTest(string name) =>
        SidebarRowElements.Select(r => (SidebarPlace)r.Tag).First(p => p.Text == name && p.Path != null) is var place ? SidebarMenu(place, place.Path!) : null!;

    /// <summary>The section titles, top to bottom.</summary>
    internal List<string> SidebarSections => Settings.SidebarCollapsed ? [] : _sidebar.Children.OfType<Border>().Select(b => SectionOf(b.Tag)).OfType<string>().ToList();

    /// <summary>The rows (icon glyph, text) under a section, top to bottom.</summary>
    internal List<(string Glyph, string Text, Brush Brush)> SidebarRows(string section)
    {
        var rows = new List<(string, string, Brush)>();
        bool inside = false;
        foreach (var child in _sidebar.Children.OfType<Border>())
        {
            if (SectionOf(child.Tag) is { } name) inside = name == section;
            if (inside && child.Tag is SidebarPlace place && SidebarIcon(child) is TextBlock or Grid) rows.Add(SidebarIcon(child) is TextBlock icon ? (icon.Text, place.Text, icon.Foreground) : ("", place.Text, Brushes.Transparent));
        }
        return rows;
    }

    /// <summary>The usage bar and text under a drive in the sidebar (null when it shows none), and the row's tooltip.</summary>
    internal (ProgressBar Bar, string Text, object? Tip)? SidebarDriveUsage(string name) =>
        _sidebarDriveRows.Values.FirstOrDefault(r => SidebarRowName(r.Row) == name) is { Usage: { } usage } ui && VisualTree.FindDescendant<ProgressBar>(ui.Row) is { } bar ? (bar, usage.Usage.Text, ui.Row.ToolTip) : null;
    internal DriveLooks.Row? DriveRowForTest(string name) => _sidebarDriveRows.Values.FirstOrDefault(r => SidebarRowName(r.Row) == name)?.Usage;
    internal FrameworkElement FoldArrowForTest => SidebarRowElements.Where(r => r.Tag is SidebarPlace { Folds: not null }).Select(r => ((DockPanel)r.Child).Children.OfType<Border>().First()).First();

    /// <summary>The section's clear button.</summary>
    internal Button? SectionAction(string section) =>
        _sidebar.Children.OfType<Border>().FirstOrDefault(b => b.Tag is SidebarSection s && s.Name == section)?.Child is DockPanel line ? line.Children.OfType<Button>().FirstOrDefault() : null;
}
