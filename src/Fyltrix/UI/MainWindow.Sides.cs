using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Two folders side by side in one tab. One side has the focus: it is what <see cref="View"/> is, so every command, menu,
/// shortcut and the preview act on it, and Copy on one side and Paste on the other need nothing of their own.
/// Each side has its own address bar and search box. With one side, everything is where it always was.</summary>
public sealed partial class MainWindow
{
    /// <summary>The row above a folder: Back, Forward, Up, Refresh, the address and the search box.</summary>
    private sealed class FolderBar
    {
        public readonly DockPanel Root = new() { LastChildFill = true };
        public readonly StackPanel Buttons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        public Button Back = null!, Forward = null!, Up = null!, Refresh = null!;
        public readonly TextBox Address = new(), Search = new();
        public readonly BreadcrumbBar Crumbs = new();
        public readonly TextBlock SearchHint = new();
        public Border SearchBox = null!;
        public Button SearchClear = null!, SearchScope = null!;
        public bool AddressEditing;
        public FolderView? AddressEditView;
        public ContextMenu? AddressMenu; // the right-click menu of the address box, while it is open
        public string? CrumbKey;
    }

    /// <summary>Where a side's folder is shown.</summary>
    private sealed class Side
    {
        public readonly Border Frame = new();
        public readonly Border BarPlace = new();
        /// <summary>The folders of all tabs on this side; only the active tab's is visible.</summary>
        public readonly Grid Folders = new();
    }

    private readonly FolderBar?[] _bars = new FolderBar?[2];
    private readonly Side[] _sides = { new(), new() };
    private readonly Grid _sidesGrid = new();
    private readonly Border _barRow = new(); // the row across the window that holds the bar of a single side
    private readonly ColumnDefinition _leftCol = new(), _betweenCol = new(), _rightCol = new();
    private Button? _btnSides;

    /// <summary>The bar of the side that has the focus.</summary>
    private FolderBar Bar => BarAt(_active is { OnSecond: true } ? 1 : 0);
    private FolderBar BarAt(int side) => _bars[side] ??= BuildBar(side);
    private TextBox _address => Bar.Address;
    private TextBox _search => Bar.Search;
    private BreadcrumbBar _crumbs => Bar.Crumbs;

    private bool TwoSides => _active is { Second: not null };
    /// <summary>The bars shown, with the folder each belongs to.</summary>
    private IEnumerable<(FolderBar Bar, FolderView View)> ShownBars =>
        _active is { IsFolder: true } tab ? tab.Views.Select((view, side) => (BarAt(side), view)).ToList() : Enumerable.Empty<(FolderBar, FolderView)>();
    private FolderView? ViewOf(FolderBar bar) => ShownBars.FirstOrDefault(b => b.Bar == bar).View;

    private FolderBar BuildBar(int side)
    {
        var bar = new FolderBar();
        bar.Root.Background = Theme.Brush("Bg1"); // the active tab's colour
        Sized(() => bar.Root.Height = Metrics.Now.FieldHeight + 12);
        Button Add(string glyph, string tip, string command, Action<FolderView> act)
        {
            var b = Theme.SmallButton(glyph, "", tip);
            ShowsKeys(() => b.ToolTip = WithKeys(tip, command));
            b.Click += (_, _) => { FocusSide(side); if (ViewOf(bar) is { } view) act(view); };
            bar.Buttons.Children.Add(b);
            return b;
        }
        bar.Back = Add("\uE72B", "Back", "Back", v => v.GoBack());
        bar.Forward = Add("\uE72A", "Forward", "Forward", v => v.GoForward());
        bar.Up = Add("\uE74A", "Up", "Up one level", v => v.GoUp());
        bar.Refresh = Add("\uE72C", "Refresh", "Refresh", _ => RefreshActive());
        DockPanel.SetDock(bar.Buttons, Dock.Left);
        bar.Root.Children.Add(bar.Buttons);
        BuildSearchBox(bar, side);
        DockPanel.SetDock(bar.SearchBox, Dock.Right);
        bar.Root.Children.Add(bar.SearchBox);
        bar.Root.Children.Add(BuildAddressBar(bar, side)); // breadcrumbs, and the full path to type (MainWindow.Address.cs)
        return bar;
    }

