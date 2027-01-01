using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Archives;
using Fyltrix.Preview;

namespace Fyltrix.UI;

public sealed partial class MainWindow : Window, IFolderHost, ILookChanged
{
    private sealed class Tab
    {
        /// <summary>Settings, or the folder on the left (usually the only one).</summary>
        public required ITabContent First { get; set; }
        /// <summary>The folder on the right, while the tab shows two.</summary>
        public FolderView? Second { get; set; }
        /// <summary>The right one has the focus.</summary>
        public bool OnSecond { get; set; }
        /// <summary>The folder that was on the other side when it was closed.</summary>
        public string? Beside { get; set; }
        public bool Pinned { get; set; }
        /// <summary>A window is being opened for it.</summary>
        public bool MovingOut { get; set; }
        /// <summary>The folder of a pinned tab that couldn't be opened at the start (a drive that isn't connected): kept for the next one.</summary>
        public string? Unavailable { get; set; }
        /// <summary>What has the focus in this tab.</summary>
        public ITabContent Content => OnSecond ? Second! : First;
        /// <summary>The folder with the focus; only for <see cref="FolderTabs"/>.</summary>
        public FolderView View => (FolderView)Content;
        public bool IsFolder => First is FolderView;
        public IEnumerable<FolderView> Views => First is not FolderView first ? Enumerable.Empty<FolderView>() : Second == null ? new[] { first } : new[] { first, Second };
        public string Caption => Second == null ? First.TabTitle : $"{First.TabTitle}  |  {((ITabContent)Second).TabTitle}";
        public string Tip => Second == null ? First.TabTip : $"{First.TabTip}\n{((ITabContent)Second).TabTip}";
        public required Border Header { get; init; }
        public required TextBlock Title { get; init; }
        public required TextBlock Icon { get; init; }
        public required Button Close { get; init; }
        /// <summary>The box behind an inactive tab under the pointer.</summary>
        public required Border Plate { get; init; }
        /// <summary>The line after an inactive tab.</summary>
        public required Border Divider { get; init; }
        public required System.Windows.Shapes.Path[] Curves { get; init; }
    }

    public AppSettings Settings { get; }
    private readonly UndoManager _undo = new();
    private readonly List<Tab> _tabs = new();
    private Tab? _active;
    /// <summary>The folder tab used last: where a sidebar place opens while Settings is shown.</summary>
    private Tab? _lastFolder;
    private IEnumerable<Tab> FolderTabs => _tabs.Where(t => t.IsFolder);
    /// <summary>Every open folder: both sides of all tabs.</summary>
    private IEnumerable<FolderView> FolderViews => FolderTabs.SelectMany(t => t.Views).ToList();

