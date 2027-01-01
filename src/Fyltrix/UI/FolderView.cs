using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Archives;
using Fyltrix.Core.Web;

namespace Fyltrix.UI;

public interface IFolderHost
{
    AppSettings Settings { get; }
    void OnSelectionChanged(FolderView view);
    void OnNavigated(FolderView view);
    void OpenItem(FolderView view, FileItem item);
    /// <summary>Renames the file. Returns why it wasn't possible, or null.</summary>
    /// <param name="select">Select and show the renamed file after the refresh.</param>
    string? CommitRename(FolderView view, FileItem item, string newName, bool select = true);
    void ShowRenameProblem(string problem);
    void DropFiles(FolderView view, string[] files, string targetDir, DragDropEffects effect);
    /// <summary>Files and folders of a web server were dropped into a folder: they are downloaded.</summary>
    internal void DropWeb(IReadOnlyList<WebEntry> items, string targetDir);
    /// <summary>Asks whether a server without a valid certificate is opened all the same.</summary>
    internal bool AcceptCertificate(FolderView view, BadCertificateException problem);
    ContextMenu BuildContextMenu(FolderView view, IList<FileItem> selection);
    void SetStatus(string message);
    /// <summary>Asks for an archive password (null = cancelled).</summary>
    string? AskArchivePassword(string archiveFile, bool wasWrong);
    /// <summary>Extracts archive entries so they can be dragged out; null when not possible.</summary>
    DataObject? PrepareVirtualDrag(FolderView view, IList<FileItem> items);
}

public enum SortColumn { Name, Modified, Type, Size, Folder }

/// <summary>One tab's folder listing: navigation history, sorting, filtering, search, rename, drag and drop.</summary>
public sealed partial class FolderView : Grid, ILookChanged
{
    public const string ThisPC = "";

    private readonly IFolderHost _host;
    public ListView List => _list;
    private readonly FileList _list = new();
    private readonly GridView _grid = new();
    private readonly GridViewColumn _folderColumn;
    private readonly TextBlock _empty = new();
    private readonly Dictionary<SortColumn, GridViewColumnHeader> _headers = new();

    private readonly Stack<string> _back = new();
    private readonly Stack<string> _forward = new();
    /// <summary>Where Back and Forward lead, oldest first: a closed tab gets it back when it is opened again.</summary>
    internal (string[] Back, string[] Forward) History
    {
        get => (_back.Reverse().ToArray(), _forward.Reverse().ToArray());
        set
        {
            _back.Clear(); _forward.Clear();
            foreach (var p in value.Back) _back.Push(p);
            foreach (var p in value.Forward) _forward.Push(p);
        }
    }
    private int _loadVersion;
    private FileSystemWatcher? _watcher;
    private readonly DispatcherTimer _refreshTimer;
    private bool _changedWhileHidden;
    private CancellationTokenSource? _searchCts;
    private string _filter = "";
    private bool _closed;
    public string Filter => _filter;

    public ObservableCollection<FileItem> Items { get; private set; } = new FileItemList();
    public string CurrentPath { get; private set; } = ThisPC;
    public bool IsSearchResults { get; private set; }
    public string SearchQuery { get; private set; } = "";
    public bool IsSearching { get; private set; }
    public SortColumn Sort { get; private set; } = SortColumn.Name;
    public bool Ascending { get; private set; } = true;
    public string? LoadError { get; private set; }

    public bool CanGoBack => _back.Count > 0;
    public bool CanGoForward => _forward.Count > 0;
    public bool CanGoUp => CurrentPath != ThisPC || IsSearchResults;
    public bool IsThisPC => CurrentPath == ThisPC && !IsSearchResults;

    /// <summary>Set while browsing inside an archive: the archive file, and the folder within it ("" = root).</summary>
    public string? ArchiveFile { get; private set; }
    public string ArchiveInner { get; private set; } = "";
    public bool IsArchive => ArchiveFile != null && !IsSearchResults;
    /// <summary>A folder on a web server; see <see cref="WebFolder"/>.</summary>
    public bool IsWeb => WebFolder.Is(CurrentPath) && !IsSearchResults;
    /// <summary>False for This PC, search results, archives and web folders, where new items, paste, rename and delete make no sense.</summary>
    public bool CanModify => !IsThisPC && !IsSearchResults && !IsArchive && !IsWeb;

    private void UpdateArchiveState()
    {
        if (CurrentPath != ThisPC && !WebFolder.Is(CurrentPath) && !Directory.Exists(CurrentPath) && ArchiveBrowser.TryParse(CurrentPath, out var a, out var inner))
        {
            ArchiveFile = a;
            ArchiveInner = inner;
        }
        else
        {
            ArchiveFile = null;
            ArchiveInner = "";
        }
    }

    /// <summary>Whether it can be opened. A web server isn't asked: it may take long, and says it when the folder is opened.</summary>
    public static bool Exists(string path) => path == ThisPC || WebFolder.Is(path) || Directory.Exists(path) || ArchiveBrowser.TryParse(path, out _, out _);

    public string Title => IsSearchResults ? $"Search: {SearchQuery}"
        : CurrentPath == ThisPC ? "This PC"
        : NameOf(CurrentPath);

    /// <summary>The name shown for a folder: its last part, or the server of a web address.</summary>
    internal static string NameOf(string path) => WebFolder.Is(path) ? WebFolder.Name(path) : Path.GetFileName(path.TrimEnd('\\')) is { Length: > 0 } n ? n : path;

    public IList<FileItem> SelectedItems => List.SelectedItems.Cast<FileItem>().ToList();
    public FileItem? FocusedItem => List.SelectedItem as FileItem;

    public event EventHandler? TitleChanged;

    /// <summary>Called when the view moves to another folder (or to search results), before its items load: the host puts the
    /// folder's own view mode on (see MainWindow.ApplyView), so a folder never shows briefly in the previous folder's view.</summary>
    public Action<FolderView>? LocationChanging { get; set; }
    public event EventHandler? ItemsLoaded;
    /// <summary>The folder's contents changed on disk (raised once per burst of changes, also for a tab in the background).</summary>
    public event EventHandler? ContentChanged;

    public FolderView(IFolderHost host, string path, string? select = null)
    {
        _host = host;
        Background = Theme.Brush("Bg1");
        // Settings → default sorting (a column header click changes it for this tab)
        if (host?.Settings is { } st && Enum.TryParse<SortColumn>(st.DefaultSort, true, out var sortCol) && sortCol != SortColumn.Folder)
        {
            Sort = sortCol;
            Ascending = st.DefaultSortAscending;
        }

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _refreshTimer.Tick += (_, _) =>
        {
            _refreshTimer.Stop();
            if (IsRenaming) { _refreshTimer.Start(); return; } // don't kill an inline rename
            if (IsSearchResults || _closed) return;
            ContentChanged?.Invoke(this, EventArgs.Empty);
            // a tab in the background doesn't re-read its folder on every change (a busy Downloads folder in a hidden tab
            // kept listing it again and again): it notes the change and refreshes once when it is shown
            if (!IsVisible) { _changedWhileHidden = true; return; }
            _ = Refresh();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) CancelMarquee();
            if (!IsVisible || !_changedWhileHidden || _closed) return;
            _changedWhileHidden = false;
            if (!IsSearchResults) _ = Refresh();
        };

