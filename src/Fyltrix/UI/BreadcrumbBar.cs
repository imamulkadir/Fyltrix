using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>One part of the address: its name, where it leads, and whether its ▸ lists the folders inside it.</summary>
public sealed record Crumb(string Name, string Path, bool CanList);

/// <summary>A row of a ▸ or "…" menu: a folder to go to (<see cref="Path"/>), or a note such as "Loading…" (no path).</summary>
public sealed record FolderEntry(string Name, string? Path, bool Current = false)
{
    public FontWeight Weight => Current ? FontWeights.SemiBold : FontWeights.Normal;
    public bool IsChoice => Path != null;
}

/// <summary>
/// The address bar's breadcrumb mode, like File Explorer's: every part of the path is a button that goes there, the ▸
/// after a part lists the folders inside it, parts that don't fit are gathered behind "…" (the current folder and the
/// start of the path stay visible), and clicking empty space switches to typing a path. It only displays and reports
/// choices: navigation and folder listing are done by the main window.
/// </summary>
public sealed class BreadcrumbBar : Border
{
    private readonly CrumbPanel _panel = new();
    private readonly Button _overflow;
    private readonly TextBlock _trailing = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    private IReadOnlyList<Crumb> _crumbs = Array.Empty<Crumb>();

    /// <summary>A part, a listed folder or an overflow entry was chosen.</summary>
    public event Action<string>? NavigateRequested;
    /// <summary>Empty space was clicked: switch to typing a path.</summary>
    public event Action? EditRequested;
    /// <summary>A ▸ was opened: fills the menu (<see cref="SetEntries"/>) with the folders inside <c>crumb.Path</c>; the
    /// third argument is the part after it (shown in bold). The main window lists the folders.</summary>
    public Action<Crumb, ContextMenu, string?>? FillMenu { get; set; }

    public IReadOnlyList<Crumb> Crumbs => _crumbs;
    /// <summary>Tests: the parts currently gathered behind "…".</summary>
    internal IReadOnlyList<Crumb> HiddenCrumbs => _panel.Hidden.Select(i => _crumbs[i]).ToList();
    internal Button OverflowButton => _overflow;
    internal bool OverflowShown => _panel.Hidden.Count > 0;
    internal Button SegmentButton(int index) => (Button)((DockPanel)_panel.Children[index + 1]).Children[1];
    internal Button ChevronButton(int index) => (Button)((DockPanel)_panel.Children[index + 1]).Children[0];
    internal bool IsArranged(int index) => !_panel.Hidden.Contains(index);
    internal ContextMenu? OpenMenu { get; private set; }
    internal string TrailingText => _trailing.Text;

