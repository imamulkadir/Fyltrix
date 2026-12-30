using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Preview;

namespace Fyltrix.UI;

/// <summary>Two files next to each other (rendered), or a line-by-line text diff.</summary>
public sealed class CompareWindow : Window, ILookChanged
{
    /// <summary>The same text diff and rendered families this window actually supports; extensions may differ.</summary>
    internal static bool Compatible(string left, string right)
    {
        var a = FileKinds.KindFor(left, false);
        var b = FileKinds.KindFor(right, false);
        if (FileKinds.IsTextLike(a) && FileKinds.IsTextLike(b))
            return (a != PreviewKind.Auto || IsText(left)) && (b != PreviewKind.Auto || IsText(right));
        if (a is PreviewKind.Image or PreviewKind.Svg && b is PreviewKind.Image or PreviewKind.Svg) return true;
        if (a is PreviewKind.Media or PreviewKind.NativeMedia && b is PreviewKind.Media or PreviewKind.NativeMedia) return true;
        if (a == PreviewKind.ShellHandler && b == PreviewKind.ShellHandler)
            return ShellPreviewHost.FindHandler(left) is { } handler && ShellPreviewHost.FindHandler(right) == handler;
        return a == b && a is PreviewKind.Pdf or PreviewKind.Image or PreviewKind.Docx or PreviewKind.Xlsx;
    }