        List.SizeChanged += (_, _) => FitNameColumn();
        // ---------- columns ----------
        _grid.AllowsColumnReorder = true;
        _grid.Columns.Add(MakeColumn("Name", SortColumn.Name, Metrics.Now.NameColumnWidth, NameTemplate()));
        _grid.Columns.Add(MakeColumn("Date modified", SortColumn.Modified, Metrics.Now.Scaled(150), TextTemplate(nameof(FileItem.ModifiedText), "FgCell")));
        _typeColumn = MakeColumn("Type", SortColumn.Type, 170, TextTemplate(nameof(FileItem.TypeName), "FgCell"));
        _grid.Columns.Add(_typeColumn);
        _grid.Columns.Add(MakeColumn("Size", SortColumn.Size, Metrics.Now.Scaled(90), TextTemplate(nameof(FileItem.SizeText), "FgCell", right: true)));
        // tags are chips after the name (NameTemplate), not a column of their own
        _folderColumn = MakeColumn("Folder", SortColumn.Folder, 320, TextTemplate(nameof(FileItem.Folder), "FgCell"));

        List.View = _grid;
        List.SelectionMode = SelectionMode.Extended;
        List.AllowDrop = true;
        List.Padding = new Thickness(4, 0, 4, 0);
        VirtualizingPanel.SetIsVirtualizing(List, true);
        VirtualizingPanel.SetVirtualizationMode(List, VirtualizationMode.Recycling);
        ScrollViewer.SetIsDeferredScrollingEnabled(List, false);
        TextSearch.SetTextPath(List, nameof(FileItem.Name));
        List.SelectionChanged += (_, _) => { if (!_marqueeUpdating && !_selectingTogether) _host.OnSelectionChanged(this); };
        List.MouseDoubleClick += OnDoubleClick;
        List.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnHeaderClick));
        List.PreviewMouseLeftButtonDown += OnPreviewMouseDown;
        List.PreviewMouseLeftButtonUp += OnPreviewMouseUp;
        List.PreviewMouseMove += OnPreviewMouseMove;
        List.PreviewMouseRightButtonDown += OnRightDown;
        List.MouseRightButtonUp += OnRightUp;
        List.MouseDown += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1) { GoBack(); e.Handled = true; }
            else if (e.ChangedButton == MouseButton.XButton2) { GoForward(); e.Handled = true; }
        };
        List.DragOver += OnDragOver;
        List.DragEnter += OnDragOver;
        List.Drop += OnDrop;
        List.DragLeave += (_, _) => ShowDropTarget(null, here: false); // left, cancelled, or on the way to the next row, which marks itself at once
        Children.Add(List);
        _dropHere.BorderBrush = Theme.Brush("Accent");
        Children.Add(_dropHere);

        _empty.Foreground = Theme.Brush("Fg3");
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.VerticalAlignment = VerticalAlignment.Top;
        _empty.Margin = new Thickness(0, 70, 0, 0);
        _empty.IsHitTestVisible = false;
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.TextAlignment = TextAlignment.Center;
        Children.Add(_empty);

        InitializeMarquee();

        UpdateHeaders();
        Navigate(path, addHistory: false, select: select);
    }

    // =====================================================================================
    // Columns / templates
    // =====================================================================================

    private GridViewColumn MakeColumn(string title, SortColumn sort, double width, DataTemplate template)
    {
        var header = new GridViewColumnHeader { Content = title, Tag = sort };
        _headers[sort] = header;
        if (sort == SortColumn.Size) header.HorizontalContentAlignment = HorizontalAlignment.Right; // over the figures
        return new GridViewColumn { Header = header, Width = width, CellTemplate = template };
    }

    private static DataTemplate TextTemplate(string property, string brush, bool right = false)
    {
        var tb = new FrameworkElementFactory(typeof(TextBlock));
        tb.SetBinding(TextBlock.TextProperty, new Binding(property));
        tb.SetResourceReference(TextBlock.ForegroundProperty, brush + "Brush");
        tb.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        if (right) tb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        tb.SetBinding(UIElement.OpacityProperty, new Binding(nameof(FileItem.ItemOpacity)));
        return new DataTemplate { VisualTree = tb };
    }

    private DataTemplate NameTemplate()
    {
        var root = new FrameworkElementFactory(typeof(DockPanel));
        root.SetValue(DockPanel.LastChildFillProperty, true);
        root.SetBinding(UIElement.OpacityProperty, new Binding(nameof(FileItem.ItemOpacity)));

        var dot = new FrameworkElementFactory(typeof(System.Windows.Shapes.Ellipse));
        dot.SetValue(FrameworkElement.WidthProperty, 8.0);
        dot.SetValue(FrameworkElement.HeightProperty, 8.0);
        dot.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 4, 0));
        dot.SetValue(DockPanel.DockProperty, Dock.Left);
        dot.SetBinding(System.Windows.Shapes.Shape.FillProperty, new Binding(nameof(FileItem.LabelBrush)));
        dot.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(FileItem.HasLabel)) { Converter = new BoolToVisibility() });
        root.AppendChild(dot);

        var img = new FrameworkElementFactory(typeof(ThumbnailImage));
        img.SetBinding(ThumbnailImage.ItemProperty, new Binding());
        img.SetValue(ThumbnailImage.SizeProperty, 16.0);
        img.SetValue(ThumbnailImage.ImageFilesOnlyProperty, true);
        img.SetValue(FrameworkElement.WidthProperty, 16.0);
        img.SetValue(FrameworkElement.HeightProperty, 16.0);
        img.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 7, 0));
        img.SetValue(DockPanel.DockProperty, Dock.Left);
        img.SetValue(RenderOptions.BitmapScalingModeProperty, BitmapScalingMode.HighQuality);
        root.AppendChild(img);

        var cell = new FrameworkElementFactory(typeof(Grid));
        var line = new FrameworkElementFactory(typeof(DockPanel));
        line.SetValue(DockPanel.LastChildFillProperty, true);
        line.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        line.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(FileItem.IsEditing)) { Converter = new BoolToVisibility { Invert = true } });
        var chips = TagChips();
        chips.SetValue(DockPanel.DockProperty, Dock.Right);
        line.AppendChild(chips);
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding(nameof(FileItem.DisplayName)));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        line.AppendChild(text);
        cell.AppendChild(line);

        var box = new FrameworkElementFactory(typeof(TextBox));
        box.SetValue(FrameworkElement.TagProperty, "rename");
        box.SetValue(FrameworkElement.CursorProperty, Cursors.IBeam);
        box.SetValue(FrameworkElement.ForceCursorProperty, true); // also over the selected part, where WPF shows an arrow
        box.SetValue(Control.PaddingProperty, new Thickness(2, 0, 2, 0));
        box.SetValue(FrameworkElement.MarginProperty, new Thickness(-3, -2, 0, -2));
        box.SetBinding(TextBox.TextProperty, new Binding(nameof(FileItem.EditName)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        box.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(FileItem.IsEditing)) { Converter = new BoolToVisibility() });
        box.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnRenameKey));
        box.AddHandler(UIElement.MouseRightButtonDownEvent, new MouseButtonEventHandler(OnRenameRightDown));
        box.AddHandler(UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnRenameLostFocus));
        cell.AppendChild(box);

        // drives (This PC): a usage bar and "120 GB free of 476 GB" under the name
        var column = new FrameworkElementFactory(typeof(StackPanel));
        column.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        column.AppendChild(cell);
        var usage = new FrameworkElementFactory(typeof(StackPanel));
        usage.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        usage.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 4, 0, 3));
        usage.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(FileItem.HasUsage)) { Converter = new BoolToVisibility() });
        var bar = UsageBar();
        bar.SetValue(FrameworkElement.WidthProperty, 140.0); // bar + "609 GB free of 952 GB" fit the default Name column
        usage.AppendChild(bar);
        var free = new FrameworkElementFactory(typeof(TextBlock));
        free.SetBinding(TextBlock.TextProperty, new Binding(nameof(FileItem.UsageText)));
        free.SetResourceReference(TextBlock.ForegroundProperty, "Fg2Brush");
        free.TextSized(11.5);
        free.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));
        free.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        usage.AppendChild(free);
        column.AppendChild(usage);
        root.AppendChild(column);
        root.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(FileItem.UsageTip)));

        return new DataTemplate { VisualTree = root };
    }

    /// <summary>A drive's used space as a thin bar: filled part used, track free; red when under 10 % is free.</summary>
    internal static FrameworkElementFactory UsageBar()
    {
        var bar = new FrameworkElementFactory(typeof(ProgressBar));
        bar.SetValue(RangeBase.MinimumProperty, 0.0);
        bar.SetValue(RangeBase.MaximumProperty, 1.0);
        bar.SetBinding(RangeBase.ValueProperty, new Binding(nameof(FileItem.UsedFraction)) { Mode = BindingMode.OneWay });
        bar.SetBinding(Control.ForegroundProperty, new Binding(nameof(FileItem.IsLowSpace)) { Converter = new LowSpaceBrush() });
        bar.SetResourceReference(Control.BackgroundProperty, "LineBrush");
        bar.SetValue(FrameworkElement.HeightProperty, 6.0);
        bar.SetValue(UIElement.FocusableProperty, false);
        bar.SetValue(UIElement.IsHitTestVisibleProperty, false); // clicks go to the row
        bar.SetValue(Control.TemplateProperty, UsageBarTemplate ??= MakeUsageBarTemplate());
        return bar;
    }

    private static ControlTemplate? UsageBarTemplate;

    /// <summary>A usage bar for one drive outside the list (the sidebar), the same look as in This PC.</summary>
    internal static ProgressBar NewUsageBar(FileItem drive, double height) => new()
    {
        Minimum = 0, Maximum = 1, Value = drive.UsedFraction, Height = height, Focusable = false, IsHitTestVisible = false,
        Foreground = Theme.Brush(drive.IsLowSpace ? "Danger" : "Accent"), Background = Theme.Brush("Line"),
        Template = UsageBarTemplate ??= MakeUsageBarTemplate(),
    };

    private static ControlTemplate MakeUsageBarTemplate()
    {
        // like the theme's progress bar, but the fill takes the bar's Foreground (blue, or red when space is low)
        var grid = new FrameworkElementFactory(typeof(Grid));
        var track = new FrameworkElementFactory(typeof(Border), "PART_Track");
        track.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        track.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        grid.AppendChild(track);
        var fill = new FrameworkElementFactory(typeof(Border), "PART_Indicator");
        fill.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        fill.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        fill.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.ForegroundProperty));
        grid.AppendChild(fill);
        var t = new ControlTemplate(typeof(ProgressBar)) { VisualTree = grid };
        t.Seal();
        return t;
    }

    /// <summary>The item's tags as small rounded chips (#tag), e.g. after the name in Details view.</summary>
    internal static FrameworkElementFactory TagChips()
    {
        var chips = new FrameworkElementFactory(typeof(ItemsControl));
        chips.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(FileItem.Tags)));
        chips.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(FileItem.HasTags)) { Converter = new BoolToVisibility() });
        chips.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        chips.SetValue(UIElement.FocusableProperty, false);
        chips.SetValue(UIElement.IsHitTestVisibleProperty, false); // clicks go to the row
        var panel = new FrameworkElementFactory(typeof(StackPanel));
        panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        chips.SetValue(ItemsControl.ItemsPanelProperty, new ItemsPanelTemplate(panel));
        var chip = new FrameworkElementFactory(typeof(Border));
        chip.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        chip.SetResourceReference(Border.BackgroundProperty, "Bg3Brush");
        chip.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        chip.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        chip.SetValue(Border.PaddingProperty, new Thickness(6, 0, 6, 1));
        chip.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 0, 0, 0));
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty, new Binding { StringFormat = "#{0}" });
        label.TextSized(11);
        label.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        chip.AppendChild(label);
        chips.SetValue(ItemsControl.ItemTemplateProperty, new DataTemplate { VisualTree = chip });
        return chips;
    }

    private readonly GridViewColumn _typeColumn;
    private double _typeWidth;
    /// <summary>The text size the columns were made for.</summary>
    private double _textSize = Metrics.Now.TextBody;
    private readonly Dictionary<string, double> _typeTextWidths = new();

    /// <summary>The Type column is as wide as its longest value (and its header), not a fixed guess.</summary>
    private void FitTypeColumn(IEnumerable<FileItem> items, bool reset)
    {
        if (reset) _typeWidth = 0;
        var dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face = new Typeface(List.FontFamily, List.FontStyle, List.FontWeight, List.FontStretch);
        double Measure(string s)
        {
            if (_typeTextWidths.TryGetValue(s, out var w)) return w;
            w = new FormattedText(s, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, List.FontSize, Brushes.Black, dip).WidthIncludingTrailingWhitespace;
            return _typeTextWidths[s] = w;
        }
        double widest = _typeWidth;
        foreach (var name in items.Select(i => i.TypeName).Distinct()) if (!string.IsNullOrEmpty(name)) widest = Math.Max(widest, Measure(name));
        widest = Math.Max(widest, Measure("Type  \u2191") + 10); // the header with its sort arrow
        _typeWidth = widest;
        double width = Math.Ceiling(widest + 22); // cell margins + a little air
        if (Math.Abs(_typeColumn.Width - width) > 0.5) { _typeColumn.Width = width; FitNameColumn(); }
    }

    void ILookChanged.LookChanged()
    {
        Theme.Repaint(_grid); // not in the window while thumbnails are shown
        PaintMarquee();
        if (_textSize != Metrics.Now.TextBody)
        {
            // dates and sizes stay readable: their columns, also ones the user has dragged, grow and shrink with the text
            foreach (var column in _grid.Columns)
                if (((column.Header as GridViewColumnHeader)?.Tag as SortColumn?) is SortColumn.Modified or SortColumn.Size) column.Width = Math.Round(column.ActualWidth > 0 ? column.ActualWidth * Metrics.Now.TextBody / _textSize : column.Width);
            _textSize = Metrics.Now.TextBody;
            _typeTextWidths.Clear();
            FitTypeColumn(Items, reset: true);
            if (Mode == ViewMode.Tiles) SetViewMode(Mode, TileSize, again: true);
        }
        if (IsThisPC) List.Items.Refresh(); // the drives' usage bars
    }

    private void UpdateHeaders()
    {
        var names = new Dictionary<SortColumn, string>
        {
            [SortColumn.Name] = "Name", [SortColumn.Modified] = "Date modified", [SortColumn.Type] = "Type",
            [SortColumn.Size] = "Size", [SortColumn.Folder] = "Folder",
        };
        foreach (var (col, header) in _headers)
        {
            header.Content = names[col] + (col == Sort ? (Ascending ? "  \u2191" : "  \u2193") : "");
            header.Foreground = Theme.Brush(col == Sort ? "Fg1" : "Fg2");
            header.FontWeight = col == Sort ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private void OnHeaderClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not GridViewColumnHeader h || h.Tag is not SortColumn col) return;
        CancelMarquee();
        if (Sort == col) Ascending = !Ascending;
        else { Sort = col; Ascending = col != SortColumn.Modified; }
        UpdateHeaders();
        SortAgain(_ => true);
    }

    /// <summary>Goes on as the tab this folder was moved from.</summary>
    internal void TakeOver(MovedFolder from)
    {
        History = (from.Back, from.Forward);
        if (from.Sort != SortColumn.Folder) (Sort, Ascending) = (from.Sort, from.Ascending);
        UpdateHeaders();
        if (from.Selected.Length == 0) return;
        void Listed(object? sender, EventArgs e) { ItemsLoaded -= Listed; SelectPaths(from.Selected); }
        ItemsLoaded += Listed;
    }

    /// <summary>Sorts as a click on the column header would (tests).</summary>
    internal void SortBy(SortColumn col, bool ascending)
    {
        CancelMarquee();
        Sort = col;
        Ascending = ascending;
        UpdateHeaders();
        SortAgain(_ => true);
    }

    private static bool _logicalAvailable = true;
    private static int NameCompare(string a, string b)
    {
        if (_logicalAvailable)
        {
            try { return Native.StrCmpLogicalW(a, b); }
            catch { _logicalAvailable = false; }
        }
        return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
    }

    // =====================================================================================
    // Navigation & loading
    // =====================================================================================

    public void Navigate(string path, bool addHistory = true, string? select = null)
    {
        if (!EndRename(RenameEnd.Finish)) return;
        CancelMarquee();
        path = NormalizePath(path);
        if (!Exists(path))
        {
            _host.SetStatus($"Can't find '{path}'.");
            return;
        }
        CancelSearch();
        if (addHistory && !IsSearchResults && !string.Equals(path, CurrentPath, StringComparison.OrdinalIgnoreCase))
        {
            _back.Push(CurrentPath);
            _forward.Clear();
        }
        else if (addHistory && IsSearchResults) _forward.Clear();
        bool sameFolder = string.Equals(path, CurrentPath, StringComparison.OrdinalIgnoreCase) && !IsSearchResults;
        IsSearchResults = false;
        SearchQuery = "";
        ShowFolderColumn(false);
        CurrentPath = path;
        UpdateArchiveState();
        if (!sameFolder) _filter = "";
        LocationChanging?.Invoke(this);
        _ = LoadAsync(select != null ? new[] { select } : null, resetScroll: !sameFolder);
        TitleChanged?.Invoke(this, EventArgs.Empty);
        _host.OnNavigated(this);
    }

    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Equals("This PC", StringComparison.OrdinalIgnoreCase)) return ThisPC;
        if (WebFolder.TryParse(path, out var web)) return web;
        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if (path.Length == 2 && path[1] == ':') path += "\\";
        try { path = Path.GetFullPath(path); } catch { }
        if (path.Length > 3 && path.EndsWith('\\')) path = path.TrimEnd('\\');
        return path;
    }

    public void GoBack()
    {
        if (_back.Count == 0 || !EndRename(RenameEnd.Finish)) return;
        _forward.Push(CurrentPath);
        var target = _back.Pop();
        NavigateNoHistory(target, select: null);
    }

    public void GoForward()
    {
        if (_forward.Count == 0 || !EndRename(RenameEnd.Finish)) return;
        _back.Push(CurrentPath);
        NavigateNoHistory(_forward.Pop(), select: null);
    }

    public void GoUp()
    {
        if (IsSearchResults) { EndSearch(); return; }
        if (CurrentPath == ThisPC) return;
        var parent = IsWeb ? WebFolder.Parent(CurrentPath) : Path.GetDirectoryName(CurrentPath.TrimEnd('\\'));
        var child = CurrentPath;
        Navigate(string.IsNullOrEmpty(parent) ? ThisPC : parent, select: child);
    }

    private void NavigateNoHistory(string path, string? select)
    {
        CancelMarquee();
        if (!Exists(path)) { _host.SetStatus($"'{path}' no longer exists."); return; }
        CancelSearch();
        IsSearchResults = false;
        ShowFolderColumn(false);
        CurrentPath = path;
        UpdateArchiveState();
        _filter = "";
        LocationChanging?.Invoke(this);
        _ = LoadAsync(select != null ? new[] { select } : null, resetScroll: true);
        TitleChanged?.Invoke(this, EventArgs.Empty);
        _host.OnNavigated(this);
    }

    public Task Refresh(IEnumerable<string>? select = null)
    {
        CancelMarquee();
        if (IsSearchResults) return Task.CompletedTask;
        bool explicitSelect = select != null;
        return LoadAsync(select?.ToList(), resetScroll: false, keepScroll: !explicitSelect);
    }

    /// <summary>What a listing still under way was asked to select. A refresh that overtakes it (the folder's own change notice, just
    /// after a paste or a drop) does it instead.</summary>
    private (string Path, IList<string> Select)? _askedToSelect;
    private int _publishedLoadVersion = -1;
    internal bool StartupListingReady => _loadVersion > 0 && _publishedLoadVersion == _loadVersion;
    private async Task LoadAsync(IList<string>? select, bool resetScroll, bool keepScroll = false)
    {
        int v = ++_loadVersion;
        var path = CurrentPath;
        if (!keepScroll) _askedToSelect = select == null ? null : (path, select);
        bool showHidden = _host.Settings.ShowHidden;
        var archive = ArchiveFile;
        var inner = ArchiveInner;
        LoadError = null;
        var order = OrderNow();
        bool web = WebFolder.Is(path);
        _webLoad?.Cancel();
        var cancelWeb = _webLoad = web ? new CancellationTokenSource() : null;
        if (web && !keepScroll) _ = SayLoading(v);
        List<FileItem> items;
        while (true)
        {
            try
            {
                items = await Task.Run(() =>
                {
                    var list = path == ThisPC ? Drives() : web ? WebFolder.List(path, cancelWeb!.Token).ConvertAll(FileItem.FromWeb)
                        : archive != null ? ArchiveItems(archive, inner) : Enumerate(path, showHidden);
                    // icons, type names and tags here too, not on the UI thread (per-file icons of .exe/.lnk read the file)
                    var tags = Core.Tools.TagStore.Shared;
                    foreach (var it in list) { it.LoadShellInfo(); it.ApplyTags(tags.Get(it.FullPath)); }
                    return Sorted(list, order);
                });
            }
            catch (ArchivePasswordException ex)
            {
                if (v != _loadVersion || _closed) return;
                var pw = _host.AskArchivePassword(archive!, ex.WasWrong);
                if (pw != null) { ArchiveBrowser.RememberPassword(archive!, pw); continue; }
                items = new();
                LoadError = "This archive is password protected.";
            }
            catch (UnauthorizedAccessException) { items = new(); LoadError = "Access denied."; }
            catch (OperationCanceledException) when (web) { return; } // went somewhere else meanwhile
            catch (BadCertificateException ex)
            {
                if (v != _loadVersion || _closed) return;
                bool accepted = _host.AcceptCertificate(this, ex);
                if (v != _loadVersion || _closed) return; // while the question was open
                if (accepted) continue;
                items = new();
                LoadError = ex.Message + " Press F5 to be asked again.";
            }
            catch (Exception ex) { items = new(); LoadError = archive != null ? "This archive can't be opened: " + ex.Message : ex.Message; }
            break;
        }
        while (true)
        {
            if (v != _loadVersion || _closed || IsSearchResults) return;
            if (OrderNow() is var now && now.SameAs(order)) break;
            order = now; // sorted or grouped differently meanwhile
            items = await Task.Run(() => Sorted(items, order));
        }
        _groupNow = order.Now;

        if (keepScroll && _askedToSelect is { } asked && asked.Path == path) (select, keepScroll) = (asked.Select, false);
        _askedToSelect = null;
        var scroller = keepScroll ? VisualTree.FindDescendant<ScrollViewer>(List) : null;
        double offset = scroller?.VerticalOffset ?? 0;
        // a refresh keeps what is selected now, not what was when it began: the user goes on meanwhile
        if (keepScroll) select = SelectedItems.Select(i => i.FullPath).ToList();
        SetItems(items, select, scrollToSelection: !keepScroll);
        _publishedLoadVersion = v;
        if (scroller != null && offset > 0)
            _ = Dispatcher.BeginInvoke(new Action(() => scroller.ScrollToVerticalOffset(offset)), DispatcherPriority.Loaded);
        if (resetScroll && Items.Count > 0 && (select == null || select.Count == 0))
            List.ScrollIntoView(Items[0]);
        StartWatcher(path);
        _host.OnSelectionChanged(this);
    }

    internal string EmptyTextForTest => _empty.Text;
    private CancellationTokenSource? _webLoad;
    private bool _loadingWeb;

    /// <summary>A server that takes its time: the files of the folder before must not look like the ones of this.</summary>
    private async Task SayLoading(int version)
    {
        await Task.Delay(250);
        if (version != _loadVersion || version == _publishedLoadVersion || _closed) return;
        _loadingWeb = true;
        SetItems(new(), null);
        _loadingWeb = false;
        _host.OnSelectionChanged(this);
    }

    private static List<FileItem> Enumerate(string path, bool showHidden)
    {
        var opts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            AttributesToSkip = showHidden ? 0 : (FileAttributes.Hidden | FileAttributes.System),
            RecurseSubdirectories = false,
        };
        var dir = new DirectoryInfo(path);
        // Force an access check so "Access denied" surfaces instead of an empty list
        using (var e = Directory.EnumerateFileSystemEntries(path).GetEnumerator()) { e.MoveNext(); }
        var list = new List<FileItem>();
        foreach (var info in dir.EnumerateFileSystemInfos("*", opts))
        {
            try { list.Add(FileItem.FromInfo(info)); } catch { }
        }
        return list;
    }

    private static List<FileItem> ArchiveItems(string archive, string inner)
    {
        var entries = ArchiveBrowser.GetEntries(archive);
        return ArchiveBrowser.Children(entries, inner).Select(e => FileItem.FromArchiveEntry(archive, e)).ToList();
    }

    /// <summary>How long This PC waits for a drive's size before showing it without one (a disconnected network drive or a
    /// sleeping USB disk can take many seconds to answer).</summary>
    internal static int DriveTimeoutMs = 3000;

    /// <summary>The drives for This PC, each with its capacity and free space when it answers in time. Every drive is asked
    /// on its own task, so one slow drive delays the page by at most <see cref="DriveTimeoutMs"/> and never hides the others.</summary>
    private static readonly Dictionary<string, Task<(bool Ready, string Label, long Total, long Free)>> _volumeQueries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>One drive's volume figures (Windows' volume API, no scan). A drive that is still answering an earlier query
    /// shares it, so a hung network share or sleeping disk holds at most one thread however often the drives are asked.</summary>
    private static Task<(bool Ready, string Label, long Total, long Free)> VolumeQuery(DriveInfo d)
    {
        lock (_volumeQueries)
        {
            if (_volumeQueries.TryGetValue(d.Name, out var running) && !running.IsCompleted) return running;
            var query = Task.Run(() =>
            {
                try
                {
                    if (!d.IsReady) return (Ready: false, Label: "", Total: -1L, Free: -1L);
                    return (Ready: true, Label: d.VolumeLabel, Total: d.TotalSize, Free: d.AvailableFreeSpace);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return (Ready: false, Label: "", Total: -1L, Free: -1L); }
            });
            _volumeQueries[d.Name] = query;
            return query;
        }
    }

    internal static List<FileItem> Drives()
    {
        var drives = DriveInfo.GetDrives();
        var queries = drives.Select(d => VolumeQuery(d)).ToArray();
        try { Task.WaitAll(queries, DriveTimeoutMs); } catch (AggregateException) { }

        var list = new List<FileItem>();
        for (int i = 0; i < drives.Length; i++)
        {
            var d = drives[i];
            string type = d.DriveType switch
            {
                DriveType.Fixed => "Local Disk", DriveType.Removable => "Removable Disk", DriveType.Network => "Network Drive",
                DriveType.CDRom => "CD Drive", _ => "Drive",
            };
            var q = queries[i].IsCompletedSuccessfully ? queries[i].Result : (Ready: false, Label: "", Total: -1L, Free: -1L);
            var letter = d.Name.TrimEnd(Path.DirectorySeparatorChar);
            var item = new FileItem(d.Name, true, -1, DateTime.MinValue, false,
                $"{(string.IsNullOrWhiteSpace(q.Label) ? type : q.Label)} ({letter})")
            {
                IsDrive = true, DriveTotal = q.Ready ? q.Total : -1, DriveFree = q.Ready ? q.Free : -1, DriveAnswered = queries[i].IsCompleted,
            };
            item.TypeName = !queries[i].IsCompleted ? type + " · not responding" : q.Ready ? type : type + " · not available";
            list.Add(item);
        }
        return list;
    }

    private void SetItems(List<FileItem> items, IEnumerable<string>? select, bool scrollToSelection = true)
    {
        CancelMarquee();
        var renaming = Renaming;
        if (renaming != null) renaming.Moving = true;
        var typed = renaming?.Box is { } box ? (box.SelectionStart, box.SelectionLength) : ((int, int)?)null;
        Items = new FileItemList(items);
        PrepareView(Items);
        _list.Forget(ref _selectingTogether);
        List.ItemsSource = Items;
        ApplyGrouping();
        FitTypeColumn(items, reset: true);
        if (select != null && select.Any())
        {
            var set = new HashSet<string>(select, StringComparer.OrdinalIgnoreCase);
            var toSelect = Items.Where(i => set.Contains(i.FullPath)).ToList();
            SelectTogether(toSelect);
            if (toSelect.Count > 0)
            {
                if (scrollToSelection) List.ScrollIntoView(toSelect[0]);
                if (List.IsKeyboardFocusWithin || scrollToSelection) FocusItem(toSelect[0]);
            }
        }
        if (renaming != null) MoveRename(renaming, typed);
        UpdateEmpty();
        ItemsLoaded?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateEmpty()
    {
        var view = CollectionViewSource.GetDefaultView(Items);
        bool any = view != null && !view.IsEmpty;
        if (LoadError != null) _empty.Text = LoadError;
        else if (IsSearchResults) _empty.Text = any ? "" : IsSearching ? "Searching…" : "No matches.";
        else if (!any && _loadingWeb) _empty.Text = "Loading…";
        else if (!any) _empty.Text = _filter.Length > 0 ? "No items match your filter." : "This folder is empty.";
        else _empty.Text = "";
        _empty.Visibility = string.IsNullOrEmpty(_empty.Text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private double _fittedName = double.NaN;
    private bool _besideAnother;
    /// <summary>Two folders share the width: the Name column gives way so that date, type and size stay in view, unless the user
    /// chose its width.</summary>
    internal bool BesideAnother { get => _besideAnother; set { if (_besideAnother == value) return; _besideAnother = value; FitNameColumn(); } }

    private void FitNameColumn()
    {
        var name = _grid.Columns.FirstOrDefault(c => (c.Header as GridViewColumnHeader)?.Tag is SortColumn.Name);
        if (name == null || List.ActualWidth <= 0) return;
        double usual = Metrics.Now.NameColumnWidth;
        if (name.Width != usual && name.Width != _fittedName) return; // the user's own
        double others = _grid.Columns.Where(c => c != name).Sum(c => double.IsNaN(c.Width) ? c.ActualWidth : c.Width);
        double width = _besideAnother ? Math.Clamp(Math.Floor(List.ActualWidth - others - 32), 150, usual) : usual;
        if (name.Width != width) name.Width = width;
        _fittedName = width;
    }

    /// <summary>False while another folder beside this one has the focus.</summary>
    internal Func<bool> MayTakeKeyboard { get; set; } = () => true;

    public void FocusItem(FileItem item)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (IsRenaming || !MayTakeKeyboard()) return; // started meanwhile: the name box has the keyboard
            if (List.ItemContainerGenerator.ContainerFromItem(item) is ListViewItem c) FocusRow(c);
        }), DispatcherPriority.Loaded);
    }

    /// <summary>The keyboard goes to this row, and what is selected stays. When the keyboard was used last, WPF's list otherwise selects the row
    /// alone: many selected files became one after sorting, refreshing or renaming.</summary>
    private void FocusRow(ListViewItem row)
    {
        // the only one selected: nothing to lose, and WPF notes it as the start for Shift with the arrow keys
        _list.KeepSelection = !(List.SelectedItems.Count == 1 && ReferenceEquals(List.SelectedItem, row.DataContext));
        try { row.Focus(); }
        finally { _list.KeepSelection = false; }
    }

    public void FocusList()
    {
        if (ResumeRename()) return;
        if (List.SelectedItem is FileItem f) FocusItem(f);
        else if (Items.Count > 0) Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!MayTakeKeyboard()) return;
            if (List.ItemContainerGenerator.ContainerFromIndex(0) is ListViewItem c) FocusRow(c); else List.Focus();
        }), DispatcherPriority.Loaded);
        else if (MayTakeKeyboard()) List.Focus();
    }

    public void SelectPaths(IEnumerable<string> paths)
    {
        var set = new HashSet<string>(paths, StringComparer.OrdinalIgnoreCase);
        var toSelect = Items.Where(i => set.Contains(i.FullPath)).ToList();
        SelectTogether(toSelect);
        if (toSelect.Count > 0) { List.ScrollIntoView(toSelect[0]); FocusItem(toSelect[0]); }
    }

    /// <summary>Selects these files now, or as soon as the folder has been read. One that isn't listed yet, such as a download that has just
    /// been finished, makes it read the folder again, once.</summary>
    internal void SelectWhenListed(IReadOnlyList<string> files)
    {
        bool Here() => files.All(f => Items.Any(i => string.Equals(i.FullPath, f, StringComparison.OrdinalIgnoreCase)));
        if (StartupListingReady && Here()) { SelectPaths(files); return; }
        string folder = CurrentPath; bool again = StartupListingReady;
        void Listed(object? sender, EventArgs e)
        {
            ItemsLoaded -= Listed;
            if (!string.Equals(folder, CurrentPath, StringComparison.OrdinalIgnoreCase)) return; // the user went on
            if (again || Here()) SelectPaths(files);
            else SelectWhenListed(files);
        }
        ItemsLoaded += Listed;
        if (again) _ = Refresh();
    }

    /// <summary>A ListView that can select many items at once. Adding them one by one to SelectedItems takes WPF longer for
    /// every item already selected: 12 s for 10,000.</summary>
    private sealed class FileList : ListView
    {
        /// <summary>While Fyltrix itself moves the keyboard to a row (<see cref="FocusRow"/>).</summary>
        internal bool KeepSelection;

        // WPF's list lets the selection follow in a class handler. One for this type runs before it, and what is handled it leaves alone;
        // for everyone above the list the event goes on as usual.
        static FileList() => EventManager.RegisterClassHandler(typeof(FileList), Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((sender, e) => { if (((FileList)sender).KeepSelection) e.Handled = true; }));

        public FileList()
        {
            SetResourceReference(StyleProperty, typeof(ListView)); // the theme's style is found by exact type
            AddHandler(Keyboard.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) => { if (KeepSelection) e.Handled = false; }), handledEventsToo: true);
        }
        internal void Select(List<FileItem> items)
        {
            if (Items.Filter is { } shown) items = items.Where(i => shown(i)).ToList(); // one hidden item would make WPF refuse them all
            if (items.Count > 1 && SelectedItems.Count > 1 && items.Count != Items.Count) UnselectAll(); // or WPF compares the old selection with the new one, item by item
            if (items.Count == 0) UnselectAll();
            else if (items.Count > 1 && items.Count == Items.Count) SelectAll();
            else SetSelectedItems(items);
        }

        /// <summary>The list is about to be replaced. WPF would look for each selected item in the new one: seconds for thousands. What
        /// stays selected is selected again afterwards, so nobody is told about this.</summary>
        internal void Forget(ref bool quietly)
        {
            if (SelectedItems.Count <= 1) return;
            bool outer = quietly;
            quietly = true;
            try { UnselectAll(); }
            finally { quietly = outer; }
        }
    }

    private bool _selectingTogether;

    /// <summary>Replaces the selection as one change. Items added one by one are otherwise each reported to the host, which
    /// looks at the whole selection every time.</summary>
    private void SelectTogether(List<FileItem> items)
    {
        bool outer = _selectingTogether;
        _selectingTogether = true;
        try
        {
            _list.Select(items);
        }
        finally { _selectingTogether = outer; }
        if (!outer) _host.OnSelectionChanged(this);
    }

    private void StartWatcher(string path)
    {
        _watcher?.Dispose();
        _watcher = null;
        if (path == ThisPC || IsSearchResults || IsWeb) return;
        try
        {
            // inside an archive: watch the archive file itself so the listing follows changes to it
            var watchDir = IsArchive ? Path.GetDirectoryName(ArchiveFile!)! : path;
            _watcher = new FileSystemWatcher(watchDir)
            {
                Filter = IsArchive ? Path.GetFileName(ArchiveFile!) : "*",
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                InternalBufferSize = 64 * 1024,
            };
            FileSystemEventHandler h = (_, _) => Dispatcher.BeginInvoke(new Action(() => { _refreshTimer.Stop(); _refreshTimer.Start(); }));
            _watcher.Created += h;
            _watcher.Deleted += h;
            _watcher.Changed += h;
            _watcher.Renamed += (s, e) => h(s, e);
            _watcher.Error += (_, _) => Dispatcher.BeginInvoke(new Action(() => { _refreshTimer.Stop(); _refreshTimer.Start(); }));
            _watcher.EnableRaisingEvents = true;
        }
        catch { _watcher = null; }
    }

    public void Close()
    {
        EndRename(RenameEnd.Leave);
        CancelMarquee();
        _closed = true;
        _loadVersion++;
        _webLoad?.Cancel();
        CancelSearch();
        _watcher?.Dispose();
        _watcher = null;
        _refreshTimer.Stop();
    }

    // =====================================================================================
    // Filter & search
    // =====================================================================================

    public void SetFilter(string text)
    {
        _filter = text ?? "";
        ApplyFilter();
        UpdateEmpty();
    }

    private void ApplyFilter()
    {
        CancelMarquee();
        var view = CollectionViewSource.GetDefaultView(Items);
        if (view == null) return;
        var filter = FilterNow();
        if (filter != null || view.Filter != null) view.Filter = filter;
    }

    private Predicate<object>? FilterNow()
    {
        if (string.IsNullOrEmpty(_filter) || IsSearchResults) return null;
        var f = _filter;
        var finds = _host.Settings.SearchFinds; // the filter respects "Search finds: files / folders / both" too
        return o => o is FileItem i && i.Name.Contains(f, StringComparison.OrdinalIgnoreCase)
                    && (finds == Core.Tools.ItemTypeFilter.All || (finds == Core.Tools.ItemTypeFilter.FoldersOnly) == i.IsDirectory);
    }

    private void ShowFolderColumn(bool show)
    {
        bool has = _grid.Columns.Contains(_folderColumn);
        if (show && !has) _grid.Columns.Insert(1, _folderColumn);
        if (!show && has) _grid.Columns.Remove(_folderColumn);
    }

    /// <summary>Recursive search under the current folder. Supports * and ? wildcards.</summary>
    public void StartSearch(string query)
    {
        query = query.Trim();
        if (query.Length == 0) return;
        StartSearch(new Core.Tools.SearchCriteria { Name = query, NameMode = Core.Tools.NameMatch.Wildcard, IncludeHidden = _host.Settings.ShowHidden, Type = _host.Settings.SearchFinds }, query);
    }

    /// <summary>Advanced recursive search (name, size, dates, content, tags…) with results shown like a folder.</summary>
    public void StartSearch(Core.Tools.SearchCriteria criteria, string label)
    {
        if (CurrentPath == ThisPC) { _host.SetStatus("Open a folder or drive first, then search inside it."); return; }
        if (IsWeb) { _host.SetStatus("Searching subfolders on a web server isn't supported. Type to filter this folder instead."); return; }
        if (IsArchive) { _host.SetStatus("Searching subfolders inside an archive isn't supported. Type to filter this folder instead."); return; }
        var error = criteria.Compile(out var matcher);
        if (error != null) { _host.SetStatus(error); return; }
        BeginResults(label);
        IsSearching = true;
        UpdateEmpty();

        var cts = new CancellationTokenSource();
        _searchCts = cts;
        var root = CurrentPath;
        // plain name searches let the file system do the matching (much faster); everything else is checked per item
        bool simple = criteria.NameMode == Core.Tools.NameMatch.Wildcard && criteria.Name.Length > 0;
        var pattern = !simple ? "*" : criteria.Name.IndexOfAny(new[] { '*', '?' }) >= 0 ? criteria.Name : "*" + criteria.Name + "*";
        const int Max = 100_000; // only a guard against runaway searches (a whole drive); lists of this size stay fast

        Task.Run(() =>
        {
            var opts = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                MatchCasing = criteria.MatchCase ? MatchCasing.CaseSensitive : MatchCasing.CaseInsensitive,
                MatchType = MatchType.Win32,
                AttributesToSkip = criteria.IncludeHidden ? FileAttributes.ReparsePoint : (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint),
            };
            var batch = new List<FileItem>();
            int total = 0, checkedCount = 0;
            var last = DateTime.UtcNow;
            try
            {
                foreach (var info in simple ? Core.Search.NameSearch.Find(root, pattern, opts, criteria.IncludeHidden, Core.Search.NameIndex.Current, cts.Token) : new DirectoryInfo(root).EnumerateFileSystemInfos(pattern, opts))
                {
                    if (cts.IsCancellationRequested) return;
                    checkedCount++;
                    if (!matcher!.MatchesMetadata(info)) continue;
                    if (matcher.NeedsContent && !matcher.MatchesContent(info.FullName, cts.Token)) continue;
                    try { batch.Add(FileItem.FromInfo(info)); } catch { continue; }
                    total++;
                    if (batch.Count >= 200 || (DateTime.UtcNow - last).TotalMilliseconds > 250)
                    {
                        Flush(batch, total, false);
                        batch = new List<FileItem>();
                        last = DateTime.UtcNow;
                    }
                    if (total >= Max) break;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { Dispatcher.BeginInvoke(new Action(() => _host.SetStatus("Search stopped: " + ex.Message))); }
            Flush(batch, total, true);
        }, cts.Token);

        void Flush(List<FileItem> items, int total, bool done)
        {
            // called on the search thread: icons, types and tags are filled in here, the UI thread only adds the rows
            foreach (var it in items) { it.LoadShellInfo(); it.ApplyTags(Core.Tools.TagStore.Shared.Get(it.FullPath)); }
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (cts.IsCancellationRequested) return; // sorting meanwhile puts another list in place; results go on into that one
                CancelMarquee();
                foreach (var it in items) Items.Add(it);
                FitTypeColumn(items, reset: false);
                ItemsLoaded?.Invoke(this, EventArgs.Empty);
                if (done)
                {
                    IsSearching = false;
                    if (_sortWhenFound) { _sortWhenFound = false; SortAgain(count => count > 0); }
                    _host.SetStatus(total >= Max ? $"Showing the first {Max:N0} matches." : $"Search finished: {total:N0} match{(total == 1 ? "" : "es")}.");
                }
                UpdateEmpty();
                _host.OnSelectionChanged(this);
            }));
        }
    }

    /// <summary>Shows a fixed list of items (e.g. everything with a tag) as results.</summary>
    public void ShowResults(string label, IEnumerable<string> paths)
    {
        if (IsArchive || IsWeb || CurrentPath == ThisPC) NavigateNoHistory(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), null);
        BeginResults(label);
        foreach (var p in paths)
        {
            try
            {
                FileSystemInfo info = Directory.Exists(p) ? new DirectoryInfo(p) : new FileInfo(p);
                if (!info.Exists) continue;
                var it = FileItem.FromInfo(info);
                it.LoadShellInfo();
                it.ApplyTags(Core.Tools.TagStore.Shared.Get(p));
                Items.Add(it);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        FitTypeColumn(Items, reset: true);
        ItemsLoaded?.Invoke(this, EventArgs.Empty);
        UpdateEmpty();
        _host.OnSelectionChanged(this);
    }

    private void BeginResults(string label)
    {
        EndRename(RenameEnd.Leave);
        CancelRename(); // the list it was in goes away
        CancelMarquee();
        CancelSearch();
        _loadVersion++;
        if (!IsSearchResults) { _back.Push(CurrentPath); _forward.Clear(); }
        IsSearchResults = true;
        SearchQuery = label;
        _sortWhenFound = false;
        _filter = "";
        LocationChanging?.Invoke(this);
        _watcher?.Dispose();
        _watcher = null;
        ShowFolderColumn(true);
        FitTypeColumn(Array.Empty<FileItem>(), reset: true); // grows as results arrive
        LoadError = null;
        Items = new FileItemList();
        List.ItemsSource = Items;
        ApplyFilter();
        ApplyGrouping();
        UpdateEmpty();
        TitleChanged?.Invoke(this, EventArgs.Empty);
        _host.OnNavigated(this);
    }
    public void CancelSearch()
    {
        _searchCts?.Cancel();
        _searchCts = null;
        IsSearching = false;
    }

    public void EndSearch()
    {
        if (!IsSearchResults) return;
        CancelMarquee();
        CancelSearch();
        IsSearchResults = false;
        SearchQuery = "";
        ShowFolderColumn(false);
        if (_back.Count > 0 && string.Equals(_back.Peek(), CurrentPath, StringComparison.OrdinalIgnoreCase)) _back.Pop();
        LocationChanging?.Invoke(this);
        _ = LoadAsync(null, resetScroll: true);
        TitleChanged?.Invoke(this, EventArgs.Empty);
        _host.OnNavigated(this);
    }

    // =====================================================================================
    // Mouse: open, empty-area click, drag & drop, context menu
    // =====================================================================================

    /// <summary>
    /// The item under the pointer, or null for empty space. In Details view a row's container is as wide as the list, but only
    /// its columns count as the item (as in Explorer): the space to the right of the last column is background, so the
    /// folder's own menu can be opened next to any row instead of only below the last one.
    /// </summary>
    /// <param name="inList">The pointer position relative to <see cref="List"/> (from the event, not the live cursor).</param>
    private FileItem? ItemAt(DependencyObject? source, Point inList)
    {
        var lvi = VisualTree.FindAncestor<ListViewItem>(source);
        if (lvi == null) return null;
        if (Mode == ViewMode.Details && VisualTree.FindDescendant<GridViewRowPresenter>(lvi) is { } row)
        {
            double columnsRight = _grid.Columns.Sum(c => c.ActualWidth);
            if (List.TranslatePoint(inList, row).X > columnsRight) return null;
        }
        return lvi.DataContext as FileItem;
    }

    /// <summary>Tests: what a right-click at this point (relative to the list) selects; the menu then shows for <see cref="SelectedItems"/>.</summary>
    internal FileItem? RightClickForTest(Point inList)
    {
        var item = ItemAt(List.InputHitTest(inList) as DependencyObject, inList);
        SelectForRightClick(item);
        return item;
    }

    /// <summary>The background menu: the host's menu for an empty selection (the selection itself is left alone).</summary>
    internal ContextMenu BuildBackgroundMenu() => _host.BuildContextMenu(this, new List<FileItem>());

    /// <summary>The menu for the open folder itself (New, Paste, Refresh…), whatever is selected; for the toolbar's … button.</summary>
    public void ShowBackgroundMenu(UIElement placementTarget)
    {
        var menu = BuildBackgroundMenu();
        menu.PlacementTarget = placementTarget;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private static bool IsChrome(DependencyObject? source) =>
        VisualTree.FindAncestor<ScrollBar>(source) != null || VisualTree.FindAncestor<GridViewColumnHeader>(source) != null;

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var item = ItemAt(e.OriginalSource as DependencyObject, e.GetPosition(List));
        if (item != null && !item.IsEditing) _host.OpenItem(this, item);
    }

    private Point _dragStart;
    private FileItem? _dragItem;
    private FileItem? _pendingSingle;
    private bool _dragging;

    private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        CancelMarquee();
        var src = e.OriginalSource as DependencyObject;
        if (IsChrome(src) || VisualTree.FindAncestor<TextBox>(src) != null) { _dragItem = null; return; }
        var item = ItemAt(src, e.GetPosition(List));
        _dragStart = e.GetPosition(List);
        _dragItem = item;
        _pendingSingle = null;
        bool modifiers = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
        if (item == null)
        {
            BeginMarquee(e.GetPosition(List), Keyboard.Modifiers);
            e.Handled = true; // Details row containers extend beyond their selectable columns.
            return;
        }
        if (e.ClickCount == 1 && !modifiers && List.SelectedItems.Contains(item) && List.SelectedItems.Count > 1)
        {
            // keep the multi-selection so it can be dragged; collapse to one item on mouse up
            _pendingSingle = item;
            e.Handled = true;
        }
    }

    private void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (MarqueePending)
        {
            FinishMarquee();
            e.Handled = true;
            return;
        }
        if (_pendingSingle != null && !_dragging)
        {
            var item = _pendingSingle;
            List.SelectedItems.Clear();
            List.SelectedItem = item;
            FocusItem(item);
        }
        _pendingSingle = null;
        _dragItem = null;
    }

    private void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (MarqueePending)
        {
            if (e.LeftButton != MouseButtonState.Pressed) CancelMarquee();
            else MoveMarquee(e.GetPosition(List));
            e.Handled = true;
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem == null || _dragging || _dragItem.IsEditing) return;
        var pos = e.GetPosition(List);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var dragItems = SelectedItems.Where(i => !i.IsDrive).ToList();
        if (!dragItems.Contains(_dragItem) && !_dragItem.IsDrive) dragItems = new() { _dragItem };
        if (dragItems.Count == 0) return;
        DataObject data;
        if (dragItems.Any(i => i.IsVirtual))
        {
            _dragItem = null;
            var prepared = _host.PrepareVirtualDrag(this, dragItems);
            if (prepared == null) return;
            data = prepared;
        }
        else
        {
            data = new DataObject();
            var sc = new StringCollection();
            sc.AddRange(dragItems.Select(i => i.FullPath).ToArray());
            data.SetFileDropList(sc);
        }
        _dragging = true;
        var allowed = dragItems.Any(i => i.IsVirtual) ? DragDropEffects.Copy : DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link;
        try { DragDrop.DoDragDrop(List, data, allowed); }
        catch { }
        finally { _dragging = false; _dragItem = null; _pendingSingle = null; }
    }

    private string? DropTarget(DragEventArgs e, out FileItem? overItem)
    {
        overItem = ItemAt(e.OriginalSource as DependencyObject, e.GetPosition(List));
        if (overItem != null && overItem.IsDirectory && !overItem.IsVirtual) return overItem.FullPath;
        if (!CanModify) return null;
        return CurrentPath;
    }

    public static DragDropEffects ChooseEffect(DragEventArgs e, string[] files, string target)
    {
        if ((e.KeyStates & DragDropKeyStates.ControlKey) != 0) return DragDropEffects.Copy;
        if ((e.KeyStates & DragDropKeyStates.ShiftKey) != 0) return DragDropEffects.Move;
        var tr = Path.GetPathRoot(target);
        bool sameDrive = files.All(f => string.Equals(Path.GetPathRoot(f), tr, StringComparison.OrdinalIgnoreCase));
        return sameDrive ? DragDropEffects.Move : DragDropEffects.Copy;
    }

    /// <summary>A frame around the list: what is dragged would go into the folder shown.</summary>
    private readonly Border _dropHere = new() { BorderThickness = new Thickness(2), CornerRadius = Metrics.Now.RadiusField, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private FileItem? _dropItem;

    /// <summary>Marks where a drop would go: a folder in the list, or the folder shown; neither when it isn't possible.</summary>
    private void ShowDropTarget(FileItem? folder, bool here)
    {
        if (!ReferenceEquals(folder, _dropItem))
        {
            if (_dropItem != null) _dropItem.IsDropTarget = false;
            _dropItem = folder;
            if (folder != null) folder.IsDropTarget = true;
        }
        _dropHere.Visibility = here ? Visibility.Visible : Visibility.Collapsed;
    }

    internal FileItem? DropItemForTest => _dropItem;
    internal bool DropHereForTest => _dropHere.Visibility == Visibility.Visible;

    /// <summary>Already in this folder: moving there does nothing. Over another file, Ctrl still makes a copy.</summary>
    private static bool StaysHere(DragEventArgs e, string[] files, string target, FileItem? over) =>
        files.All(f => string.Equals(Path.GetDirectoryName(f), target, StringComparison.OrdinalIgnoreCase)) && (over == null || ChooseEffect(e, files, target) == DragDropEffects.Move);

    private void OnDragOver(object sender, DragEventArgs e)
    {
        AllowDropAt(e, out var folder);
        bool goes = e.Effects != DragDropEffects.None;
        ShowDropTarget(goes ? folder : null, here: goes && folder == null);
    }

    private void AllowDropAt(DragEventArgs e, out FileItem? folder)
    {
        folder = null;
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (WebItems.In(e.Data))
        {
            if (DropTarget(e, out var into) == null) return;
            e.Effects = DragDropEffects.Copy;
            if (into is { IsDirectory: true, IsVirtual: false }) folder = into;
            return;
        }
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        var files = e.Data.GetData(DataFormats.FileDrop) as string[];
        var target = DropTarget(e, out var over);
        if (files == null || target == null) return;
        if (files.Any(f => string.Equals(f.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return;
        if (StaysHere(e, files, target, over)) return;
        e.Effects = ChooseEffect(e, files, target);
        if (over is { IsDirectory: true, IsVirtual: false }) folder = over;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        ShowDropTarget(null, here: false);
        e.Handled = true;
        if (WebItems.Read(e.Data) is { } fromWeb)
        {
            if (DropTarget(e, out _) is { } here) _host.DropWeb(fromWeb, here);
            return;
        }
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var target = DropTarget(e, out var over);
        if (target == null) return;
        if (files.Any(f => string.Equals(f.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))) return;
        if (StaysHere(e, files, target, over)) return;
        _host.DropFiles(this, files, target, ChooseEffect(e, files, target));
    }

    private void OnRightDown(object sender, MouseButtonEventArgs e)
    {
        CancelMarquee();
        var src = e.OriginalSource as DependencyObject;
        if (IsChrome(src) || VisualTree.FindAncestor<TextBox>(src) != null) return;
        SelectForRightClick(ItemAt(src, e.GetPosition(List)));
    }

    /// <summary>Right-click on an item keeps a selection that includes it (multi-select menus), otherwise selects just it;
    /// on empty space it clears the selection, so the menu is the folder's own.</summary>
    private void SelectForRightClick(FileItem? item)
    {
        if (item == null) { List.SelectedItems.Clear(); List.Focus(); }
        else if (!List.SelectedItems.Contains(item)) { List.SelectedItems.Clear(); List.SelectedItem = item; }
    }

    private void OnRightUp(object sender, MouseButtonEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject;
        if (IsChrome(src) || VisualTree.FindAncestor<TextBox>(src) != null) return; // a name being typed has the menu for text
        e.Handled = true;
        ShowContextMenu(null);
    }

    public void ShowContextMenu(UIElement? placementTarget)
    {
        var menu = _host.BuildContextMenu(this, SelectedItems);
        menu.PlacementTarget = placementTarget ?? List;
        menu.Placement = placementTarget == null ? PlacementMode.MousePoint : PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