    public BreadcrumbBar()
    {
        Background = Theme.Brush("Bg0");
        BorderBrush = Theme.Brush("Line");
        BorderThickness = new Thickness(1);
        CornerRadius = Metrics.Now.RadiusField;
        Padding = new Thickness(5, 1, 5, 1);
        Cursor = Cursors.IBeam;
        AutomationProperties.SetName(this, "Address");
        AutomationProperties.SetHelpText(this, "Each part of the path goes to that folder. Ctrl+L or Alt+D types a path.");

        _overflow = MakeButton("…", "Show the folders that don't fit");
        _overflow.Click += (_, _) => ShowOverflow();
        _panel.Children.Add(_overflow);
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_trailing, Dock.Right);
        row.Children.Add(_trailing);
        row.Children.Add(_panel);
        Child = row;
        // empty space (not a part or ▸) switches to typing, as in File Explorer
        MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject d && VisualTree.FindAncestor<ButtonBase>(d) == null) { e.Handled = true; EditRequested?.Invoke(); }
        };
    }

    /// <summary>Shows <paramref name="crumbs"/> (root first), and an optional label after them (e.g. "Search results").</summary>
    public void Show(IReadOnlyList<Crumb> crumbs, string? trailing)
    {
        _crumbs = crumbs;
        while (_panel.Children.Count > 1) _panel.Children.RemoveAt(1);
        for (int i = 0; i < crumbs.Count; i++)
        {
            var crumb = crumbs[i];
            bool last = i == crumbs.Count - 1;
            var group = new DockPanel { LastChildFill = true };
            var chevron = MakeButton("", $"Folders in {crumb.Name}", glyph: true);
            chevron.Padding = new Thickness(3, 4, 3, 4);
            chevron.Visibility = crumb.CanList ? Visibility.Visible : Visibility.Collapsed;
            string? next = last ? null : crumbs[i + 1].Path;
            chevron.Click += (_, _) => OpenChildren(crumb, chevron, next);
            DockPanel.SetDock(chevron, Dock.Right);
            group.Children.Add(chevron);
            var segment = MakeButton(crumb.Name, crumb.Path == FolderView.ThisPC ? "This PC" : crumb.Path);
            if (last) ((TextBlock)segment.Content).FontWeight = FontWeights.SemiBold;
            else ((TextBlock)segment.Content).Foreground = Theme.Brush("Fg2");
            segment.Click += (_, _) => NavigateRequested?.Invoke(crumb.Path);
            group.Children.Add(segment);
            _panel.Children.Add(group);
        }
        _trailing.Text = trailing ?? "";
        _trailing.Visibility = string.IsNullOrEmpty(trailing) ? Visibility.Collapsed : Visibility.Visible;
        _trailing.Foreground = Theme.Brush("Fg2");
        _panel.InvalidateMeasure();
    }

    private static Button MakeButton(string text, string tip, bool glyph = false)
    {
        var label = new TextBlock
        {
            Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = Theme.Brush(glyph ? "Fg2" : "Fg1"),
        };
        if (glyph) { label.FontFamily = Theme.Icon("").FontFamily; label.FontSize = 9; }
        var b = new Button { Content = label, ToolTip = tip, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0), Focusable = true, Cursor = Cursors.Hand };
        AutomationProperties.SetName(b, glyph ? tip : text);
        if (!glyph) AutomationProperties.SetHelpText(b, "Go to " + tip);
        // the theme's buttons have no focus rectangle: show keyboard focus with the accent border
        b.GotKeyboardFocus += (_, _) => b.BorderBrush = Theme.Brush("Accent");
        b.LostKeyboardFocus += (_, _) => b.BorderBrush = Brushes.Transparent;
        return b;
    }

    private void OpenChildren(Crumb crumb, Button chevron, string? next) => ChildrenMenu(crumb, chevron, next).IsOpen = true;

    private ContextMenu ChildrenMenu(Crumb crumb, Button chevron, string? next)
    {
        var menu = NewMenu(chevron);
        FillMenu?.Invoke(crumb, menu, next);
        return menu;
    }

    /// <summary>Tests: the ▸ menu of part <paramref name="index"/>, filled but not opened (no popup on the desktop).</summary>
    internal ContextMenu ChildrenMenuForTest(int index) =>
        ChildrenMenu(_crumbs[index], ChevronButton(index), index + 1 < _crumbs.Count ? _crumbs[index + 1].Path : null);
    /// <summary>Tests: the "…" menu, filled but not opened.</summary>
    internal ContextMenu OverflowMenuForTest() { var m = NewMenu(_overflow); FillOverflow(m); return m; }
    /// <summary>Tests: what clicking a menu row does.</summary>
    internal static void ChooseForTest(ContextMenu menu, FolderEntry entry) =>
        menu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent, new MenuItem { DataContext = entry }));

    private ContextMenu NewMenu(UIElement target)
    {
        OpenMenu?.SetCurrentValue(ContextMenu.IsOpenProperty, false);
        var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Bottom, MaxHeight = 480 };
        // rows are data (FolderEntry), so a folder with thousands of subfolders only creates the rows on screen
        menu.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        ScrollViewer.SetCanContentScroll(menu, true);
        VirtualizingPanel.SetIsVirtualizing(menu, true);
        VirtualizingPanel.SetVirtualizationMode(menu, VirtualizationMode.Recycling);
        menu.ItemTemplate = EntryTemplate ??= MakeEntryTemplate();
        menu.ItemContainerStyle = EntryStyle ??= MakeEntryStyle();
        menu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is MenuItem { DataContext: FolderEntry { Path: { } path } }) { menu.IsOpen = false; NavigateRequested?.Invoke(path); }
        }));
        menu.Closed += (_, _) => { if (ReferenceEquals(OpenMenu, menu)) OpenMenu = null; };
        OpenMenu = menu;
        return menu;
    }

    private void ShowOverflow()
    {
        var menu = NewMenu(_overflow);
        FillOverflow(menu);
        menu.IsOpen = true;
    }
    // nearest parent first, as in File Explorer
    private void FillOverflow(ContextMenu menu) =>
        SetEntries(menu, _panel.Hidden.OrderByDescending(i => i).Select(i => new FolderEntry(_crumbs[i].Name, _crumbs[i].Path)).ToList());

    /// <summary>Replaces a menu's rows (on the UI thread).</summary>
    public static void SetEntries(ContextMenu menu, IReadOnlyList<FolderEntry> entries) => menu.ItemsSource = entries;

    private static DataTemplate? EntryTemplate;
    private static Style? EntryStyle;
    /// <summary>The look changed: the cached style is based on the old one.</summary>
    internal static void ForgetStyles() => EntryStyle = null;
    private static DataTemplate MakeEntryTemplate()
    {
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var glyph = new FrameworkElementFactory(typeof(TextBlock));
        glyph.SetValue(TextBlock.TextProperty, "");
        glyph.SetValue(TextBlock.FontFamilyProperty, Theme.Icon("").FontFamily);
        glyph.SetValue(TextBlock.FontSizeProperty, 13.0);
        glyph.SetResourceReference(TextBlock.ForegroundProperty, "Fg2Brush");
        glyph.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
        glyph.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        glyph.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(FolderEntry.IsChoice)) { Converter = new BooleanToVisibilityConverter() });
        row.AppendChild(glyph);
        var name = new FrameworkElementFactory(typeof(TextBlock)); // a TextBlock: names with "_" are shown as they are
        name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(FolderEntry.Name)));
        name.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        row.AppendChild(name);
        var t = new DataTemplate { VisualTree = row }; t.Seal(); return t;
    }
    private static Style MakeEntryStyle()
    {
        var style = new Style(typeof(MenuItem), Application.Current?.TryFindResource(typeof(MenuItem)) as Style);
        style.Setters.Add(new Setter(Control.FontWeightProperty, new System.Windows.Data.Binding(nameof(FolderEntry.Weight))));
        style.Setters.Add(new Setter(UIElement.IsEnabledProperty, new System.Windows.Data.Binding(nameof(FolderEntry.IsChoice))));
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, new System.Windows.Data.Binding(nameof(FolderEntry.Name))));
        style.Seal(); return style;
    }

    /// <summary>Lays out the parts in one row. When they don't fit, parts in the middle are left out first (then the
    /// first one, This PC), and "…" lists them; the current folder is always shown, shortened with an ellipsis if
    /// needed. Children: "…" first, then one group (part + ▸) per crumb. Nothing is re-measured per mouse move.</summary>
    private sealed class CrumbPanel : Panel
    {
        public List<int> Hidden { get; } = new();

        protected override Size MeasureOverride(Size available)
        {
            Hidden.Clear();
            int n = Children.Count - 1;
            double height = 0;
            var widths = new double[n];
            var inf = new Size(double.PositiveInfinity, available.Height);
            Children[0].Measure(inf);
            for (int i = 0; i < n; i++) { Children[i + 1].Measure(inf); widths[i] = Children[i + 1].DesiredSize.Width; height = Math.Max(height, Children[i + 1].DesiredSize.Height); }
            double overflow = Children[0].DesiredSize.Width;
            double Fixed() => Enumerable.Range(0, n - 1).Where(i => !Hidden.Contains(i)).Sum(i => widths[i]) + (Hidden.Count > 0 ? overflow : 0);
            double total = widths.Sum();
            if (n > 1 && total > available.Width)
            {
                // parts in the middle, left to right, then This PC; the drive/root and the current folder stay
                foreach (var i in Enumerable.Range(2, Math.Max(0, n - 3)).Append(0).Where(i => i < n - 1))
                {
                    if (Fixed() + widths[n - 1] <= available.Width) break;
                    Hidden.Add(i);
                }
                // still too wide: the current folder is shortened; only if it would get very short, the root goes too
                if (n > 2 && available.Width - Fixed() < Math.Min(widths[n - 1], 80) && !Hidden.Contains(1)) Hidden.Add(1);
                total = Fixed() + widths[n - 1];
            }
            if (n > 0 && total > available.Width) // the current folder alone is too wide: shorten it (ellipsis)
            {
                double rest = Math.Max(24, available.Width - (n > 1 ? Fixed() : 0));
                Children[n].Measure(new Size(rest, available.Height));
                total = (n > 1 ? Fixed() : 0) + Children[n].DesiredSize.Width;
            }
            height = Math.Max(height, Children[0].DesiredSize.Height);
            return new Size(Math.Min(total, double.IsInfinity(available.Width) ? total : available.Width), height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            double x = 0;
            int n = Children.Count - 1, first = Hidden.Count > 0 ? Hidden.Min() : -1;
            bool overflowPlaced = false;
            void Place(UIElement e, double w) { e.Arrange(new Rect(x, 0, w, final.Height)); x += w; }
            for (int i = 0; i < n; i++)
            {
                if (Hidden.Contains(i))
                {
                    // "…" stands where the first left-out part was
                    if (i == first) { Place(Children[0], Children[0].DesiredSize.Width); overflowPlaced = true; }
                    Children[i + 1].Arrange(new Rect(x, 0, 0, 0));
                    if (Children[i + 1].IsEnabled) Children[i + 1].IsEnabled = false; // not a Tab stop while left out
                    continue;
                }
                if (!Children[i + 1].IsEnabled) Children[i + 1].IsEnabled = true;
                double w = Children[i + 1].DesiredSize.Width;
                if (i == n - 1) w = Math.Max(0, Math.Min(w, final.Width - x)); // the current folder takes what is left
                Place(Children[i + 1], w);
            }
            if (!overflowPlaced) Children[0].Arrange(new Rect(0, 0, 0, 0));
            if (Children[0].IsEnabled != overflowPlaced) Children[0].IsEnabled = overflowPlaced;
            return final;
        }
    }
}