    internal static bool IsText(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Span<byte> bytes = stackalloc byte[4096];
            int n = file.Read(bytes);
            // UTF-16 BOMs are text too; otherwise reject binary control bytes.
            if (n >= 2 && (bytes[0] == 0xff && bytes[1] == 0xfe || bytes[0] == 0xfe && bytes[1] == 0xff)) return true;
            foreach (byte value in bytes[..n]) if (value < 32 && value is not (9 or 10 or 13 or 12)) return false;
            return true;
        }
        catch { return false; }
    }
    private string _left, _right;
    private PreviewPane _leftPane = new(showHeader: true, showPopOut: false, nativePdfInput: true);
    private PreviewPane _rightPane = new(showHeader: true, showPopOut: false, nativePdfInput: true);
    private readonly PreviewPane _diffPane = new(showHeader: false, showPopOut: false);
    private readonly Grid _sideBySide = new();
    private readonly Button _btnSide, _btnDiff;
    private readonly TextBlock _leftLabel = new(), _rightLabel = new();
    private readonly CheckBox _syncScroll;
    private bool _diffMode;
    private bool _nativePdf, _closed;
    private PdfCommentsPanel _leftComments = new(), _rightComments = new();
    private PdfCommentsFlyout _leftFlyout, _rightFlyout;
    private readonly AppSettings? _settings;
    private readonly CompareCommentsSidebar _sidebar;
    private readonly ColumnDefinition _sidebarCol = new() { Width = new GridLength(0) };
    private readonly GridSplitter _sidebarSplitter;
    private readonly Button _btnComments;
    private readonly TextBlock _commentCount = new() { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Grid _files;
    private readonly System.Windows.Shapes.Path _sideIcon = MainWindow.SidesIcon();
    private readonly List<TextBlock> _labels = new();
    private bool _commentsWanted, _commentsAsked, _sidebarShown;
    private double _sidebarWidth;
    private const double PaneMinWidth = 240, PaneGoodWidth = 320, LabelsFrom = 900;
    private NativePdfWheelMirror? _pdfWheel;
    private NativePdfAccess? _pdfAccess;
    private int _pdfGeneration;

    public CompareWindow(Window owner, string left, string right, AppSettings? settings = null)
    {
        _settings = settings;
        _commentsWanted = settings?.CompareComments ?? true;
        _sidebarWidth = settings?.CompareCommentsWidth is { } kept && double.IsFinite(kept) ? Math.Clamp(kept, CompareCommentsSidebar.SmallestWidth, 900) : CompareCommentsSidebar.DefaultWidth;
        Resources = new ResourceDictionary { MergedDictionaries = { Theme.ReviewLook() } };
        _left = left;
        _right = right;
        // Use the opening window for initial placement/lifetime only. WPF ownership would
        // keep Compare above it even when the user activates the directory window.
        Title = "Compare";
        Background = Theme.Brush("Bg1");
        this.TextSized(13);
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(1700, wa.Width * 0.9);
        Height = Math.Min(1000, wa.Height * 0.88);
        MinWidth = 640; MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Icon = AppIcon.ForWindow();
        void PlaceInitially()
        {
            // Respect explicit/offscreen placement. No activation or ongoing Z-order changes.
            if (WindowStartupLocation != WindowStartupLocation.Manual && WindowState == WindowState.Normal)
                WindowPlacement.CenterOn(this, owner);
        }
        SourceInitialized += (_, _) => { Shell.UseDarkTitleBar(this); TaskbarIdentity.Apply(this); AppIcon.ApplyToHwnd(this); PlaceInitially(); };
        Loaded += (_, _) => PlaceInitially(); // after the destination monitor's DPI has been applied
        Loaded += (_, _) =>
        {
            MirrorWheel();
            ConnectPdfAccess();
        };
        LocationChanged += (_, _) => _pdfAccess?.RefreshGeometry();
        SizeChanged += (_, _) => _pdfAccess?.RefreshGeometry();
        void OpeningWindowClosed(object? sender, EventArgs args) { if (!_closed) Close(); }
        owner.Closed += OpeningWindowClosed;

        var root = new DockPanel();
        // ---------- toolbar ----------
        // left: how to compare; right: the comments of both PDFs; between them, in the text diff, which files these are
        var bar = new DockPanel { Background = Theme.Brush("Bg2"), Height = 43, LastChildFill = true };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        _btnSide = Theme.SmallButton("\uE8A9", "Side by side", "Show both files rendered next to each other");
        ((StackPanel)_btnSide.Content).Children.RemoveAt(0);
        ((StackPanel)_btnSide.Content).Children.Insert(0, _sideIcon);
        _btnDiff = Theme.SmallButton("\uE8A5", "Text diff", "Line-by-line differences (text, JSON, XML, CSV, code…)");
        var swap = Theme.SmallButton("\uE8AB", "Swap", "Swap left and right");
        _btnSide.Click += (_, _) => SetMode(false);
        _btnDiff.Click += (_, _) => SetMode(true);
        swap.Click += (_, _) => Swap();
        // side by side: scrolling one file scrolls the other to the same place (the text diff is one table, so it always does)
        _syncScroll = new CheckBox
        {
            Content = "Sync scrolling", IsChecked = true, Foreground = Theme.Brush("Fg1"), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0), ToolTip = "Scroll both files together",
        };
        ToolTipService.SetShowOnDisabled(_syncScroll, true);
        _syncScroll.Checked += (_, _) =>
        {
            if (_nativePdf) _pdfAccess?.EnableSync(true);
            else if (SyncScrolling) _leftPane.RequestScrollReport();
        };
        _syncScroll.Unchecked += (_, _) => _pdfAccess?.EnableSync(false);
        _btnSide.Margin = _btnDiff.Margin = new Thickness(0);
        tools.Children.Add(new Border { Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _btnSide, _btnDiff } }, Padding = new Thickness(1),
            BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Background = Theme.Brush("Bg1") });
        tools.Children.Add(new Border { Width = 1, Height = 20, Background = Theme.Brush("Line"), Margin = new Thickness(10, 0, 9, 0) });
        tools.Children.Add(swap);
        _syncScroll.Margin = new Thickness(12, 0, 12, 0);
        tools.Children.Add(_syncScroll);
        DockPanel.SetDock(tools, Dock.Left);
        bar.Children.Add(tools);

        _btnComments = Theme.SmallButton("\uE90A", "Comments", "Show or hide the comments of both PDFs");
        _btnComments.Margin = new Thickness(0, 0, 10, 0);
        _btnComments.VerticalAlignment = VerticalAlignment.Center;
        _commentCount.Foreground = Theme.Brush("Fg2");
        ((StackPanel)_btnComments.Content).Children.Add(_commentCount);
        _btnComments.Click += (_, _) => ToggleComments();
        DockPanel.SetDock(_btnComments, Dock.Right);
        bar.Children.Add(_btnComments);
        foreach (var button in new[] { _btnSide, _btnDiff, swap, _btnComments }) Reachable(button);
        foreach (var button in new[] { _btnSide, _btnDiff, swap }) _labels.Add((TextBlock)((StackPanel)button.Content).Children[1]);

        _files = new Grid { Margin = new Thickness(8, 0, 8, 0) };
        _files.ColumnDefinitions.Add(new ColumnDefinition());
        _files.ColumnDefinitions.Add(new ColumnDefinition());
        var lp = FilePicker(_leftLabel, isLeft: true);
        var rp = FilePicker(_rightLabel, isLeft: false);
        Grid.SetColumn(rp, 1);
        _files.Children.Add(lp);
        _files.Children.Add(rp);
        bar.Children.Add(_files);
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(new Border { Child = bar, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) });
        DockPanel.SetDock(root.Children[0], Dock.Top);

        // ---------- body ----------
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition());
        body.ColumnDefinitions.Add(_sidebarCol);
        _sideBySide.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = PaneMinWidth });
        _sideBySide.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
        _sideBySide.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = PaneMinWidth });
        var splitter = new GridSplitter { HorizontalAlignment = HorizontalAlignment.Stretch, Background = Theme.Brush("Bg0"), Focusable = false };
        Grid.SetColumn(splitter, 1);
        PdfCommentsFlyout Flyout(PreviewPane pane, PdfCommentsPanel comments) => new(this, pane, comments, () => ReferenceEquals(pane, _leftPane) ? _left : _right, docked: true);
        _leftFlyout = Flyout(_leftPane, _leftComments);
        _rightFlyout = Flyout(_rightPane, _rightComments);
        Grid.SetColumn(_rightPane, 2);
        _sideBySide.Children.Add(_leftPane);
        _sideBySide.Children.Add(splitter);
        _sideBySide.Children.Add(_rightPane);
        // Viewer, comments and card belong to a document and change sides with it: which side it is on is looked up each time.
        foreach (var (pane, comments, flyout) in new[] { (_leftPane, _leftComments, _leftFlyout), (_rightPane, _rightComments, _rightFlyout) })
        {
            int Side() => ReferenceEquals(pane, _leftPane) ? 0 : 1;
            comments.PageRequested += (page, heights) => _pdfAccess?.GoToPage(Side(), page, heights);
            // A comment reveal scrolled one side natively: the other side follows under the usual sync rules.
            flyout.NativeScrolling += () => _pdfAccess?.PreferNativeInput(Side());
            flyout.NativeScrolled += () => _pdfAccess?.AlignPeerAfterReveal(Side());
            comments.StateChanged += (_, _) => ArrangeSidebar();
            pane.NativePdfLoaded += (_, _) => RefreshPdfAccess(Side());
            pane.Scrolled += (_, p) => { if (SyncScrolling) (Side() == 0 ? _rightPane : _leftPane).ScrollTo(p); };
            pane.EscapePressed += (_, _) => Close();
            pane.SizeChanged += (_, _) => _pdfAccess?.RefreshGeometry();
            pane.UseCompareHeader(right: Side() == 1);
            pane.HeaderClicked += () => { if (_nativePdf) _sidebar!.Show(Side()); };
            var choose = Theme.SmallButton("\uE838", "", "Choose a different file");
            System.Windows.Automation.AutomationProperties.SetName(choose, "Choose a different file for this side");
            choose.Click += (_, _) => ChooseFile(Side() == 0);
            Reachable(choose);
            pane.AddHeaderAction(choose);
        }
        body.Children.Add(_sideBySide);
        body.Children.Add(_diffPane);

        _sidebar = new CompareCommentsSidebar(List(_leftComments, _leftFlyout), List(_rightComments, _rightFlyout)) { Visibility = Visibility.Collapsed };
        static CompareCommentList List(PdfCommentsPanel comments, PdfCommentsFlyout shown)
        {
            var list = new CompareCommentList(comments);
            shown.LocationChanged += () => { if (list.Details.Comment != null && ReferenceEquals(list.Details.Comment, shown.ShownComment)) list.Details.SetNote(shown.LocationNote); };
            return list;
        }
        _sidebar.ActiveChanged += ShowActive;
        _sidebar.CollapseButton.Click += (_, _) => { if (_sidebarShown) ToggleComments(); };
        var sidebarFrame = new Border { Child = _sidebar, BorderBrush = Theme.Brush("Bg0"), BorderThickness = new Thickness(1, 0, 0, 0) };
        Grid.SetColumn(sidebarFrame, 1);
        body.Children.Add(sidebarFrame);
        // inside the sidebar's own edge: nothing of WPF can be drawn or grabbed above a PDF
        _sidebarSplitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Left, Background = System.Windows.Media.Brushes.Transparent, Focusable = false,
            ResizeBehavior = GridResizeBehavior.PreviousAndCurrent, Visibility = Visibility.Collapsed, ToolTip = "Drag to resize; double-click for the usual width" };
        _sidebarSplitter.DragCompleted += (_, _) => KeepSidebarWidth(_sidebarCol.ActualWidth);
        _sidebarSplitter.MouseDoubleClick += (_, e) => { KeepSidebarWidth(CompareCommentsSidebar.DefaultWidth); e.Handled = true; };
        Grid.SetColumn(_sidebarSplitter, 1);
        body.Children.Add(_sidebarSplitter);
        SizeChanged += (_, _) => { ArrangeToolbar(); ArrangeSidebar(); };
        root.Children.Add(body);
        Content = root;

        _leftPane.ReportsScroll = _rightPane.ReportsScroll = true;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            var search = _sidebar[_sidebar.Active].Search;
            if (search.IsKeyboardFocused && search.Text.Length > 0) { search.Text = ""; e.Handled = true; return; } // first the search, then the window
            Close();
        };
        _diffPane.EscapePressed += (_, _) => Close();
        Closed += (_, _) =>
        {
            _closed = true;
            ++_pdfGeneration;
            _pdfWheel?.Dispose();
            _pdfAccess?.Dispose();
            _leftFlyout.Dispose(); _rightFlyout.Dispose();
            owner.Closed -= OpeningWindowClosed;
            _leftPane.DisposeWeb(); _rightPane.DisposeWeb(); _diffPane.DisposeWeb();
        };

        bool bothText = FileKinds.IsTextLike(FileKinds.KindFor(left, false)) && FileKinds.IsTextLike(FileKinds.KindFor(right, false));
        _diffMode = bothText;
        Reload();
    }

    /// <summary>Whether scrolling one side scrolls the other (the "Sync scrolling" checkbox; on by default).</summary>
    public bool SyncScrolling { get => (!_nativePdf || _syncScroll.IsEnabled) && _syncScroll.IsChecked == true; set => _syncScroll.IsChecked = value; }

    internal PreviewPane LeftPane => _leftPane;
    internal PreviewPane RightPane => _rightPane;
    internal CheckBox SyncScrollCheck => _syncScroll;
    internal PdfCommentsPanel LeftComments => _leftComments;
    internal PdfCommentsPanel RightComments => _rightComments;
    internal NativePdfAccess? PdfAccess => _pdfAccess;
    internal NativePdfWheelMirror? PdfWheel => _pdfWheel;
    internal PdfCommentsFlyout LeftCommentsFlyout => _leftFlyout;
    internal PdfCommentsFlyout RightCommentsFlyout => _rightFlyout;

    private FrameworkElement FilePicker(TextBlock label, bool isLeft)
    {
        label.Foreground = Theme.Brush("Fg1");
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(6, 0, 0, 0);
        var change = Theme.SmallButton("\uE838", "", "Choose a different file");
        change.Click += (_, _) => ChooseFile(isLeft);
        System.Windows.Automation.AutomationProperties.SetName(change, $"Choose a different file for the {(isLeft ? "left" : "right")} side");
        Reachable(change);
        var dp = new DockPanel { Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(change, Dock.Left);
        dp.Children.Add(change);
        dp.Children.Add(label);
        return dp;
    }

    /// <summary>The documents change sides. Side by side nothing is loaded again: viewers, comments, search and what is chosen go along,
    /// and so do zoom and page.</summary>
    internal void Swap()
    {
        (_left, _right) = (_right, _left);
        (_leftPane, _rightPane) = (_rightPane, _leftPane);
        (_leftComments, _rightComments) = (_rightComments, _leftComments);
        (_leftFlyout, _rightFlyout) = (_rightFlyout, _leftFlyout);
        Grid.SetColumn(_leftPane, 0);
        Grid.SetColumn(_rightPane, 2);
        _sidebar.Swap();
        if (_pdfWheel != null) MirrorWheel();
        if (_diffMode) { Reload(); return; }
        ShowNames();
        ArrangeSidebar();
        ConnectPdfAccess();
    }

    private void MirrorWheel()
    {
        _pdfWheel?.Dispose();
        _pdfWheel = new NativePdfWheelMirror(_leftPane, _rightPane, () => _pdfAccess, () => _nativePdf && SyncScrolling)
        {
            Moves = side => // with linked scrolling, both pages
            {
                if (side == 0 || SyncScrolling) _leftFlyout.Highlight.Moving();
                if (side == 1 || SyncScrolling) _rightFlyout.Highlight.Moving();
            },
            Clicked = (side, at) =>
            {
                (side == 0 ? _leftFlyout : _rightFlyout).Highlight.Page.HasViewersBox = true;
                ClickTask = ChooseAtAsync(side == 0 ? _leftPane : _rightPane, at);
            },
        };
    }

    private struct ClickPoint { public int X, Y; }
    private struct ClickRect { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref ClickPoint point);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out ClickRect rectangle);

    /// <summary>What was found at the last click, for finding out why nothing was chosen.</summary>
    internal string LastClick { get; private set; } = "";
    internal Task ClickTask { get; private set; } = Task.CompletedTask;

    /// <summary>A click on a comment in a PDF chooses it, as in the list; the sidebar opens for it. The page doesn't move. A click anywhere
    /// else changes nothing.</summary>
    private async Task ChooseAtAsync(PreviewPane pane, Point screen)
    {
        int Side() => ReferenceEquals(pane, _leftPane) ? 0 : 1;
        var comments = _sidebar[Side()].Source;
        if (!_nativePdf || comments.Comments.Count == 0 || comments.PageGeometry.Count == 0) return;
        var (all, pages) = (comments.Comments, comments.PageGeometry);
        var outline = (Side() == 0 ? _leftFlyout : _rightFlyout).Highlight.Page;
        var corner = new ClickPoint { X = (int)screen.X, Y = (int)screen.Y };
        if (!ScreenToClient(pane.Web.Handle, ref corner) || !GetClientRect(pane.Web.Handle, out var size)) return;
        var (sure, at) = await outline.PageAtAsync(new Point(corner.X, corner.Y), new Size(size.Right, size.Bottom), pages);
        // otherwise, for example when a page is smaller than the viewer, the viewer has to say where its pages are; for a moment it may not
        for (int i = 0; !sure && at == null && i < 8 && !_closed; i++)
        {
            if (i > 0) await Task.Delay(150);
            at = await NativePdfLocator.PageAtAsync(pane.Web.Handle, screen, pages);
            if (at == null && !(await NativePdfLocator.PageAreaAsync(pane.Web.Handle, pages)).IsEmpty) break; // it does, and there is no page
        }
        LastClick = $"sure {sure}, at {at}, {outline.LastPoint}";
        if (_closed || at is not { } place || !ReferenceEquals(all, comments.Comments)) return;
        if (NativePdfLocator.CommentAt(all, pages, place.Page, place.At) is not { } comment) return;
        _sidebar[Side()].Choose(comment, inPlace: true);
        _sidebar.Show(Side());
        if (!_sidebarShown) ToggleComments();
    }

    /// <summary>The active document is the one whose comments the sidebar shows. Its tab, its header or a click on one of its
    /// comments choose it, never another click or scrolling in a PDF: the other document can be looked at without losing the place in the comments.</summary>
    private void ShowActive()
    {
        if (_sidebar == null) return;
        _leftPane.ShowCompareSide(right: false, _nativePdf ? _sidebar.Active == 0 : null);
        _rightPane.ShowCompareSide(right: true, _nativePdf ? _sidebar.Active == 1 : null);
        if (!_nativePdf) return;
        _leftFlyout.OutlineIfActive(_sidebar.Active == 0);
        _rightFlyout.OutlineIfActive(_sidebar.Active == 1);
    }

    private void ShowNames()
    {
        _leftLabel.Text = Path.GetFileName(_left);
        _leftLabel.ToolTip = _left;
        _rightLabel.Text = Path.GetFileName(_right);
        _rightLabel.ToolTip = _right;
        Title = $"Compare – {Path.GetFileName(_left)}  ↔  {Path.GetFileName(_right)}";
    }

    private void ChooseFile(bool isLeft)
    {
        var current = isLeft ? _left : _right;
        var dlg = new Microsoft.Win32.OpenFileDialog { InitialDirectory = Path.GetDirectoryName(current), Title = "Choose a file to compare" };
        if (dlg.ShowDialog(this) != true) return;
        if (isLeft) _left = dlg.FileName; else _right = dlg.FileName;
        Reload();
    }

    // ------------------------------------------------------------------ comments

    internal CompareCommentsSidebar Sidebar => _sidebar;
    internal Button CommentsButton => _btnComments;
    internal bool SidebarShown => _sidebarShown;
    internal double SidebarWidth => _sidebarCol.Width.Value;

    internal void ToggleComments()
    {
        _commentsWanted = _commentsAsked = !_sidebarShown;
        if (_commentsWanted) { _leftFlyout.ReadAgainIfChanged(); _rightFlyout.ReadAgainIfChanged(); }
        if (_settings != null) { _settings.CompareComments = _commentsWanted; _settings.Save(); }
        ArrangeSidebar();
    }

    internal void KeepSidebarWidth(double width)
    {
        _sidebarWidth = Math.Clamp(Math.Round(width), CompareCommentsSidebar.SmallestWidth, 900);
        if (_settings != null) { _settings.CompareCommentsWidth = _sidebarWidth; _settings.Save(); }
        ArrangeSidebar();
    }

    /// <summary>The sidebar has a column of its own beside the PDFs. By itself it is there only when there are comments, and gives way when
    /// the window is too narrow for two readable documents; the button always opens it.</summary>
    private void ArrangeSidebar()
    {
        int count = _leftComments.Comments.Count + _rightComments.Comments.Count;
        // from the start, not only once the comments are read: a PDF fits its page to the room there is when it is opened
        bool any = count > 0 || !_leftComments.HasResult || !_rightComments.HasResult;
        double room = ActualWidth > 0 ? ActualWidth : Width;
        bool show = _nativePdf && _commentsWanted && (_commentsAsked || any && room >= 2 * PaneGoodWidth + CompareCommentsSidebar.SmallestWidth);
        _btnComments.Visibility = _nativePdf ? Visibility.Visible : Visibility.Collapsed;
        _btnComments.Background = show ? Theme.Brush("ReviewTint") : System.Windows.Media.Brushes.Transparent;
        ((TextBlock)((StackPanel)_btnComments.Content).Children[0]).Foreground = Theme.Brush(show ? "Review" : "Fg1");
        _commentCount.Text = _leftComments.HasResult && _rightComments.HasResult ? count.ToString() : "";
        System.Windows.Automation.AutomationProperties.SetName(_btnComments, $"Comments, {count}, {(show ? "shown" : "hidden")}");
        _sidebar.Update(0, _left);
        _sidebar.Update(1, _right);
        ShowActive();
        double pane = _commentsAsked ? PaneMinWidth : PaneGoodWidth;
        double width = show ? Math.Clamp(_sidebarWidth, Math.Min(150, room), Math.Max(150, room - 2 * pane - 24)) : 0;
        _sidebarCol.MinWidth = show ? Math.Min(width, CompareCommentsSidebar.SmallestWidth) : 0;
        _sidebarCol.MaxWidth = show ? Math.Max(150, room - 2 * PaneMinWidth - 24) : 0;
        if (_sidebarCol.Width.Value != width) _sidebarCol.Width = new GridLength(width);
        _sidebar.Visibility = _sidebarSplitter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _sidebarShown = show;
    }

    /// <summary>With the Tab key, too, and then with a ring around it; and with a name for screen readers.</summary>
    internal static void Reachable(Button button)
    {
        button.Focusable = true;
        button.SetResourceReference(FocusVisualStyleProperty, "FlCardFocus");
        if (System.Windows.Automation.AutomationProperties.GetName(button).Length == 0 && (button.Content as StackPanel)?.Children.OfType<TextBlock>().LastOrDefault() is { Text.Length: > 1 } label)
            System.Windows.Automation.AutomationProperties.SetName(button, label.Text);
    }

    /// <summary>In a narrow window only the icons stay; their tooltips say what they do.</summary>
    private void ArrangeToolbar()
    {
        var labels = ActualWidth is > 0 and < LabelsFrom ? Visibility.Collapsed : Visibility.Visible;
        foreach (var label in _labels) label.Visibility = labels;
    }

    void ILookChanged.LookChanged()
    {
        Resources.MergedDictionaries[0] = Theme.ReviewLook();
        _sidebar.Show(_sidebar.Active);
        _sidebar[0].Details.PaintJump(); _sidebar[1].Details.PaintJump();
        ArrangeSidebar();
        ShowMode();
    }

    private void ShowMode()
    {
        foreach (var (button, on) in new[] { (_btnSide, !_diffMode), (_btnDiff, _diffMode) })
        {
            button.Background = on ? Theme.Brush("Line") : System.Windows.Media.Brushes.Transparent;
            var colour = Theme.Brush(on ? "Review" : "Fg1");
            if (button == _btnSide) _sideIcon.Stroke = colour; else ((TextBlock)((StackPanel)button.Content).Children[0]).Foreground = colour;
            System.Windows.Automation.AutomationProperties.SetItemStatus(button, on ? "Selected" : "");
        }
        _files.Visibility = _diffMode ? Visibility.Visible : Visibility.Collapsed; // side by side, each document has its own header
    }

    internal void SetMode(bool diff)
    {
        _diffMode = diff;
        Reload();
    }

    private void Reload()
    {
        _leftFlyout.Close(); _rightFlyout.Close();
        ShowNames();
        ShowMode();
        _nativePdf = !_diffMode && (FileKinds.KindFor(_left, false) == PreviewKind.Pdf || FileKinds.KindFor(_right, false) == PreviewKind.Pdf);
        _leftPane.ReportsScroll = FileKinds.KindFor(_left, false) != PreviewKind.Pdf;
        _rightPane.ReportsScroll = FileKinds.KindFor(_right, false) != PreviewKind.Pdf;
        _syncScroll.IsEnabled = !_diffMode && !_nativePdf;
        _syncScroll.ToolTip = _nativePdf
            ? "Connecting native PDF accessibility scrolling…"
            : _diffMode ? "The text diff always scrolls both files together" : "Scroll both files together";

        if (_diffMode)
        {
            _sideBySide.Visibility = Visibility.Collapsed;
            _diffPane.Visibility = Visibility.Visible;
            _diffPane.ShowDiff(_left, _right);
        }
        else
        {
            _diffPane.Visibility = Visibility.Collapsed;
            _sideBySide.Visibility = Visibility.Visible;
            _leftPane.Show(_left, delayMs: 0);
            _rightPane.Show(_right, delayMs: 0);
        }
        _leftComments.ShowFile(_diffMode ? "" : _left);
        _rightComments.ShowFile(_diffMode ? "" : _right);
        ArrangeSidebar();
        ConnectPdfAccess();
    }

    private void RefreshPdfAccess(int side)
    {
        if (_closed || !_nativePdf) return;
        if (_pdfAccess == null) { ConnectPdfAccess(); return; }
        bool left = FileKinds.KindFor(_left, false) == PreviewKind.Pdf;
        bool right = FileKinds.KindFor(_right, false) == PreviewKind.Pdf;
        if (!_pdfAccess.MatchesHandles(left ? _leftPane.Web.Handle : IntPtr.Zero, right ? _rightPane.Web.Handle : IntPtr.Zero))
        { ConnectPdfAccess(); return; }
        _syncScroll.IsEnabled = false;
        _syncScroll.ToolTip = "Reconnecting native PDF accessibility scrolling...";
        _pdfAccess.Refresh(side);
        _pdfAccess.EnableSync(_syncScroll.IsChecked == true);
    }

    private void ConnectPdfAccess()
    {
        int generation = ++_pdfGeneration;
        _pdfAccess?.Dispose();
        _pdfAccess = null;
        if (!_nativePdf || !IsLoaded || _closed) return;
        _syncScroll.IsEnabled = false;
        _syncScroll.ToolTip = "Connecting native PDF accessibility scrolling…";
        bool left = FileKinds.KindFor(_left, false) == PreviewKind.Pdf;
        bool right = FileKinds.KindFor(_right, false) == PreviewKind.Pdf;
        _pdfAccess = new NativePdfAccess(left ? _leftPane.Web.Handle : IntPtr.Zero, right ? _rightPane.Web.Handle : IntPtr.Zero,
            (a, b, error) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed || generation != _pdfGeneration) return;
                _leftComments.NavigationAvailable = a;
                _rightComments.NavigationAvailable = b;
                _syncScroll.IsEnabled = left && right && a && b && error == null;
                _syncScroll.ToolTip = error ?? (_syncScroll.IsEnabled
                    ? "Synchronize native PDFs by relative vertical position. Different page counts are supported."
                    : "Native PDF scroll interfaces are not ready for both documents.");
            })));
        _pdfAccess.EnableSync(_syncScroll.IsChecked == true && left && right);
    }

    public void Release(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        _leftPane.ReleaseIfShowing(list);
        _rightPane.ReleaseIfShowing(list);
    }
}