    // layout
    private readonly StackPanel _tabStrip = new() { Orientation = Orientation.Horizontal };
    private readonly Grid _content = new();
    private readonly Grid _body = new();
    private readonly Border _filePanel = new(), _previewFrame = new();
    private readonly PreviewPane _preview = new();
    private readonly PdfCommentsFlyout _previewComments;
    internal PdfCommentsFlyout PreviewCommentsForTest => _previewComments;
    private readonly ColumnDefinition _sidebarCol = new(), _previewCol = new(), _previewSplitCol = new(), _sidebarSplitCol = new(), _listCol = new();
    /// <summary>Tab strip, navigation, command and status bars: hidden while the preview is fullscreen.</summary>
    private readonly List<UIElement> _chrome = new();
    /// <summary>What belongs to a folder: address, toolbar and preview. Not shown with Settings.</summary>
    private readonly List<UIElement> _folderChrome = new();
    private readonly Border _settingsBar = new();
    private readonly TextBlock _statusLeft = new(), _statusRight = new();
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(7) };
    private readonly DispatcherTimer _filterTimer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private Button _btnUndo = null!, _btnPreview = null!;

    private QuickViewWindow? _quickView;
    private readonly List<CompareWindow> _compareWindows = new();
    private readonly HashSet<string> _cutPaths = new(StringComparer.OrdinalIgnoreCase);
    private bool _suppressSearchEvents, _windowClosed;

    public MainWindow(AppSettings settings, string? startPath) : this(settings, startPath, null) { }

    internal MainWindow(AppSettings settings, string? startPath, MovedTab? moved)
    {
        _moved = moved;
        _guest = moved != null;
        CtorBodyStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        Settings = settings;
        PreviewPane.Settings = settings;
        FileItem.HideExtensions = !settings.ShowExtensions;
        FolderIcons.Use(settings);
        if (!settings.RememberSidebarState) settings.CollapsedSections.Clear();
        Title = ProductBranding.Name;
        Icon = AppIcon.ForWindow();
        Background = Theme.Brush("Bg0");
        Foreground = Theme.Brush("Fg1");
        FontFamily = new FontFamily("Segoe UI");
        this.TextSized(13);
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        Width = Math.Max(700, settings.WindowWidth);
        Height = Math.Max(450, settings.WindowHeight);
        // small enough for half of a 1920 x 1080 screen at 150 %; everything still fits
        MinWidth = 540;
        MinHeight = 360;
        if (moved != null)
        {
            Width = Math.Max(MinWidth, moved.Width);
            Height = Math.Max(MinHeight, moved.Height);
            if (moved.WaitsFor == null) WindowPlacement.Under(this, moved.X, moved.Y, Width, Height); // otherwise known later
        }
        else if (!double.IsNaN(settings.WindowLeft) && !double.IsNaN(settings.WindowTop) && IsOnScreen(settings.WindowLeft, settings.WindowTop))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = settings.WindowLeft;
            Top = settings.WindowTop;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (settings.WindowMaximized && moved == null) WindowState = WindowState.Maximized;

        Mark("settings/window");
        ApplyWindowChrome();
        Content = BuildLayout();
        ApplyToolbar();
        StartDownloads();
        OneStopEach();
        Mark("layout");
        SourceInitialized += (_, _) => { TaskbarIdentity.Apply(this); Shell.UseDarkTitleBar(this); AppIcon.ApplyToHwnd(this); StartClipboardNotifications(); StartDriveMonitoring(); };
        Activated += (_, _) => { _lastUsed = Environment.TickCount64; RefreshClipboardState(); CheckDestination(); RefreshDrivesOnActivation(); };
        PreviewKeyDown += OnKeyDown;
        PreviewMouseDown += (_, e) => { LeaveTextBoxes(e.OriginalSource); if (!EndRenames(RenameEnd.Finish, e.OriginalSource)) e.Handled = true; };
        Deactivated += (_, _) => LeaveRenames();
        Activated += (_, _) => View?.ResumeRename();
        Closing += (_, e) =>
        {
            // Copies, moves, deletes and undo are never cut off half-way. The window may close, as File Explorer's does: Fyltrix ends
            // when they are finished (KeepWorkingInsteadOfClosing). Only an update and the end of Windows have to wait.
            if (_activeTransfers > 0 && (_systemShutdown || _updateCloseRequested || _exitUpdateClosing || _closedForUpdate != null))
            {
                e.Cancel = true;
                var n = _activeTransfers;
                if (TransferCloseBlockedForTest is { } blocked) { blocked(n); return; }
                Dialogs.Message(this, $"{(n == 1 ? "A file operation is" : $"{n} file operations are")} still running.\n\n" +
                    "Wait for it to finish, or cancel it in its progress window, then close Fyltrix.",
                    ProductBranding.Name, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (!_exitForReal && !_exitUpdateClosing && _closedForUpdate == null && Settings.ConfirmCloseTabs && _tabs.Count > 1 && !ConfirmCloseTabs(_tabs.Count, closingWindow: true)) { e.Cancel = true; return; }
            // Unsaved changes in Settings: save, discard, or stay. When Windows shuts down nobody can answer; they are dropped.
            if (SettingsTab is { } settingsPage)
            {
                if (_systemShutdown) settingsPage.CloseWithoutAsking = true;
                if (!settingsPage.Close()) { e.Cancel = true; return; }
            }
            // A modal confirmation can pump messages; recheck update-only safety after it returns.
            if (_updateCloseRequested && UpdateCloseProblem() != null) { e.Cancel = true; return; }
            if (KeepWorkingInsteadOfClosing(e)) return;
            SaveSettings();
        };
        Closed += (_, _) => { ForgetStandIn(0); _standIn?.Close(); };
        Closed += (_, _) =>
        {
            _windowClosed = true;
            StopTakingFiles();
            _installCancel?.Cancel();
            notifications?.Dispose();
            manualUpdates?.Dispose();
            StopClipboardNotifications();
            StopDriveMonitoring();
            StopFollowingOtherCopies();
            CloseSearchIndex();
            _downloadTimer.Stop();
            Downloads.Close();
            DisposeSharing();
            JobWindow.CancelAll();
            _quickView?.Close();
            foreach (var w in _compareWindows.ToList()) w.Close();
            foreach (var view in FolderViews) view.Close();
            _previewComments.Dispose();
            _preview.DisposeWeb();
            StopAutomation();
            ArchiveBrowser.CleanupCache(includeOwn: true);
        };
        Task.Run(() =>
        {
            ArchiveBrowser.CleanupCache(includeOwn: false);
            _ = SystemTar.CanWrite7z; // probe tar.exe once, off the UI thread
        });
        _statusTimer.Tick += (_, _) => { _statusTimer.Stop(); _statusRight.Text = ""; };
        _filterTimer.Tick += (_, _) => FilterNow();
        _undo.Changed += (_, _) => UpdateCommands();
        _preview.PopOutRequested += (_, path) => ToggleQuickView(path);
        _preview.StatusMessage += (_, msg) => SetStatus(msg);
        // PDF comments for the previewed file: a header button only for PDFs that have comments.
        _previewComments = new PdfCommentsFlyout(this, _preview, new PdfCommentsPanel(), () => _preview.CurrentPath ?? "", hideWhenEmpty: true);
        _preview.FileShown += (_, path) => _previewComments.ShowDocument(path);
        _preview.SpacePressed += (_, _) => ToggleQuickView(null);
        _preview.StepRequested += (_, d) => StepSelection(d);
        _preview.ImageToolsRequested += (_, p) => OpenImageTools(p);
        _preview.FullScreenChanged += (_, on) => SetPreviewFullScreen(on);

        Mark("events");
        // tabs: restore last session, then open the start path (command line) if given
        bool allTabs = RestoreTabs();
        if (startPath != null)
        {
            var sp = FolderView.NormalizePath(startPath);
            if (File.Exists(sp)) AddTab(Path.GetDirectoryName(sp)!, activate: true, select: sp);
            else if (Directory.Exists(sp))
            {
                if (OpenAlready(sp) is { } open) ActivateTab(open);
                else AddTab(sp, activate: true);
            }
            else ActivateTab(_tabs[Math.Clamp(settings.ActiveTab, 0, _tabs.Count - 1)]);
        }
        else ActivateTab(_tabs[Math.Clamp(allTabs ? settings.ActiveTab : _tabs.Count - 1, 0, _tabs.Count - 1)]);

        Mark("tabs");
        RebuildSidebar();
        Mark("sidebar");
        SetPreviewVisible(settings.PreviewAtStartup switch
        {
            PreviewStartup.Show => true,
            PreviewStartup.Hide => false,
            _ => settings.PreviewVisible,
        });
        Mark("preview");
        StartShellNewDiscovery();
        IdeCatalog.StartDetection();
        Mark("shellnew+ide");
        RestartAutomation();
        Mark("automation");
        InitSharing();
        Mark("sharing");
        Core.Tools.TagStore.Shared.Changed += (_, _) => Dispatcher.BeginInvoke(new Action(RefreshTags));
        AppSettings.SaveFailed += OnSettingsSaveFailed;
        Closed += (_, _) => AppSettings.SaveFailed -= OnSettingsSaveFailed;
    }

    private void OnSettingsSaveFailed(string reason) =>
        Dispatcher.BeginInvoke(new Action(() => SetStatus("Settings could not be saved: " + reason)));

    /// <summary>When the constructor body began, after the field initialisers (the benchmark reports the split).</summary>
    internal static long CtorBodyStarted;
    /// <summary>Time spent in each part of the constructor (the benchmark reports it).</summary>
    internal readonly List<(string Step, double Ms)> StartupMarks = new();
    private readonly System.Diagnostics.Stopwatch _startupClock = System.Diagnostics.Stopwatch.StartNew();
    private void Mark(string step) { StartupMarks.Add((step, Math.Round(_startupClock.Elapsed.TotalMilliseconds, 1))); _startupClock.Restart(); }

    private static bool IsOnScreen(double left, double top) =>
        left > SystemParameters.VirtualScreenLeft - 50 && top > SystemParameters.VirtualScreenTop - 50 &&
        left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
        top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100;

    private IntPtr Hwnd => new WindowInteropHelper(this).Handle;
    /// <summary>The folder in the active tab, on the side that has the focus; null while Settings is shown.</summary>
    internal FolderView? View => _active is { IsFolder: true } ? _active.View : null;
    /// <summary>The same, or the folder tab used last.</summary>
    private FolderView? RecentFolder => View ?? (_lastFolder ?? FolderTabs.LastOrDefault())?.View;

    /// <summary>Makes sure a folder tab is shown, for commands that open something in it.</summary>
    private FolderView? FolderTab()
    {
        if (View == null)
        {
            if ((_lastFolder ?? FolderTabs.LastOrDefault()) is { } tab) ActivateTab(tab);
            else if (_active != null) AddTab(StartupFolder(), activate: true);
        }
        return View;
    }
    internal UndoManager UndoStack => _undo;

    // =====================================================================================
    // Layout
    // =====================================================================================

    /// <summary>What to set again when the density changes.</summary>
    private readonly List<Action> _sizes = new();
    private void Sized(Action set) { set(); _sizes.Add(set); }

    /// <summary>The theme, colour or density changed while the window is open.</summary>
    void ILookChanged.LookChanged()
    {
        foreach (var set in _sizes) set();
        foreach (var t in _tabs) t.Header.Height = Metrics.Now.TitleBarHeight;
        if (_windowChrome != null) _windowChrome.CaptionHeight = TitleBarHeight;
        PaintTabs();
        FitBars();
        UpdateWindowFrame();
        ApplyToolbar();
        ShowFolderIcons(always: true);
        RebuildSidebar();
    }

    private UIElement BuildLayout()
    {
        var root = new DockPanel { LastChildFill = true };

        // ----- title bar: tabs and window buttons on one row (MainWindow.TitleBar.cs) -----
        var titleBar = BuildTitleBar();
        DockPanel.SetDock(titleBar, Dock.Top);
        root.Children.Add(titleBar);
        _chrome.Add(titleBar);

        // ----- navigation bar: of the folder shown, unless there are two (MainWindow.Sides.cs) -----
        _barRow.Child = BarAt(0).Root;
        DockPanel.SetDock(_barRow, Dock.Top);
        root.Children.Add(_barRow);
        _chrome.Add(_barRow);
        _folderChrome.Add(_barRow);
        // ----- the same row while Settings is shown: its search box -----
        _settingsBar.Background = Theme.Brush("Bg1");
        _settingsBar.Visibility = Visibility.Collapsed;
        Sized(() => _settingsBar.Height = Metrics.Now.FieldHeight + 12);
        DockPanel.SetDock(_settingsBar, Dock.Top);
        root.Children.Add(_settingsBar);

        // ----- command bar -----
        var commandBar = new DockPanel { Margin = new Thickness(7) };
        var rightCommands = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
        DockPanel.SetDock(rightCommands, Dock.Right);
        commandBar.Children.Add(rightCommands);
        var cmd = _toolbarRow;
        commandBar.Children.Add(cmd);
        // every button has an id, so Settings → Toolbar can hide it (hidden buttons are only collapsed: the code that
        // enables them or changes their icon keeps working)
        void Cmd(string id, string name, string glyph, string label, string tip, Action act, Action<Button>? keep = null)
        {
            if (label.Length == 0) label = name;
            var b = Theme.SmallButton(glyph, label, tip);
            b.MinWidth = Metrics.Now.ToolbarButtonWidth;
            Sized(() => b.MinHeight = Metrics.Now.ToolbarButtonHeight);
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            System.Windows.Automation.AutomationProperties.SetName(b, name);
            ToolTipService.SetShowOnDisabled(b, true);
            if (id is "newfolder" or "cut" or "copy" or "paste" or "rename" or "delete" or "undo" or "quickview" or "compare" or "sides" or "preview") ShowsKeys(() => b.ToolTip = ToolbarTip(id, tip));
            b.Click += (_, _) => { if (CanExecute(id)) act(); };
            keep?.Invoke(b);
            if (id is "preview" or "settings" or "sides" or "downloads") rightCommands.Children.Add(b);
            else cmd.Children.Add(b);
            _toolbar.Add((id, name, b));
        }
        void Sep()
        {
            var sep = new Border { Width = 1, Height = 20, Margin = new Thickness(6, 0, 6, 0), Background = Theme.Brush("Line") };
            cmd.Children.Add(sep);
            _toolbar.Add((null, "", sep));
        }
        Cmd("newfolder", "New folder", "\uE8F4", "New folder", "New folder", NewFolder);
        Button? newBtn = null;
        Cmd("new", "New (file from a template)", "\uE710", "New", "Create a new file from a template", () => ShowNewMenu(newBtn!), b => newBtn = b);
        Sep();
        Cmd("cut", "Cut", "\uE8C6", "", "Cut", () => CopySelection(cut: true));
        Cmd("copy", "Copy", "\uE8C8", "", "Copy", () => CopySelection(cut: false));
        Cmd("paste", "Paste", "\uE77F", "", "Paste", Paste);
        Cmd("rename", "Rename", "\uE8AC", "", "Rename", RenameSelection);
        Cmd("delete", "Delete", "\uE74D", "", "Delete to Recycle Bin", () => DeleteSelection(permanent: false));
        Sep();
        Cmd("undo", "Undo", "\uE7A7", "Undo", "Undo", Undo, b => _btnUndo = b);
        Sep();
        Button? toolsBtn = null;
        Cmd("tools", "Tools menu", "\uE90F", "Tools", "Batch rename, duplicates, folder sizes, search, checksums…", () => ShowToolsMenu(toolsBtn!), b => toolsBtn = b);
        Sep();
        Button? sortBtn = null;
        Cmd("sort", "Sort", "\uE8CB", "Sort", "Sort files and folders", () => ShowSortMenu(sortBtn!), b => sortBtn = b);
        Button? viewBtn = null;
        Cmd("view", "View menu", "\uE8FD", "View", "Details or thumbnails (Ctrl+mouse wheel)", () => ShowViewMenu(viewBtn!), b => viewBtn = b);
        Cmd("quickview", "Quick view", "\uE7B3", "Quick view", "Quick View", () => ToggleQuickView(null));
        Cmd("compare", "Compare", "\uE8AB", "Compare", "Compare two files", CompareSelection);
        Sep();
        Cmd("favourite", "Favourite (star)", LocationIcons.FavouriteOutline, "", "Add this folder to Favourites", () => { if (View != null) ToggleFavourite(View.CurrentPath); }, b => _favButton = b);
        Cmd("explorer", "Open in File Explorer", "\uE838", "", "Open this folder in File Explorer", () => { if (View != null && View.CurrentPath != FolderView.ThisPC) Shell.ShowInExplorer(View.CurrentPath); });
        Cmd("terminal", "Open a terminal here", "\uE756", "", "Open a terminal here", () => { if (View != null && View.CurrentPath != FolderView.ThisPC) OpenTerminal(TerminalShell.Default, View.CurrentPath); });
        Sep();
        // the folder's own right-click menu, reachable even when items fill the whole list
        Button? moreBtn = null;
        Cmd("more", "More actions (…)", "\uE712", "", "More actions for this folder (New, Paste, Refresh\u2026)", () => ShowMoreMenu(moreBtn!), b => { moreBtn = b; _folderMenuButton = b; _toolbarRow.More = b; System.Windows.Automation.AutomationProperties.SetName(b, "More actions for this folder"); });
        _toolbarRow.Extras = _toolbarExtras;
        _toolbarRow.LeftChanged += ShowMoreButton;
        cmd.Children.Add(_toolbarExtras); // commands added in Settings → Toolbar
        Cmd("download", "Download (web folders)", "\uE896", "Download", "Download what is selected to a folder you choose", DownloadSelection, b => { _btnDownload = b; _toolbarRow.Kept = b; });
        Cmd("downloads", "Download manager", LocationIcons.DownloadManager, "", "Download manager", () => OpenDownloads(), b => { _btnDownloads = b; ((StackPanel)b.Content).Children.Add(_downloadBar); });
        Cmd("sides", "Two folders side by side", "\uE89A", "Two sides", "Two folders side by side", ToggleSides, b => { _btnSides = b; var icon = ((StackPanel)b.Content).Children; icon.RemoveAt(0); icon.Insert(0, SidesIcon()); });
        Cmd("settings", "Settings", "\uE713", "Settings", "Settings", OpenSettings);
        Cmd("preview", "Preview pane", "\uE8A1", "Preview", "Show/hide the preview pane", () => SetPreviewVisible(!Settings.PreviewVisible), b => _btnPreview = b);
        var toolbar = new Border { Child = commandBar, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) }; // on top of the file panel
        var updateNotice = BuildUpdateBanner();
        DockPanel.SetDock(updateNotice, Dock.Top);
        root.Children.Add(updateNotice);
        _chrome.Add(toolbar);
        _folderChrome.Add(toolbar);
        _folderChrome.Add(_previewFrame);

        // ----- status bar -----
        var status = new DockPanel { Background = Theme.Brush("Bg0") };
        Sized(() => status.Height = Metrics.Now.StatusBarHeight);
        _statusLeft.Foreground = Theme.Brush("Fg2");
        _statusLeft.Margin = new Thickness(Metrics.Now.StatusInset, 0, 0, 0);
        _statusLeft.VerticalAlignment = VerticalAlignment.Center;
        _statusRight.Foreground = Theme.Brush("Fg2");
        _statusRight.Margin = new Thickness(0, 0, Metrics.Now.StatusInset, 0);
        _statusRight.VerticalAlignment = VerticalAlignment.Center;
        _statusRight.TextTrimming = TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(_statusLeft, Dock.Left);
        status.Children.Add(_statusLeft);
        _statusRight.HorizontalAlignment = HorizontalAlignment.Right;
        status.Children.Add(_statusRight);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(status);
        _chrome.Add(status);

        // ----- body: sidebar | list | preview -----
        var body = _body;
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition());
        _sidebarCol.Width = new GridLength(SidebarTargetWidth);
        _sidebarCol.MinWidth = SidebarMinWidth;
        body.ColumnDefinitions.Add(_sidebarCol);
        _sidebarSplitCol.Width = new GridLength(Metrics.Now.SplitterWidth);
        body.ColumnDefinitions.Add(_sidebarSplitCol);
        _listCol.Width = new GridLength(1, GridUnitType.Star);
        _listCol.MinWidth = Metrics.Now.FileListMinWidth;
        body.ColumnDefinitions.Add(_listCol);
        _previewSplitCol.Width = new GridLength(Metrics.Now.SplitterWidth);
        body.ColumnDefinitions.Add(_previewSplitCol);
        _previewCol.Width = new GridLength(Math.Clamp(Settings.PreviewWidth, 250, 2000));
        _previewCol.MinWidth = 0;
        body.ColumnDefinitions.Add(_previewCol);
        _content.Children.Add(BuildSides());

        void Place(UIElement e, int column, int row, int columns = 1, int rows = 1)
        {
            Grid.SetColumn(e, column); Grid.SetColumnSpan(e, columns);
            Grid.SetRow(e, row); Grid.SetRowSpan(e, rows);
            body.Children.Add(e);
        }
        Place(BuildSidebar(), 0, 0, rows: 2); // MainWindow.Sidebar.cs

        _sidebarSplitter = new GridSplitter { HorizontalAlignment = HorizontalAlignment.Stretch, Background = Theme.Brush("Bg0"), IsEnabled = !Settings.SidebarCollapsed };
        Place(_sidebarSplitter, 1, 0, rows: 2);

        // one rounded panel: the toolbar, and below it the files and the preview
        _filePanel.Background = Theme.Brush("Bg1");
        _filePanel.BorderBrush = Theme.Brush("Line");
        _filePanel.CornerRadius = Metrics.Now.RadiusPanel;
        Place(_filePanel, 2, 0, columns: 3, rows: 2);
        Place(toolbar, 2, 0, columns: 3);
        Place(_content, 2, 1);
        Place(new GridSplitter { HorizontalAlignment = HorizontalAlignment.Stretch, Background = Theme.Brush("Bg1"), Margin = new Thickness(0, 0, 0, 9) }, 3, 1);
        _previewFrame.Child = _preview;
        _previewFrame.BorderBrush = Theme.Brush("Line");
        Place(_previewFrame, 4, 1);
        FramePanels(true);

        root.Children.Add(body);
        _frame.SizeChanged += (_, _) => { FitPreview(); FitBars(); };
        _sidebarPanel.SizeChanged += (_, _) => FitPreview();
        _frame.Child = root;
        return _frame;
    }

    /// <summary>The space around the panels and their borders; without it the preview fills the whole window (full screen).
    /// Content stays clear of the rounded corners: the preview is a window of its own and would cover them.</summary>
    private void FramePanels(bool on)
    {
        double inset = Metrics.Now.BarInset;
        _body.Margin = on ? new Thickness(inset, 8, inset, 0) : new Thickness(0);
        _filePanel.BorderThickness = new Thickness(on ? 1 : 0);
        if (!on) _content.Margin = new Thickness(0); // otherwise FitPreview
        _previewFrame.BorderThickness = new Thickness(on ? 1 : 0, 0, 0, 0);
        _previewFrame.Margin = on ? new Thickness(0, 0, 1, 9) : new Thickness(0);
        FitPreview();
    }

    // =====================================================================================
    // Tabs
    // =====================================================================================

    private Tab AddTab(string path, bool activate, string? select = null)
    {
        var view = new FolderView(this, path, select);
        var tab = NewTab(view);
        FollowFolder(tab, view);
        if (activate) ActivateTab(tab);
        return tab;
    }

    private void FollowFolder(Tab tab, FolderView view)
    {
        view.TitleChanged += (_, _) => UpdateTabHeader(tab);
        view.ItemsLoaded += (_, _) => { MarkCut(view); if (view.IsThisPC) SetSidebarDrives(view.Items); if (View == view) CheckDestination(); };
        view.ContentChanged += (_, _) => RequestDriveRefresh(); // something in a shown folder changed: free space may have too
        view.MayTakeKeyboard = () => View == null || View == view; // refreshed by itself, the other side must not take it
        HookView(view);
    }

    /// <summary>A tab at the end of the strip, not yet active.</summary>
    private Tab NewTab(ITabContent content)
    {
        var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 0, 4, 0) };
        var close = new Button { Content = "\uE711", FontFamily = new FontFamily(Theme.IconFont), FontSize = 10, ToolTip = WithKeys("Close tab", "Close tab"), VerticalAlignment = VerticalAlignment.Center };
        close.SetResourceReference(StyleProperty, "FlTabClose");
        var icon = Theme.Icon(LocationIcons.Folder, 13, LocationIcons.Brush); // set per location in UpdateTabHeader
        var sp = new Grid { Margin = new Thickness(12, 0, 6, 0) };
        sp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        sp.ColumnDefinitions.Add(new ColumnDefinition());
        sp.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(title, 1);
        Grid.SetColumn(close, 2);
        System.Windows.Automation.AutomationProperties.SetName(close, "Close tab");
        sp.Children.Add(icon);
        sp.Children.Add(title);
        sp.Children.Add(close);
        var plate = new Border { Margin = new Thickness(3, 5, 3, 5), CornerRadius = Metrics.Now.RadiusControl, Background = Theme.Brush("Hover"), Visibility = Visibility.Hidden };
        var divider = new Border { Width = 1, Height = 16, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Background = Theme.Brush("Line"), IsHitTestVisible = false };
        var curves = new[] { TabCurve(left: true), TabCurve(left: false) };
        var header = new ChromeRow
        {
            Kind = System.Windows.Automation.Peers.AutomationControlType.TabItem,
            Child = new Grid { Children = { plate, divider, curves[0], curves[1], sp } },
            CornerRadius = new CornerRadius(Metrics.Now.TabCurve, Metrics.Now.TabCurve, 0, 0), Height = Metrics.Now.TitleBarHeight,
            Background = Brushes.Transparent, Width = Metrics.Now.TabWidth,
        };

        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(header, true);

        var tab = new Tab { First = content, Header = header, Title = title, Icon = icon, Close = close, Plate = plate, Divider = divider, Curves = curves };
        var element = (FrameworkElement)content;
        element.Visibility = Visibility.Collapsed;
        _tabs.Add(tab);
        _tabStrip.Children.Add(header);
        (tab.IsFolder ? _sides[0].Folders : _content).Children.Add(element);
        FitTabs();
        PaintTabs();
        UpdateTabHeader(tab);

        header.Press = () => { ActivateTab(tab); BackToFiles(); };
        header.Menu = () => { var m = new ContextMenu(); FillTabMenu(m, tab); return m; };
        close.Click += (_, _) => CloseTab(tab);
        header.MouseLeftButtonDown += (_, e) =>
        {
            _pressedTab = null;
            if (e.OriginalSource is DependencyObject d && VisualTree.FindAncestor<Button>(d) != null) return;
            ActivateTab(tab);
            PressTab(tab, e.GetPosition(_tabStrip).X);
            if (_pressedTab != null) header.CaptureMouse(); // at once: a quick drag has left the tab before it is seen to move
        };
        header.MouseMove += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) { var p = e.GetPosition(_tabStrip); MovePressedTab(tab, p.X, p.Y); } };
        header.MouseLeftButtonUp += (_, _) => DropTab(keep: true);
        header.LostMouseCapture += (_, _) => DropTab(keep: false);
        header.MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) CloseTab(tab); };
        header.MouseEnter += (_, _) => PaintTabs();
        header.MouseLeave += (_, _) => PaintTabs();
        header.MouseRightButtonUp += (_, e) =>
        {
            var m = header.Menu();
            m.PlacementTarget = header;
            m.IsOpen = true;
            e.Handled = true;
        };
        header.AllowDrop = true;
        header.DragOver += (_, e) => { if (tab.IsFolder && (e.Data.GetDataPresent(DataFormats.FileDrop) || WebItems.In(e.Data))) { ActivateTab(tab); } };
        return tab;
    }

    private void DuplicateTab(Tab tab)
    {
        var copy = AddTab(((FolderView)tab.First).CurrentPath, activate: tab.Second == null);
        if (tab.Second == null) return;
        AddSecond(copy, tab.Second.CurrentPath);
        copy.OnSecond = tab.OnSecond;
        ActivateTab(copy);
    }

    private void UpdateTabHeader(Tab tab)
    {
        tab.Title.Text = tab.Caption;
        tab.Icon.Visibility = Settings.ShowTabIcons || tab.Pinned ? Visibility.Visible : Visibility.Collapsed;
        var (glyph, brush) = tab.Pinned ? (PinGlyph, "Accent") : tab.Content.TabIcon;
        tab.Icon.Text = glyph;
        tab.Icon.Foreground = Theme.Brush(brush);
        System.Windows.Automation.AutomationProperties.SetName(tab.Header, "Tab: " + tab.Caption);
        tab.Header.ToolTip = tab.Pinned ? tab.Tip + "\nPinned" : tab.Tip;
        if (tab.Pinned) FitTabs(); // as wide as its name
        if (tab == _active) { Title = tab.Caption + $" – {ProductBranding.Name}"; UpdateAddress(); }
    }

    private void ActivateTab(Tab tab)
    {
        if (_active == tab) return;
        View?.EndRename(RenameEnd.Leave); // a refused name waits in its tab
        if (TwoSides) KeepSplit();
        _active = tab;
        ArrangeSides();
        foreach (var t in _tabs)
            foreach (var e in t.IsFolder ? t.Views : Enumerable.Repeat((FrameworkElement)t.First, 1))
                e.Visibility = t == tab ? Visibility.Visible : Visibility.Collapsed;
        _sidesGrid.Visibility = tab.IsFolder ? Visibility.Visible : Visibility.Collapsed;
        PaintTabs();
        ShowTabChrome();
        Title = tab.Caption + $" – {ProductBranding.Name}";
        if (View is { } view)
        {
            ShowActiveFolder(view);
        }
        else
        {
            EndAddressEdit();
            UpdateSidebarSelection();
            _statusLeft.Text = "";
            _preview.Clear(); // nothing keeps playing out of sight; the folder's tab shows it again
        }
        tab.Content.Shown();
        // after layout: a new tab has no size yet, and scrolling it in now would leave it half hidden behind the + button
        Dispatcher.BeginInvoke(new Action(() => tab.Header.BringIntoView()), DispatcherPriority.Loaded);
    }

    /// <summary>The folder Fyltrix starts in (Settings → startup location): a folder, This PC, or the Desktop.</summary>
    internal string StartupFolder()
    {
        var f = Settings.StartupFolder?.Trim() ?? "";
        if (f.Equals("This PC", StringComparison.OrdinalIgnoreCase)) return FolderView.ThisPC;
        if (f.Length > 0 && Directory.Exists(f)) return f;
        return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    }

    /// <summary>Where a new tab opens (Settings → new tabs open in…).</summary>
    internal string NewTabPath() => Settings.NewTabOpens switch
    {
        NewTabTarget.StartupFolder => StartupFolder(),
        NewTabTarget.ThisPC => FolderView.ThisPC,
        _ => RecentFolder?.CurrentPath ?? FolderView.ThisPC,
    };

    internal void OpenNewTab() => AddTab(NewTabPath(), activate: true);

    /// <summary>Asks before several tabs close at once (Settings → confirm). Tests answer through <see cref="ConfirmForTest"/>.</summary>
    private bool ConfirmCloseTabs(int count, bool closingWindow) =>
        ConfirmForTest?.Invoke(count) ?? Dialogs.Confirm(this, closingWindow ? $"Close {ProductBranding.Name}" : "Close tabs",
            closingWindow ? $"Close {ProductBranding.Name} and its {count} tabs?" : $"Close {count} other tab{(count == 1 ? "" : "s")}?", defaultNo: false);

    internal Func<int, bool>? ConfirmForTest { get; set; }

    private void CloseOtherTabs(Tab keep)
    {
        var others = _tabs.Where(t => t != keep && !t.Pinned).ToList();
        if (others.Count == 0) return;
        if (Settings.ConfirmCloseTabs && others.Count > 1 && !ConfirmCloseTabs(others.Count, closingWindow: false)) return;
        foreach (var t in others) CloseTab(t);
    }

    internal void CloseOtherTabsForTest() => CloseOtherTabs(_active!);

    /// <param name="alsoPinned">Chosen for this tab in its menu; Ctrl+W and the like leave a pinned one open.</param>
    private void CloseTab(Tab tab, bool alsoPinned = false)
    {
        if (tab.Pinned && !alsoPinned) { SetStatus("This tab is pinned. Right-click it to unpin or close it."); return; }
        DropTab(keep: false);
        if (_tabs.Count == 1)
        {
            // as in a browser: without a tab there is no window. Settings may still have a question.
            if (tab.IsFolder || tab.First.CloseTab()) CloseWithLastTab();
            return;
        }
        if (tab.IsFolder)
        {
            RememberClosed(tab);
            foreach (var view in tab.Views) view.Close();
            RemoveTab(tab);
        }
        else tab.First.CloseTab(); // Settings removes its tab itself, also when closed by its own buttons
    }

    private bool _lastTabClosed;

    private void CloseWithLastTab()
    {
        _lastTabClosed = true; // it isn't opened again at the next start
        try { Close(); }
        finally { _lastTabClosed = false; } // the user chose to stay, or the window only hides until copying is done
    }

    private void RemoveTab(Tab tab)
    {
        if (!_tabs.Contains(tab)) return;
        if (_tabs.Count == 1) AddTab(StartupFolder(), activate: false);
        int idx = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        _tabStrip.Children.Remove(tab.Header);
        if (tab.IsFolder) { _sides[0].Folders.Children.Remove((FolderView)tab.First); if (tab.Second != null) _sides[1].Folders.Children.Remove(tab.Second); }
        else _content.Children.Remove((FrameworkElement)tab.First);
        if (_lastFolder == tab) _lastFolder = null;
        FitTabs();
        PaintTabs();
        if (_active == tab)
        {
            _active = null;
            // from Settings back to where the user was
            ActivateTab(!tab.IsFolder && _lastFolder != null ? _lastFolder : _tabs[Math.Min(idx, _tabs.Count - 1)]);
        }
    }

    private void CycleTab(int delta)
    {
        if (_active == null || _tabs.Count < 2) return;
        int i = (_tabs.IndexOf(_active) + delta + _tabs.Count) % _tabs.Count;
        ActivateTab(_tabs[i]);
    }

    // =====================================================================================
    // Favourites
    // =====================================================================================

    private Button? _folderMenuButton;
    internal Button? FolderMenuButton => _folderMenuButton;

    private void AddFavourite(string path)
    {
        if (path == FolderView.ThisPC || !Core.Web.WebFolder.Is(path) && !Directory.Exists(path)) return;
        if (!IsFavourite(path)) Settings.Favourites.Add(path);
        Settings.Save();
        PlacesChanged();
        SetStatus($"Added '{FolderView.NameOf(path)}' to Favourites.");
    }

    // =====================================================================================
    // IFolderHost
    // =====================================================================================

    public void OnSelectionChanged(FolderView view)
    {
        if (view != View) return;
        UpdateToolbarStates();
        var sel = view.SelectedItems;
        int count = view.Items.Count;
        string text = view.IsThisPC ? $"{count} drive{(count == 1 ? "" : "s")}" : $"{count:N0} item{(count == 1 ? "" : "s")}";
        if (view.IsSearchResults && view.IsSearching) text = $"Searching… {count:N0} found";
        if (sel.Count > 0)
        {
            text += $"   |   {sel.Count:N0} selected";
            var files = sel.Where(i => !i.IsDirectory).ToList();
            if (files.Count > 0) text += $"  {FileOps.FormatSize(files.Sum(f => f.Size))}";
            // tags of the selection (there is no Tags column; the list shows them as chips after the name)
            var tags = sel.SelectMany(i => i.Tags).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
            if (tags.Count > 0) text += "   |   " + string.Join("  ", tags.Select(t => "#" + t));
        }
        _statusLeft.Text = text;
        UpdateSearchChrome(); // the stop button turns back into "clear" when a search finishes

        var focused = sel.Count == 1 ? sel[0] : (sel.Count > 1 ? view.FocusedItem : null);
        if (focused is { IsWeb: true }) { PreviewWeb(focused); return; }
        _webPreview?.Cancel();
        if (focused is { IsVirtual: true })
        {
            if (Settings.PreviewVisible || _quickView != null) PreviewVirtual(focused, quickView: false);
            return;
        }
        ++_virtualPreviewVersion;
        string? path = focused?.FullPath;
        if (path != null && _deleting.Contains(path)) path = null; // the list refreshes during a long delete: an open preview would keep the file from going
        if (Settings.PreviewVisible) _preview.Show(path);
        if (_quickView != null && path != null && File.Exists(path)) _quickView.ShowPath(path);
    }

    public void OnNavigated(FolderView view)
    {
        if (!view.IsSearchResults && !view.IsThisPC && !view.IsArchive && Directory.Exists(view.CurrentPath))
        {
            var before = string.Join("|", Settings.RecentFolders.Take(6));
            Settings.AddRecent(view.CurrentPath);
            if (before != string.Join("|", Settings.RecentFolders.Take(6))) RebuildSidebar();
        }
        if (FolderTabs.FirstOrDefault(t => t.First == view) is { Unavailable: not null } opened) opened.Unavailable = null; // used for something else now
        if (ShownBars.FirstOrDefault(b => b.View == view).Bar is not { } bar) return;
        if (view == View)
        {
            UpdateAddress();
            UpdateCommands();
            CheckDestination();
        }
        else { RefreshCrumbs(bar, view); ShowBarButtons(bar, view); }
        if (!view.IsSearchResults && !_suppressSearchEvents && bar.Search.Text.Length > 0)
        {
            _suppressSearchEvents = true;
            bar.Search.Text = "";
            _suppressSearchEvents = false;
        }
        UpdateSearchHint();
    }

    public void OpenItem(FolderView view, FileItem item)
    {
        if (item.IsDirectory) { view.Navigate(item.FullPath); view.FocusList(); }
        else if (item.IsWeb) OpenWeb(item);
        else if (item.IsVirtual) OpenVirtual(item);
        else if (Settings.OpenArchivesAsFolders && ArchiveFormats.IsArchive(item.FullPath)) { view.Navigate(item.FullPath); view.FocusList(); }
        else Shell.Open(item.FullPath);
    }

    public string? CommitRename(FolderView view, FileItem item, string newName, bool select = true)
    {
        if (FileOps.ValidateName(newName) is { } invalid) return invalid;
        ReleasePreviews(new[] { item.FullPath });
        try
        {
            var oldPath = item.FullPath;
            var newPath = FileOps.Rename(oldPath, newName);
            item.Renamed(newPath);
            if (!item.IsDirectory && !string.Equals(Path.GetExtension(oldPath), Path.GetExtension(newPath), StringComparison.OrdinalIgnoreCase))
                SetStatus("Heads up: you changed the file extension.");
            _undo.Push(new RenameUndo(oldPath, newPath));
            Core.Tools.TagStore.Shared.Move(oldPath, newPath);
            if (item.IsDirectory) FolderIconsFollow([(oldPath, newPath)]);
            if (item.IsDirectory) { Settings.MoveFolderViews(oldPath, newPath); Settings.Save(); } // the folder keeps its view
            _ = view.Refresh(select ? new[] { newPath } : null);
            RefreshOtherViews(view, Path.GetDirectoryName(newPath));
            return null;
        }
        catch (Exception ex) { return ex.Message; }
    }

    public void ShowRenameProblem(string problem) => Dialogs.Message(this, problem, "Rename", MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>A click anywhere in the window ends a rename, as in File Explorer; most of the window never takes the keyboard, so
    /// losing it isn't enough. False when the name was refused: the click then does nothing else.</summary>
    internal bool EndRenames(RenameEnd how, object? clicked = null)
    {
        bool done = true;
        foreach (var view in FolderViews.Where(v => v.IsRenaming && v.IsVisible && !v.IsInRenameBox(clicked)).ToList())
            done &= view.EndRename(how);
        return done;
    }

    /// <summary>The user went to another window.</summary>
    internal void LeaveRenames() { foreach (var view in FolderViews) view.RenameFocusGone(); }

    public void DropFiles(FolderView view, string[] files, string targetDir, DragDropEffects effect)
    {
        if (effect is not (DragDropEffects.Copy or DragDropEffects.Move)) return;
        // after the drag-and-drop loop has returned; the transfer itself runs off the UI thread
        Dispatcher.BeginInvoke(new Action(() => DropTask = TransferAsync(files, targetDir, effect == DragDropEffects.Move)));
    }

    internal Task DropTask { get; private set; } = Task.CompletedTask;

    public void SetStatus(string message)
    {
        _statusRight.Text = message;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    // =====================================================================================
    // Context menu
    // =====================================================================================

    public ContextMenu BuildContextMenu(FolderView view, IList<FileItem> sel)
    {
        RefreshClipboardState();
        var menu = FilterMenu(BuildContextMenuCore(view, sel));
        ApplyMenuAvailability(menu, view, sel);
        return menu;
    }

    private ContextMenu BuildContextMenuCore(FolderView view, IList<FileItem> sel)
    {
        var m = new ContextMenu();
        var files = sel.Where(i => !i.IsDirectory).ToList();
        bool canPaste = Availability(view, sel, executing: true).Paste;

        if (view.IsWeb) { AddWebMenuItems(m, view, sel); return m; }

        if (sel.Count == 0 && view.IsArchive)
        {
            var archive = view.ArchiveFile!;
            var dir = Path.GetDirectoryName(archive)!;
            m.Items.Add(Theme.MenuItem("Extract all here", "\uE8B7", () => _ = ExtractAsync(archive, dir, null, ConflictPolicy.Ask, null, null, true, false)).Id("extract-all-here"));
            m.Items.Add(Theme.MenuItem("Extract all to…", "\uE8B7", () => ExtractWithDialog(archive, null, null)).Id("extract-all-to"));
            m.Items.Add(new Separator());
            m.Items.Add(Theme.MenuItem("Refresh", "\uE72C", RefreshActive, Keys("Refresh")).Id("refresh"));
            m.Items.Add(Theme.MenuItem("Close archive", "\uE74A", () => { view.Navigate(dir, select: archive); view.FocusList(); }).Id("archive-close"));
            m.Items.Add(Theme.MenuItem("Copy archive path", "\uE8C8", () => SetClipboardText(archive)).Id("copy-archive-path"));
            return m;
        }

        if (sel.Count == 0)
        {
            bool real = view.CanModify;
            // Windows 11 style: a row of icons on top; on the background only Paste (into the folder shown).
            AddActionBar(m, BackgroundActions(canPaste));
            m.Items.Add(Theme.MenuItem("New folder", "\uE8F4", NewFolder, Keys("New folder"), real).Id("new-folder"));
            m.Items.Add(Theme.SubMenu("New", "\uE710", real ? NewMenuItems() : Array.Empty<object>(), real).Id("new"));
            m.Items.Add(Theme.MenuItem(_undo.CanUndo ? "Undo: " + Shorten(_undo.NextDescription!) : "Undo", "\uE7A7", Undo, Keys("Undo"), _undo.CanUndo).Id("undo"));
            m.Items.Add(new Separator());
            m.Items.Add(Theme.MenuItem("Refresh", "\uE72C", RefreshActive, Keys("Refresh")).Id("refresh"));
            m.Items.Add(Theme.MenuItem(Settings.ShowHidden ? "Hide hidden files" : "Show hidden files", "\uE890", ToggleHidden, Keys("Show hidden files")).Id("show-hidden"));
            if (real)
            {
                var here = view.CurrentPath;
                m.Items.Add(new Separator());
                m.Items.Add(OpenInMenu(here, explorer: "Open in File Explorer", explorerId: "open-explorer"));
                m.Items.Add(Theme.MenuItem("Copy folder path", "\uE8C8", () => SetClipboardText(here)).Id("copy-folder-path"));
                m.Items.Add(Theme.MenuItem("Add folder to Favourites", "\uE734", () => AddFavourite(here)).Id("favourite-add-folder"));
                m.Items.Add(MenuGroup.Create("Tools", "\uE90F", "group-tools",
                    Theme.MenuItem("Advanced search here…", "\uE721", AdvancedSearch, Keys("Advanced search…")).Id("search-here"),
                    Theme.MenuItem("Find duplicates here…", "\uE8C8", () => FindDuplicates(new[] { here })).Id("duplicates-here"),
                    Theme.MenuItem("Folder sizes…", "\uEDA2", () => FolderSizes(here)).Id("folder-sizes")));
                m.Items.Add(new Separator());
                m.Items.Add(Theme.MenuItem("Properties", "\uE946", () => Shell.Properties(here, this)).Id("properties"));
            }
            return m;
        }

        var first = sel[0];
        if (!view.IsArchive && !first.IsDrive) AddActionBar(m, ItemActions(view, sel));
        var open = Theme.MenuItem("Open", "\uE8E5", () => OpenItem(view, first), "Enter").Id("open");
        open.FontWeight = FontWeights.SemiBold;
        m.Items.Add(open);
        if (sel.Count == 1 && first.IsDirectory)
        {
            m.Items.Add(Theme.MenuItem("Open in new tab", "\uE8A7", () => AddTab(first.FullPath, activate: true)).Id("open-new-tab"));
            if (!first.IsVirtual && !view.IsArchive)
                m.Items.Add(OpenInMenu(first.FullPath, explorer: first.IsDrive ? null : "Show in File Explorer", explorerId: "show-in-explorer"));
        }
        if (sel.Count == 1 && !first.IsDirectory && !first.IsVirtual)
            m.Items.Add(Theme.MenuItem("Open with…", "\uE7AC", () => Shell.OpenWith(first.FullPath, this)).Id("open-with"));
        // As in File Explorer: only for one program/script/shortcut whose type registers Windows' "runas" verb.
        if (sel.Count == 1 && !first.IsDirectory && !first.IsVirtual && !first.IsDrive && !view.IsArchive && Elevation.CanRunAsAdministrator(first.FullPath))
            m.Items.Add(Theme.MenuItem("Run as administrator", "\uEA18", () => _ = RunAsAdministratorAsync(first.FullPath)).Id("run-as-administrator"));
        if (sel.Count == 1 && IsBrowsableArchive(first) && Settings.OpenArchivesAsFolders)
            m.Items.Add(Theme.MenuItem("Open with default app", "\uE8A7", () => Shell.Open(first.FullPath)).Id("open-default-app"));
        if (view.IsSearchResults)
            m.Items.Add(Theme.MenuItem("Open file location", "\uE838", () => { var p = first.FullPath; view.Navigate(first.Folder, select: p); }).Id("open-location"));
        if (files.Count >= 1)
            m.Items.Add(Theme.MenuItem("Quick view", "\uE7B3", () => ToggleQuickView(files[0].FullPath), Keys("Quick view")).Id("quick-view"));
        if (view.IsArchive)
        {
            m.Items.Add(new Separator());
            m.Items.Add(Theme.MenuItem("Copy", "\uE8C8", () => CopyVirtual(view, sel), Keys("Copy")).Id("copy"));
            m.Items.Add(Theme.MenuItem("Copy path", "\uE71B", () => SetClipboardText(string.Join(Environment.NewLine, sel.Select(s => s.FullPath))), Keys("Copy path")).Id("copy-path"));
            AddArchiveMenuItems(m, view, sel);
            return m;
        }
        if (files.Count == 2 && sel.Count == 2)
            m.Items.Add(Theme.MenuItem("Compare these two", "\uE8AB", CompareSelection, Keys("Compare files")).Id("compare"));

        var onDisk = sel.Where(i => !i.IsDrive && !i.IsVirtual).ToList();
        m.Items.Add(new Separator());
        m.Items.Add(Theme.MenuItem("Copy path", "\uE71B", () => SetClipboardText(string.Join(Environment.NewLine, sel.Select(s => s.FullPath))), Keys("Copy path")).Id("copy-path"));
        var targets = sel.Select(s => s.FullPath).ToList(); // in selection order
        m.Items.Add(MenuGroup.Create("Send to", "\uE724", "group-send",
            CanSendToDesktop(sel) ? Theme.MenuItem("Desktop (create shortcut)", "\uE7F4", () => _ = SendToDesktopAsync(targets)).Id("send-to-desktop").Alone("Send to Desktop (create shortcut)") : null,
            onDisk.Count > 0 ? ShareItem(onDisk) : null));
        AddArchiveMenuItems(m, view, sel);
        if (onDisk.Count > 0) m.Items.Add(TagsMenu(onDisk));
        if (sel.All(s => s.IsDirectory) && FolderIconMenu(onDisk.Select(s => s.FullPath).ToList()) is { } icons) m.Items.Add(icons);
        if (sel.All(s => s.IsDirectory))
            m.Items.Add(Theme.MenuItem(sel.Count == 1 ? "Add to Favourites" : "Add all to Favourites", "\uE734", () => { foreach (var s in sel) AddFavourite(s.FullPath); }).Id("favourite-add"));
        bool anyBlocked = files.Take(200).Any(f => { try { return Native.HasMarkOfTheWeb(f.FullPath); } catch { return false; } });
        m.Items.Add(MenuGroup.Create("Tools", "\uE90F", "group-tools", ToolItems(view, onDisk).Concat(new object?[]
        {
            anyBlocked ? Theme.MenuItem("Unblock (downloaded-file mark)", "\uEA18", () => UnblockSelection()).Id("unblock") : null,
            new Separator(),
            first.IsDrive ? null : Theme.MenuItem("Delete permanently", "\uE74D", () => DeleteSelection(true), Keys("Delete permanently")).Id("delete-permanently"),
        }).ToArray()));
        if (CustomActionsMenu(onDisk) is { } actions) m.Items.Add(actions);

        m.Items.Add(new Separator());
        if (!first.IsDrive && !(sel.Count == 1 && first.IsDirectory)) // one folder has it in "Open in"
            m.Items.Add(Theme.MenuItem("Show in File Explorer", "\uE838", () => Shell.ShowInExplorer(first.FullPath)).Id("show-in-explorer"));
        m.Items.Add(Theme.MenuItem("Properties", "\uE946", () => Shell.Properties(first.FullPath, this), Keys("Properties")).Id("properties"));
        return m;
    }

    /// <summary>The programs a folder can be opened in, in the same order wherever this menu is.</summary>
    /// <param name="explorer">The caption outside the submenu; null for a drive.</param>
    private MenuItem OpenInMenu(string folder, string? explorer, string explorerId) => MenuGroup.Create("Open in", "\uE8A7", "group-open-in",
        IdeItems(folder).Cast<object?>().Concat(new object?[]
        {
            Terminal.CanOpen(TerminalShell.CommandPrompt, folder) ? Theme.ImageMenuItem("Command Prompt", ShellInfo.Icon(Terminal.CommandPrompt, false), () => OpenTerminal(TerminalShell.CommandPrompt, folder)).Id("open-command-prompt").Alone("Open Command Prompt here") : null,
            Theme.ImageMenuItem("PowerShell", ShellInfo.Icon(Terminal.WindowsPowerShell, false), () => OpenTerminal(TerminalShell.PowerShell, folder)).Id("open-powershell").Alone("Open PowerShell here"),
            GitBash.CanOpenIn(folder) ? Theme.MenuItem("Git Bash", "\uEC7A", () => OpenGitBash(folder)).Id("open-git-bash").Alone("Open Git Bash here") : null,
            explorer != null ? Theme.MenuItem("File Explorer", "\uE838", () => Shell.ShowInExplorer(folder)).Id(explorerId).Alone(explorer) : null,
        }).ToArray());

    /// <summary>Tests: replaces the real elevated launch (path, owner) → Win32 error code; never shows a UAC prompt.</summary>
    internal Func<string, IntPtr, int>? RunAsAdministratorForTest { get; set; }
    internal Task RunAsTask { get; private set; } = Task.CompletedTask;

    /// <summary>Tests: receives the Git Bash or terminal process instead of starting it.</summary>
    internal Action<System.Diagnostics.ProcessStartInfo>? StartProcessForTest { get; set; }

    private void OpenTerminal(TerminalShell shell, string folder)
    {
        try
        {
            var info = Terminal.StartInfo(shell, folder);
            if (StartProcessForTest is { } test) test(info);
            else System.Diagnostics.Process.Start(info)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { Dialogs.Message(this, ex.Message, ProductBranding.Name, MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    /// <summary>Opens the user's Git Bash in <paramref name="folder"/> (one process per click).</summary>
    private void OpenGitBash(string folder)
    {
        var launcher = GitBash.Launcher;
        if (launcher == null || !GitBash.IsSupportedFolder(folder)) { SetStatus("Git Bash isn't available for this folder."); return; }
        var info = GitBash.StartInfo(launcher, folder);
        try
        {
            if (StartProcessForTest is { } test) test(info);
            else System.Diagnostics.Process.Start(info)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Diagnostics.Log("Open Git Bash here", ex);
            SetStatus("Couldn't start Git Bash: " + ex.Message);
        }
    }

    /// <summary>Runs a program elevated through Windows (UAC). The prompt is awaited off the UI thread so Fyltrix keeps
    /// painting; declining it is not an error.</summary>
    private Task RunAsAdministratorAsync(string path)
    {
        var owner = Hwnd;
        var hook = RunAsAdministratorForTest;
        return RunAsTask = Run();
        async Task Run()
        {
            int error = hook != null ? hook(path, owner) : await FileOps.RunOnShellThreadAsync(() => Elevation.RunAsAdministrator(path, owner));
            var name = Path.GetFileName(path);
            if (error == 0) SetStatus($"Started '{name}' as administrator.");
            else if (error == Elevation.ErrorCancelled) SetStatus($"'{name}' was not started (administrator permission was declined).");
            else
            {
                Diagnostics.Info("Run as administrator", $"ShellExecuteEx runas failed: {error}", Path.GetExtension(path));
                SetStatus($"Couldn't run '{name}' as administrator: {Elevation.Explain(error)}.");
            }
        }
    }

    private static string Shorten(string s) => s.Length > 50 ? s.Substring(0, 47) + "…" : s;

    // =====================================================================================
    // Commands
    // =====================================================================================

    private void UpdateAddress()
    {
        if (View == null) return;
        // the active tab changed while a path was being typed: drop the edit (it belongs to the other tab)
        if (Bar.AddressEditing && !ReferenceEquals(Bar.AddressEditView, View)) { EndAddressEdit(); return; }
        UpdateSidebarSelection();
        RefreshCrumbs(Bar, View);
        if (Bar.AddressEditing) return;
        _address.Text = AddressText(View);
        UpdateSearchHint();
    }

    private void UpdateSearchHint() => UpdateSearchChrome();

    private void UpdateCommands()
    {
        if (View == null) return;
        ShowBarButtons(Bar, View);
        _btnUndo.IsEnabled = _undo.CanUndo;
        UpdateToolbarStates();
        _btnUndo.ToolTip = _undo.CanUndo ? WithKeys($"Undo: {_undo.NextDescription}", "Undo") : "Nothing to undo";
        UpdateFavouriteButton();
    }

    internal string StatusText => _statusLeft.Text;
    internal void RefreshActiveForTest() => RefreshActive();

    private void RefreshActive()
    {
        if (View == null) return;
        if (View.IsSearchResults) View.StartSearch(View.SearchQuery);
        else _ = View.Refresh();
    }

    private void RefreshOtherViews(FolderView except, string? folder)
    {
        if (folder == null) return;
        foreach (var view in FolderViews)
            if (view != except && string.Equals(view.CurrentPath, folder, StringComparison.OrdinalIgnoreCase))
                _ = view.Refresh();
    }

    private void RefreshFolders(IEnumerable<string> folders)
    {
        var set = new HashSet<string>(folders.Select(f => f.TrimEnd('\\')), StringComparer.OrdinalIgnoreCase);
        foreach (var view in FolderViews)
            if (set.Contains(view.CurrentPath.TrimEnd('\\'))) _ = view.Refresh();
    }

    private void ReleasePreviews(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        _preview.ReleaseIfShowing(list);
        _quickView?.Release(list);
        foreach (var w in _compareWindows) w.Release(list);
    }

    private void ToggleHidden()
    {
        Settings.ShowHidden = !Settings.ShowHidden;
        foreach (var view in FolderViews) _ = view.Refresh();
        SetStatus(Settings.ShowHidden ? "Showing hidden files." : "Hidden files are hidden.");
    }

    private void SetClipboardText(string text)
    {
        try { _clipboard.Write(new DataObject(DataFormats.UnicodeText, text)); RefreshClipboardState(); } catch { }
    }

    private void CopySelection(bool cut)
    {
        var view = View;
        if (view == null) return;
        var sel = view.SelectedItems.ToList();
        if (!Availability(view, sel, executing: true).Allows(cut ? "cut" : "copy")) return;
        if (view.IsWeb) { if (!cut) CopyWeb(sel); return; }
        if (view.IsArchive)
        {
            if (cut) { SetStatus("Archives are read-only here. Use Copy, or extract the files first."); return; }
            CopyVirtual(view, sel);
            return;
        }
        var paths = new StringCollection();
        paths.AddRange(sel.Select(s => s.FullPath).ToArray());
        var data = new DataObject();
        data.SetFileDropList(paths);
        data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(cut ? 2 : 5)));
        try { _clipboard.Write(data); RefreshClipboardState(); }
        catch (Exception ex) { SetStatus("Clipboard is busy: " + ex.Message); return; }

        _cutPaths.Clear();
        if (cut) foreach (var s in sel) _cutPaths.Add(s.FullPath);
        foreach (var v in FolderViews) MarkCut(v);
        RememberClipboard(sel.Select(s => s.FullPath).ToList(), cut);
        SetStatus($"{(cut ? "Cut" : "Copied")} {sel.Count} item{(sel.Count == 1 ? "" : "s")}.");
    }

    private void MarkCut(FolderView view)
    {
        foreach (var i in view.Items) i.IsCut = _cutPaths.Count > 0 && _cutPaths.Contains(i.FullPath);
    }

    private void Paste()
    {
        if (View == null || !CanExecute("paste")) return;
        if (View.IsWeb) { SetStatus("Nothing can be added to a web folder."); return; }
        if (View.IsArchive) { SetStatus("Archives are read-only here. Extract the archive to add or change files."); return; }
        if (!View.CanModify) return;
        PasteInto(View.CurrentPath);
    }

    internal Task PasteTask { get; private set; } = Task.CompletedTask;
    private void PasteInto(string targetDir) => PasteTask = RunUpdateTrackedPasteAsync(targetDir);

    private async Task PasteIntoAsync(string targetDir)
    {
        if (!FileAccessPolicy.WritableDirectory(targetDir)) return;
        string[] files;
        bool move = false;
        try
        {
            var data = _clipboard.Read();
            if (data == null) return;
            if (WebItems.Read(data) is { } fromWeb) { StartDownload(fromWeb, targetDir); return; }
            // File drops take priority over images, including when the advertised file data is invalid.
            if (!data.GetDataPresent(DataFormats.FileDrop))
            {
                if (!ClipboardImageFile.HasImage(data)) return;
                var image = ClipboardImageFile.Capture(data, _clipboard);
                var when = DateTime.Now;
                var path = await Task.Run(() => ClipboardImageFile.Save(targetDir, image.Png, image.Bitmap, when));
                if (_commandsClosed) return;
                _undo.Push(new CreatedUndo($"Paste '{Path.GetFileName(path)}'", new[] { path }));
                foreach (var view in FolderViews)
                    if (AppSettings.SameFolder(view.CurrentPath, targetDir)) await view.Refresh(new[] { path });
                SetStatus($"Saved '{Path.GetFileName(path)}'.");
                return;
            }
            files = data.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>();
            if (files.Length == 0 || files.Any(p => !File.Exists(p) && !Directory.Exists(p))) { SetStatus("The clipboard files are no longer available."); return; }
            if (data?.GetData("Preferred DropEffect") is MemoryStream ms && ms.Length >= 4)
            {
                var buf = new byte[4];
                ms.Position = 0;
                ms.Read(buf, 0, 4);
                move = (BitConverter.ToInt32(buf, 0) & 2) != 0;
            }
        }
        catch (Exception ex) { SetStatus("Couldn't read the clipboard: " + ex.Message); return; }

        var result = await TransferAsync(files, targetDir, move);
        if (move) CompleteCutPaste(files, result);
    }

    internal Func<string, (ConflictChoice choice, bool applyToAll)>? ConflictForTest { get; set; }
    /// <summary>Copies, moves, deletes and undo in progress (each on its own shell thread). Closing Fyltrix waits for them.</summary>
    private int _activeTransfers;
    internal int ActiveTransferCount => _activeTransfers;
    /// <summary>Tests: runs on the shell thread at the start of each transfer (e.g. to hold it open while the UI is used).</summary>
    internal Action? TransferStartedForTest { get; set; }
    /// <summary>Tests: replaces the "still running" message shown when closing is refused during a transfer.</summary>
    internal Action<int>? TransferCloseBlockedForTest { get; set; }

    /// <summary>Called on a transfer's shell thread: shows the prompt on the UI thread (non-modal) and waits only this
    /// transfer for the answer.</summary>
    private (ConflictChoice, bool) AskConflictFromShellThread(string target)
    {
        var answer = new TaskCompletionSource<(ConflictChoice, bool)>(TaskCreationOptions.RunContinuationsAsynchronously);
        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                if (ConflictForTest is { } test) answer.TrySetResult(test(target));
                else ConflictDialog.Prompt(this, target, (choice, all) => answer.TrySetResult((choice, all)));
            }
            catch (Exception ex) { answer.TrySetException(ex); }
        }));
        return answer.Task.GetAwaiter().GetResult();
    }

    private async Task<TransferResult> TransferAsync(IList<string> files, string targetDir, bool move)
    {
        using var updateWork = TrackUpdateWork();
        if (files.Count == 0) return new TransferResult();
        // The sources and destination are fixed now: navigating, switching tabs or a new clipboard selection while
        // the transfer runs does not change what it does.
        var sources = files.ToArray();
        if (move) ReleasePreviews(sources);
        _activeTransfers++;
        TransferResult result;
        try
        {
            // Off the UI thread, with no owner window: Fyltrix stays usable and its window can be brought above the
            // shell's progress dialog. Name conflicts are still asked on the UI thread, one at a time.
            var startedForTest = TransferStartedForTest;
            result = await FileOps.RunOnShellThreadAsync(() =>
            {
                startedForTest?.Invoke();
                return FileOps.Transfer(sources, targetDir, move, IntPtr.Zero, AskConflictFromShellThread);
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Report what is known; whatever already reached the destination is refreshed below.
            Diagnostics.Log("File operation", ex, move ? "move" : "copy");
            result = new TransferResult { Cancelled = true };
            result.Errors.Add($"The {(move ? "move" : "copy")} stopped: {ex.Message}");
        }
        finally { _activeTransfers--; }
        RequestDriveRefresh(immediate: true); // both drives of a cross-drive move or paste, even when neither folder is shown
        foreach (var (from, to) in result.Moved) Core.Tools.TagStore.Shared.Move(from, to);
        FolderIconsFollow(result.Moved);

        var verb = move ? "Move" : "Copy";
        int done = move ? result.Moved.Count : result.Created.Count;
        if (done > 0 || result.Replaced.Count > 0)
        {
            var desc = $"{verb} {done} item{(done == 1 ? "" : "s")} to '{Path.GetFileName(targetDir.TrimEnd('\\'))}'";
            if (move) _undo.Push(new MoveUndo(desc, result.Moved, result.Replaced));
            else _undo.Push(new CreatedUndo(desc, result.Created, result.Replaced));
        }

        var affected = new List<string> { targetDir };
        if (move) affected.AddRange(result.Moved.Select(m => Path.GetDirectoryName(m.from) ?? ""));
        RefreshFolders(affected);
        foreach (var (_, view) in ShownBars) // what arrived is selected, also on the side without the focus
            if (AppSettings.SameFolder(view.CurrentPath, targetDir)) _ = view.Refresh(move ? result.Moved.Select(m => m.to) : result.Created);

        if (result.Errors.Count > 0)
            Dialogs.Message(this, string.Join("\n", result.Errors), verb, MessageBoxButton.OK, MessageBoxImage.Warning);
        SetStatus(result.Cancelled ? $"{verb} cancelled after {done} item{(done == 1 ? "" : "s")}." : $"{(move ? "Moved" : "Copied")} {done} item{(done == 1 ? "" : "s")}.");
        return result;
    }

    internal Func<IList<string>, bool, IntPtr, bool>? DeleteFilesForTest { get; set; }
    internal Func<string, DateTime, string?>? RestoreDeletedForTest { get; set; }
    internal Func<int, bool>? ConfirmPermanentDeleteForTest { get; set; }
    internal string OperationStatusForTest => _statusRight.Text;

    /// <summary>Tests: deletes on the background thread instead of the real Recycle Bin (<see cref="DeleteFilesForTest"/> answers at once).</summary>
    internal Func<IList<string>, bool, bool>? DeleteInBackgroundForTest { get; set; }
    internal Task DeleteTask { get; private set; } = Task.CompletedTask;
    internal Task UndoTask { get; private set; } = Task.CompletedTask;
    private readonly List<Task> _deletes = new();
    private readonly HashSet<string> _deleting = new(StringComparer.OrdinalIgnoreCase);
    private bool _undoWaits;

    private void DeleteSelection(bool permanent)
    {
        var delete = DeleteTask = DeleteSelectionAsync(permanent);
        if (delete.IsCompleted) { delete.GetAwaiter().GetResult(); return; }
        _deletes.Add(delete);
        _ = Report(delete, "Delete", () => _deletes.Remove(delete));
    }

    /// <summary>Nobody waits for work in the background, so an unexpected error is told here.</summary>
    private async Task Report(Task work, string what, Action? done = null)
    {
        try { await work; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Diagnostics.Log(what, ex);
            SetStatus($"{what} stopped: {ex.Message}");
        }
        done?.Invoke();
    }

    /// <summary>What Windows deleted, and whether it did everything.</summary>
    private static (bool Ok, List<string> Gone) DeleteNow(IList<string> paths, Func<bool> delete)
    {
        bool ok;
        try { ok = delete(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException) { Diagnostics.Log("Delete", ex); ok = false; }
        return (ok, paths.Where(p => !FileOps.Exists(p)).ToList()); // what is really gone, whatever was reported
    }

    /// <summary>Deletes the selection on a thread of its own, so the window stays usable. Everything the user decides comes first;
    /// afterwards the window may show something else.</summary>
    private async Task DeleteSelectionAsync(bool permanent)
    {
        using var updateWork = TrackUpdateWork();
        var view = View;
        if (view == null) return;
        var sel = view.SelectedItems.ToList();
        if (_deleting.Count > 0 && sel.Any(i => _deleting.Contains(i.FullPath))) { SetStatus("These items are already being deleted."); return; }
        if (!Availability(view, sel, executing: true).Delete) return;
        if (permanent)
        {
            var what = sel.Count == 1 ? $"'{sel[0].Name}'" : $"these {sel.Count} items";
            bool confirmed = ConfirmPermanentDeleteForTest?.Invoke(sel.Count) ??
                Dialogs.Message(this, $"Permanently delete {what}?\nThis can't be undone.", "Delete permanently",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
            if (!confirmed) return;
        }
        // Confirmation/native dialogs can pump navigation or filesystem changes. Keep
        // the original selection, but never act on paths that have become invalid.
        if (!Availability(view, sel, executing: true).Delete) { SetStatus("The selected items are no longer available."); return; }

        // pick the item to select afterwards (like Explorer)
        var items = view.Items.ToList();
        // by path: the list may have been read again while the question was open, and has other items for the same files then
        var selected = sel.Select(i => i.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int firstIndex = items.FindIndex(i => selected.Contains(i.FullPath));
        var remaining = items.Where(i => !selected.Contains(i.FullPath)).ToList();
        string? next = remaining.Count == 0 ? null : remaining[Math.Clamp(firstIndex, 0, remaining.Count - 1)].FullPath;

        var paths = sel.Select(s => s.FullPath).ToList();
        var folder = view.CurrentPath;
        ReleasePreviews(paths);
        var when = DateTime.UtcNow;
        (bool Ok, List<string> Gone) result;
        _deleting.UnionWith(paths);
        _activeTransfers++; // closing waits for it, as for a copy
        try
        {
            if (DeleteFilesForTest is { } test) result = DeleteNow(paths, () => test(paths, permanent, Hwnd));
            else
            {
                SetStatus($"Deleting {paths.Count} item{(paths.Count == 1 ? "" : "s")}…");
                // no owner window, as for a copy: Windows would block the owner while its own window is open
                var delete = DeleteInBackgroundForTest ?? ((p, forGood) => FileOps.Delete(p, forGood, IntPtr.Zero));
                result = await FileOps.RunOnShellThreadAsync(() => DeleteNow(paths, () => delete(paths, permanent)));
            }
        }
        finally
        {
            _activeTransfers--;
            _deleting.ExceptWith(paths);
        }
        var (ok, gone) = result;
        RequestDriveRefresh(immediate: true);
        if (!permanent && gone.Count > 0) _undo.Push(new DeleteUndo(gone, when, RestoreDeletedForTest ?? RecycleBin.Restore));
        if (FolderViews.Contains(view) && AppSettings.SameFolder(view.CurrentPath, folder))
        {
            // the next item, unless the user has gone on meanwhile: chose something else, or is typing
            var deleted = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool untouched = view.SelectedItems.All(i => deleted.Contains(i.FullPath)) && !view.IsRenaming && Keyboard.FocusedElement is not TextBox;
            _ = view.Refresh(!untouched ? null : next != null ? new[] { next } : Array.Empty<string>());
        }
        RefreshOtherViews(view, folder);
        SetStatus(ok && gone.Count == paths.Count
            ? $"{(permanent ? "Permanently deleted" : "Moved to Recycle Bin:")} {gone.Count} item{(gone.Count == 1 ? "" : "s")}.{(permanent ? "" : UndoHint)}"
            : $"Delete stopped. {gone.Count} item{(gone.Count == 1 ? "" : "s")} deleted; {paths.Count - gone.Count} remaining.");
    }

    private void Undo()
    {
        var undo = UndoTask = UndoAsync();
        if (undo.IsCompleted) undo.GetAwaiter().GetResult();
        else _ = Report(undo, "Undo");
    }

    /// <summary>A rename is undone at once, everything else on a thread of its own, one step after the other.</summary>
    private static Task<string?> RunUndo(IUndoAction action, Func<string?> undo) =>
        action.IsQuick ? Task.FromResult(undo()) : FileOps.RunOnShellThreadAsync(undo);

    private async Task UndoAsync()
    {
        using var updateWork = TrackUpdateWork();
        if (_undo.Running) { SetStatus("An undo is still running."); return; }
        if (_undoWaits) return;
        if (_deletes.Count > 0)
        {
            // Ctrl+Z right after Del means that delete. Its step exists only when it is done; until then the newest is an older one.
            var before = _undo.Newest;
            SetStatus("The undo follows when the delete is done…");
            _undoWaits = true;
            try { await Task.WhenAll(_deletes.ToList()); }
            catch (Exception) { } // reported where it happened
            finally { _undoWaits = false; }
            if (ReferenceEquals(before, _undo.Newest)) { SetStatus("Nothing went to the Recycle Bin, so nothing was undone."); return; }
        }
        if (!_undo.CanUndo) { SetStatus("Nothing to undo."); return; }
        _preview.Clear();
        _quickView?.Close();
        IUndoAction? again = null;
        while (true)
        {
            if ((again ?? _undo.Newest) is { IsQuick: false } next) SetStatus($"Undoing: {next.Description}…");
            IUndoAction? action;
            string? error;
            _activeTransfers++;
            try { (action, error) = await _undo.UndoAsync(IntPtr.Zero, RunUndo, again); }
            finally { _activeTransfers--; }
            if (action == null) return;
            RequestDriveRefresh(immediate: true); // an undone copy, move or delete changes free space
            FolderIconsFollow(action.Moves.Where(m => Directory.Exists(m.from) && !Directory.Exists(m.to)).Select(m => (m.to, m.from)));
            RefreshFolders(action.AffectedFolders);
            if (error == null) { SetStatus("Undone: " + action.Description); return; }
            if (error == UndoManager.Cancelled) { SetStatus("Undo was cancelled. Undo tries again."); return; }
            // The step is still there. Skipping it is the way to the older steps when it can never work.
            var choice = UndoFailedForTest?.Invoke(error) ?? (UndoFailedChoice)Dialogs.Choose(this, "Undo",
                $"This could not be undone completely:\n\n{error}", "Try again", "Skip this step", "Close");
            if (choice == UndoFailedChoice.TryAgain) { again = action; continue; }
            if (choice == UndoFailedChoice.Skip) { _undo.Skip(action); SetStatus("Skipped: " + action.Description); }
            else SetStatus("Not undone. Undo tries again.");
            return;
        }
    }

    internal enum UndoFailedChoice { TryAgain, Skip, Keep }
    internal Func<string, UndoFailedChoice>? UndoFailedForTest { get; set; }

    private async void NewFolder()
    {
        if (View == null || !CanExecute("newfolder")) return;
        try
        {
            var view = View;
            var path = FileOps.NewFolder(view.CurrentPath);
            _undo.Push(new CreatedUndo($"Create folder '{Path.GetFileName(path)}'", new[] { path }));
            await view.Refresh(new[] { path });
            view.BeginRename();
        }
        catch (Exception ex) { Dialogs.Message(this, ex.Message, "New folder", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void UnblockSelection()
    {
        if (View == null) return;
        int n = 0;
        foreach (var f in View.SelectedItems.Where(i => !i.IsDirectory))
            if (Native.HasMarkOfTheWeb(f.FullPath) && Native.Unblock(f.FullPath)) n++;
        SetStatus($"Unblocked {n} file{(n == 1 ? "" : "s")}.");
        _preview.Reload();
    }

    /// <summary>Remembers the width the user chose, not the smaller one a narrow window allows (<see cref="FitPreview"/>).</summary>
    private void KeepPreviewWidth()
    {
        if (Settings.PreviewVisible && _previewCol.Width is { IsAbsolute: true, Value: > 50 } chosen) Settings.PreviewWidth = chosen.Value;
    }

    /// <summary>In a narrow window the preview gives way: otherwise it, and the buttons above it, would lie outside the window.</summary>
    private void FitPreview()
    {
        const double least = 120, usual = 200; // with less room than that, there is no preview
        // the frame's width: the body's own is that of its columns, even where they don't fit
        double width = _frame.ActualWidth - _frame.Padding.Left - _frame.Padding.Right - _body.Margin.Left - _body.Margin.Right;
        double room = _fullScreen != null || _frame.ActualWidth <= 0 ? double.PositiveInfinity
            : width - _sidebarCol.ActualWidth - 2 * Metrics.Now.SplitterWidth - (TwoSides ? 2 * Metrics.Now.FileListMinWidth + Metrics.Now.SplitterWidth : Metrics.Now.FileListMinWidth);
        if (room < least) room = 0;
        bool settings = _active is { IsFolder: false };
        if (settings) room = 0;
        if (_fullScreen == null) _content.Margin = new Thickness(8, 2, settings || TwoSides && !(Settings.PreviewVisible && room > 0) ? 8 : 0, 9); // what reaches the right edge stays clear of the panel's border
        _previewCol.MinWidth = Settings.PreviewVisible ? Math.Min(usual, room) : 0;
        _previewCol.MaxWidth = room;
        if (_fullScreen == null) _previewSplitCol.Width = new GridLength(Settings.PreviewVisible && room > 0 ? Metrics.Now.SplitterWidth : 0);
    }

    private void SetPreviewVisible(bool visible)
    {
        if (!visible) KeepPreviewWidth();
        Settings.PreviewVisible = visible;
        _previewCol.Width = visible ? new GridLength(Math.Clamp(Settings.PreviewWidth, 250, 2000)) : new GridLength(0);
        FitPreview();
        _preview.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_btnPreview != null) _btnPreview.Background = visible ? Theme.Brush("Bg3") : Brushes.Transparent;
        if (visible && View != null) OnSelectionChanged(View);
        else
        {
            _preview.Clear();
            // Hidden for a while: give the preview engine's memory back (~130-500 MB in WebView2's processes). Not at once, so
            // hiding and showing the pane again soon stays instant; when shown later the engine starts again (~1 s).
            _releasePreview ??= new DispatcherTimer(PreviewReleaseAfter, DispatcherPriority.Background, (_, _) =>
            {
                _releasePreview!.Stop();
                if (!Settings.PreviewVisible) _preview.ReleaseEngine();
            }, Dispatcher);
            _releasePreview.Stop();
            _releasePreview.Start();
        }
        if (visible) _releasePreview?.Stop();
    }

    private DispatcherTimer? _releasePreview;
    /// <summary>How long a hidden preview pane keeps its engine (the benchmark and tests shorten it).</summary>
    internal static TimeSpan PreviewReleaseAfter = TimeSpan.FromSeconds(30);

    private void ToggleQuickView(string? path)
    {
        if (_quickView != null && path == null) { _quickView.Close(); return; }
        if (!CanExecute("quickview")) return;
        if (path != null && !File.Exists(path) && View is not { IsArchive: true } and not { IsWeb: true }) return;
        if (path == null && View?.FocusedItem is { IsVirtual: true, IsDirectory: false } virt)
        {
            OpenQuickView();
            if (virt.IsWeb) PreviewWeb(virt); else PreviewVirtual(virt, quickView: true);
            return;
        }
        path ??= View?.SelectedItems.FirstOrDefault(i => !i.IsDirectory)?.FullPath ?? View?.FocusedItem?.FullPath;
        if (path == null) return;
        OpenQuickView().ShowPath(path);
    }

    private QuickViewWindow OpenQuickView()
    {
        if (_quickView != null) return _quickView;
        _quickView = new QuickViewWindow(this);
        _quickView.Closed += (_, _) => { _quickView = null; Activate(); View?.FocusList(); };
        _quickView.StepRequested += (_, d) => StepSelection(d);
        _quickView.ImageToolsRequested += (_, p) => OpenImageTools(p);
        _quickView.DownloadRequested += (_, address) => DownloadShown(address);
        _quickView.Show();
        return _quickView;
    }

    private void StepSelection(int delta)
    {
        if (View == null) return;
        var list = View.List;
        int count = list.Items.Count;
        if (count == 0) return;
        int i = Math.Clamp(list.SelectedIndex + delta, 0, count - 1);
        list.SelectedIndex = i;
        list.ScrollIntoView(list.SelectedItem);
    }

    private void CompareSelection()
    {
        if (View == null || !CanExecute("compare")) return;
        if (View.IsWeb) { SetStatus("Download the files first to compare them."); return; }
        if (View.IsArchive) { SetStatus("Extract the files first to compare them."); return; }
        var files = View.SelectedItems.Where(i => !i.IsDirectory).Select(i => i.FullPath).ToList();
        string left = files[0], right = files[1];

        var w = new CompareWindow(this, left, right, Settings);
        _compareWindows.Add(w);
        w.Closed += (_, _) => _compareWindows.Remove(w);
        w.Show();
    }

    // =====================================================================================
    // Address bar & search
    // =====================================================================================

    private void OnAddressKey(object sender, KeyEventArgs e)
    {
        if (View == null) return;
        if (Bar.AddressEditView != null && !ReferenceEquals(Bar.AddressEditView, View)) { e.Handled = true; EndAddressEdit(); return; }
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            var text = _address.Text.Trim().Trim('"');
            var path = FolderView.NormalizePath(text);
            if (Core.Web.WebFolder.Is(path)) OpenAddress(View, path);
            else if (Uri.TryCreate(text, UriKind.Absolute, out var server) && server.Scheme is "ftp" or "ftps" or "sftp")
            {
                SetStatus("FTP and SFTP servers aren't supported yet.");
                return;
            }
            else if (path != FolderView.ThisPC && File.Exists(path))
            {
                View.Navigate(Path.GetDirectoryName(path)!, select: path);
            }
            else if (FolderView.Exists(path))
            {
                View.Navigate(path);
            }
            else
            {
                SetStatus($"Can't find '{text}'.");
                return;
            }
            View.FocusList();
            EndAddressEdit();
            UpdateAddress();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            View.FocusList();
            EndAddressEdit(); // the typed text is dropped; the breadcrumbs show where the tab is
            UpdateAddress();
        }
    }

    private void OnSearchTextChanged(FolderBar bar)
    {
        UpdateSearchHint();
        if (_suppressSearchEvents || View == null || bar != Bar) return;
        if (View.IsSearchResults) return; // results stay until Enter / Esc
        _filterTimer.Stop();
        if (!Settings.FilterWhileTyping) { if (_search.Text.Length == 0) View.SetFilter(""); return; } // Enter filters / searches
        _filterTimer.Start();
        if (_search.Text.Length > 0 && SearchesSubfolders && !View.IsThisPC && !View.IsArchive && !View.IsWeb)
            SetStatus("Filtering this folder. Press Enter to search all subfolders too.");
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (View == null) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            RunSearch(newTab: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            ClearSearch();
        }
        else if (e.Key == Key.Down)
        {
            e.Handled = true;
            View.FocusList();
        }
    }

    // =====================================================================================
    // Keyboard
    // =====================================================================================

    private static bool InPreview(object source) => source is PreviewPane || source is DependencyObject d && VisualTree.FindAncestor<PreviewPane>(d) != null;

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = KeyModifiersForTest ?? Keyboard.Modifiers;
        bool ctrl = (mods & ModifierKeys.Control) != 0, shift = (mods & ModifierKeys.Shift) != 0, alt = (mods & ModifierKeys.Alt) != 0;
        // typing in a text box, or working inside a preview (copying text from a PDF etc.)
        bool inText = Keyboard.FocusedElement is TextBox ||
                      (Keyboard.FocusedElement is DependencyObject fd && VisualTree.FindAncestor<PreviewPane>(fd) != null);

        if (SettingsTab is { IsVisible: true, ReadsKeys: true }) return; // a shortcut is being chosen there
        if (key == Key.Escape && _pressedTab is { Moving: true }) { DropTab(keep: false); e.Handled = true; return; }
        if (key == Key.Escape && DropFavourite(keep: false)) { e.Handled = true; return; }
        if (ctrl && !alt && key == Key.Tab) { CycleTab(shift ? -1 : 1); e.Handled = true; return; }
        if (ctrl && !shift && !alt && key >= Key.D1 && key <= Key.D9) { int i = key - Key.D1; if (i < _tabs.Count) ActivateTab(_tabs[i]); e.Handled = true; return; }

        // A web page, PDF or Office preview has the keyboard without WPF knowing: nothing is focused then, and only the key's
        // source tells. What is highlighted there is copied by the preview itself; Delete there must not delete the file.
        bool typing = inText || InPreview(e.OriginalSource);
        var row = RowWithKeyboard;
        if (row != null && RowKey(row, key, mods)) { e.Handled = true; return; }
        if (RunShortcut(key, mods, typing, files: !typing && row == null && View != null)) { e.Handled = true; return; }
        if (SettingsTab is { IsVisible: true }) return; // the rest is for a folder

        // Esc only ends the preview's full screen. The page does that itself, and may be done before the key arrives here.
        if (key == Key.Escape && (_fullScreen != null || Environment.TickCount64 - _fullScreenLeft < 600))
        {
            if (_fullScreen != null && !inText) { SetPreviewFullScreen(false); e.Handled = true; }
            return;
        }

        if (typing || row != null || View == null) return;

        // ---- file list ----
        if (key == Key.Enter && !ctrl && !alt)
        {
            var sel = View.SelectedItems;
            if (sel.Count == 1) OpenItem(View, sel[0]);
            else foreach (var f in sel.Where(s => !s.IsDirectory && !s.IsVirtual).Take(10)) Shell.Open(f.FullPath);
            e.Handled = true;
        }
        else if (key == Key.Escape)
        {
            if (View.MarqueePending) View.CancelMarquee();
            else if (_quickView != null) _quickView.Close();
            else if (View.IsSearchResults) { _search.Text = ""; View.EndSearch(); }
            else if (_search.Text.Length > 0) { _search.Text = ""; View.SetFilter(""); }
            else View.List.SelectedItems.Clear();
            e.Handled = true;
        }
        else if (key == Key.Apps || (shift && key == Key.F10))
        {
            var target = View.FocusedItem != null ? View.List.ItemContainerGenerator.ContainerFromItem(View.FocusedItem) as UIElement : null;
            View.ShowContextMenu(target ?? View.List);
            e.Handled = true;
        }
    }

    // =====================================================================================
    // Settings
    // =====================================================================================

    private void SaveSettings()
    {
        bool update = _installing && _closedForUpdate != null; // after the update one window opens, with every tab
        if (_guest && !update) { Settings.Save(); return; } // tabs, position and size of the next start are the other window's
        if (!_guest)
        {
            Settings.WindowMaximized = WindowState == WindowState.Maximized;
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (!bounds.IsEmpty)
            {
                Settings.WindowLeft = bounds.Left;
                Settings.WindowTop = bounds.Top;
                Settings.WindowWidth = bounds.Width;
                Settings.WindowHeight = bounds.Height;
            }
        }
        RememberSidebarWidth();
        KeepPreviewWidth();
        // folders only, as plain paths: versions without a Settings tab can read them too
        var (tabs, active) = TabsToKeep();
        if (_lastTabClosed) (tabs, active) = ([], 0);
        Settings.OpenTabs = tabs.Select(t => t.Path).ToList();
        Settings.PinnedTabs = tabs.Count(t => t.Pinned);
        Settings.SecondFolders = tabs.Any(t => t.Second != null) ? tabs.Select(t => t.Second).ToList() : new();
        KeepSplit();
        Settings.ActiveTab = active;
        Settings.TabsAfterUpdate = update;
        Settings.Save(closing: true);
    }
}