    private UIElement BuildSides()
    {
        _sidesGrid.ColumnDefinitions.Add(_leftCol);
        _sidesGrid.ColumnDefinitions.Add(_betweenCol);
        _sidesGrid.ColumnDefinitions.Add(_rightCol);
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            var side = _sides[i];
            var panel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(side.BarPlace, Dock.Top);
            panel.Children.Add(side.BarPlace);
            panel.Children.Add(side.Folders);
            side.Frame.Child = panel;
            side.Frame.CornerRadius = Metrics.Now.RadiusField;
            side.Frame.PreviewMouseDown += (_, _) => FocusSide(index); // before the click does anything
            side.Frame.IsKeyboardFocusWithinChanged += (_, e) => { if ((bool)e.NewValue) FocusSide(index); };
            side.Frame.SizeChanged += (_, _) => FitBars();
            Grid.SetColumn(side.Frame, i * 2);
            _sidesGrid.Children.Add(side.Frame);
        }
        var splitter = new GridSplitter { HorizontalAlignment = HorizontalAlignment.Stretch, Background = Theme.Brush("Bg1"), Focusable = false, ToolTip = "Drag to resize; double-click for equal halves" };
        splitter.DragCompleted += (_, _) => KeepSplit();
        splitter.MouseDoubleClick += (_, e) => { Settings.SideSplit = 0.5; ArrangeSides(); e.Handled = true; };
        Grid.SetColumn(splitter, 1);
        _sidesGrid.Children.Add(splitter);
        return _sidesGrid;
    }

    /// <summary>A window with a line down the middle; the icon font has nothing that says it.</summary>
    internal static System.Windows.Shapes.Path SidesIcon() => new System.Windows.Shapes.Path
    {
        Data = System.Windows.Media.Geometry.Parse("M2.5,1.5 H11.5 A2,2 0 0 1 13.5,3.5 V10.5 A2,2 0 0 1 11.5,12.5 H2.5 A2,2 0 0 1 0.5,10.5 V3.5 A2,2 0 0 1 2.5,1.5 Z M7,1.5 V12.5"),
        Stroke = Theme.Brush("Fg1"), StrokeThickness = 1, Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center,
    };

    private void KeepSplit()
    {
        double all = _leftCol.ActualWidth + _rightCol.ActualWidth;
        if (TwoSides && all > 0) Settings.SideSplit = Math.Round(_leftCol.ActualWidth / all, 3);
    }

    /// <summary>Lays out the active tab: one folder below the usual row, or two, each below its own.</summary>
    private void ArrangeSides()
    {
        if (_active is not { IsFolder: true } tab) return;
        bool two = tab.Second != null;
        double left = double.IsFinite(Settings.SideSplit) ? Math.Clamp(Settings.SideSplit, 0.15, 0.85) : 0.5;
        _leftCol.Width = new GridLength(two ? left : 1, GridUnitType.Star);
        _betweenCol.Width = new GridLength(two ? Metrics.Now.SplitterWidth : 0);
        _rightCol.Width = two ? new GridLength(1 - left, GridUnitType.Star) : new GridLength(0);
        _leftCol.MinWidth = _rightCol.MinWidth = two ? 100 : 0;
        _sides[1].Frame.Visibility = two ? Visibility.Visible : Visibility.Collapsed;
        var bar = BarAt(0);
        var place = two ? _sides[0].BarPlace : _barRow;
        if (bar.Root.Parent != place)
        {
            if (bar.Root.Parent is Border before) before.Child = null;
            place.Child = bar.Root;
        }
        if (two && _sides[1].BarPlace.Child == null) _sides[1].BarPlace.Child = BarAt(1).Root;
        foreach (var view in tab.Views) view.BesideAnother = two;
        PaintSides();
        FitBars();
        FitPreview();
        if (_btnSides != null) _btnSides.Background = two ? Theme.Brush("Bg3") : System.Windows.Media.Brushes.Transparent;
    }

    /// <summary>The side with the focus has a frame in the accent colour.</summary>
    private void PaintSides()
    {
        for (int i = 0; i < 2; i++)
        {
            _sides[i].Frame.BorderThickness = new Thickness(TwoSides ? 1 : 0);
            _sides[i].Frame.Padding = new Thickness(TwoSides ? 2 : 0); // clear of the rounded corners
            _sides[i].Frame.BorderBrush = Theme.Brush(_active?.OnSecond == (i == 1) ? "Accent" : "Line");
        }
    }

    private void FitBars()
    {
        for (int i = 0; i < 2; i++)
        {
            if (_bars[i] is not { } bar) continue;
            double width = TwoSides ? _sides[i].Frame.ActualWidth : _frame.ActualWidth;
            // leaves room for the address
            bar.SearchBox.Width = TwoSides ? Math.Clamp(width * .3, 80, 260) : Math.Clamp(width * .35, 180, 330);
            bar.SearchBox.Margin = new Thickness(8, 6, TwoSides ? 4 : Metrics.Now.BarInset, 6);
            bar.Buttons.Margin = new Thickness(TwoSides ? 2 : Metrics.Now.BarInset, 0, 4, 0);
            bar.Refresh.Visibility = TwoSides && width < 460 ? Visibility.Collapsed : Visibility.Visible; // F5, and in the menus
            if (ScopeLabel(bar) is { } label) label.Visibility = TwoSides ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>One side becomes two, or the one with the focus stays. The other folder is remembered for the next time.</summary>
    internal void ToggleSides()
    {
        if (_fullScreen != null || FolderTab() == null || _active is not { IsFolder: true } tab) return;
        if (tab.Second == null)
        {
            var path = tab.Beside is { } beside && FolderView.Exists(beside) ? beside : tab.View.CurrentPath;
            AddSecond(tab, path);
            FocusSide(1); // the new side is the one to choose a folder for
            View?.FocusList();
            return;
        }
        KeepSplit();
        FilterNow();
        EndAddressEdit();
        View?.EndRename(RenameEnd.Leave);
        var (stays, goes) = (tab.View, tab.OnSecond ? (FolderView)tab.First : tab.Second);
        tab.Beside = goes.CurrentPath;
        goes.Close();
        _sides[tab.OnSecond ? 0 : 1].Folders.Children.Remove(goes);
        if (tab.OnSecond)
        {
            _sides[1].Folders.Children.Remove(stays);
            _sides[0].Folders.Children.Add(stays);
        }
        (tab.First, tab.Second, tab.OnSecond) = (stays, null, false);
        ArrangeSides();
        UpdateTabHeader(tab);
        ShowActiveFolder(stays);
        stays.FocusList();
    }

    /// <summary>Opens a folder on the right of a tab that has one side. The focus stays.</summary>
    private void AddSecond(Tab tab, string path)
    {
        var view = new FolderView(this, path);
        tab.Second = view;
        view.Visibility = tab == _active ? Visibility.Visible : Visibility.Collapsed;
        _sides[1].Folders.Children.Add(view);
        FollowFolder(tab, view);
        UpdateTabHeader(tab);
        if (tab != _active) return;
        ArrangeSides();
        ShowBars();
    }

    /// <summary>Everything from here on acts on this side: it was clicked, or the keyboard went there.</summary>
    internal void FocusSide(int side)
    {
        if (_active is not { Second: not null } tab || tab.OnSecond == (side == 1)) return;
        FilterNow(); // what was just typed belongs to the other side
        EndAddressEdit();
        View?.EndRename(RenameEnd.Leave);
        tab.OnSecond = side == 1;
        PaintSides();
        UpdateTabHeader(tab);
        ShowActiveFolder(tab.View);
    }

    /// <summary>F6: the keyboard goes to the other side.</summary>
    internal void SwitchSide()
    {
        if (_active is not { Second: not null } tab) return;
        FocusSide(tab.OnSecond ? 0 : 1);
        View?.FocusList();
    }

    /// <summary>Window title, commands, status and preview follow the folder that now has the focus.</summary>
    private void ShowActiveFolder(FolderView view)
    {
        _lastFolder = _active;
        ShowBars();
        UpdateAddress();
        UpdateCommands();
        CheckDestination();
        OnSelectionChanged(view);
    }

    /// <summary>Fills in the search boxes of the folders shown.</summary>
    private void ShowBars()
    {
        _suppressSearchEvents = true;
        foreach (var (bar, view) in ShownBars) bar.Search.Text = view.IsSearchResults ? view.SearchQuery : view.Filter;
        _suppressSearchEvents = false;
        foreach (var (bar, view) in ShownBars) { RefreshCrumbs(bar, view); ShowBarButtons(bar, view); }
        UpdateSearchChrome();
    }

    private static void ShowBarButtons(FolderBar bar, FolderView view)
    {
        bar.Back.IsEnabled = view.CanGoBack;
        bar.Forward.IsEnabled = view.CanGoForward;
        bar.Up.IsEnabled = view.CanGoUp;
    }

    /// <summary>Doesn't wait any longer with a filter that is being typed.</summary>
    private void FilterNow()
    {
        if (!_filterTimer.IsEnabled) return;
        _filterTimer.Stop();
        if (View is { IsSearchResults: false } view) view.SetFilter(_search.Text);
    }

    // ---- tests ----
    internal void RefreshFoldersForTest(IEnumerable<string> folders) => RefreshFolders(folders);
    internal IReadOnlyList<FolderView> ShownSides => _active is { IsFolder: true } tab ? tab.Views.ToList() : Array.Empty<FolderView>();
    internal FrameworkElement SideFrame(int side) => _sides[side].Frame;
    internal BreadcrumbBar CrumbsOf(int side) => BarAt(side).Crumbs;
    internal TextBox SearchOf(int side) => BarAt(side).Search;
    internal Button BackOf(int side) => BarAt(side).Back;
    internal bool SideHasFocusFrame(int side) => TwoSides && ReferenceEquals(_sides[side].Frame.BorderBrush, Theme.Brush("Accent"));
    internal string ActiveTabTitle => _active!.Title.Text;
}
