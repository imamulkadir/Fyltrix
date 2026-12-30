using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>
/// The search box: one rounded field holding the icon, the text, a clear/stop button and the scope switch.
/// Typing always filters the current folder instantly. With the scope "This folder and subfolders" (default),
/// Enter searches every subfolder (Ctrl+Enter: in a new tab); with "This folder only", Enter just keeps the filter.
/// </summary>
public sealed partial class MainWindow
{
    private bool SearchesSubfolders => Settings.SearchScope != SearchScope.CurrentFolder;

    private void BuildSearchBox(FolderBar bar, int side)
    {
        // the text box itself has no border or background: the surrounding Border is the visible field,
        // so the icon and the text sit together with even spacing at every DPI
        var plain = new ControlTemplate(typeof(TextBox));
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        host.SetValue(ScrollViewer.FocusableProperty, false);
        host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        plain.VisualTree = host;
        bar.Search.Template = plain;
        bar.Search.Background = System.Windows.Media.Brushes.Transparent;
        bar.Search.BorderThickness = new Thickness(0);
        bar.Search.Padding = new Thickness(0);
        bar.Search.VerticalContentAlignment = VerticalAlignment.Center;
        bar.Search.Margin = new Thickness(6, 0, 2, 0);
        AutomationPropertiesName(bar.Search, "Search");
        bar.Search.TextChanged += (_, _) => OnSearchTextChanged(bar);
        bar.Search.PreviewKeyDown += OnSearchKey;

        var icon = Theme.Icon("", 13, "Fg3");
        icon.Margin = new Thickness(10, 0, 0, 0);
        icon.IsHitTestVisible = false;

        bar.SearchHint.Foreground = Theme.Brush("Fg3");
        bar.SearchHint.IsHitTestVisible = false;
        bar.SearchHint.VerticalAlignment = VerticalAlignment.Center;
        bar.SearchHint.Margin = new Thickness(8, 0, 2, 0); // 2 px more than the text box: matches where typed text starts
        bar.SearchHint.TextTrimming = TextTrimming.CharacterEllipsis;

        bar.SearchClear = SearchBoxButton("", "Clear search (Esc)");
        bar.SearchClear.Visibility = Visibility.Collapsed;
        bar.SearchClear.Click += (_, _) =>
        {
            FocusSide(side);
            if (View is { IsSearching: true }) { View.CancelSearch(); SetStatus("Search stopped."); UpdateSearchChrome(); return; }
            ClearSearch();
        };

        bar.SearchScope = SearchBoxButton("", "Where to search");
        bar.SearchScope.Padding = new Thickness(8, 0, 11, 0);
        if (bar.SearchScope.Content is StackPanel sp)
            sp.Children.Add(new TextBlock { Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.Brush("Fg2") }.TextSized(12));
        bar.SearchScope.Click += (_, _) => { FocusSide(side); ShowSearchScopeMenu(); };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(icon);
        Grid.SetColumn(bar.Search, 1);
        Grid.SetColumn(bar.SearchHint, 1);
        Grid.SetColumn(bar.SearchClear, 2);
        Grid.SetColumn(bar.SearchScope, 3);
        grid.Children.Add(bar.Search);
        grid.Children.Add(bar.SearchHint);
        grid.Children.Add(bar.SearchClear);
        grid.Children.Add(new Border { Width = 1, Margin = new Thickness(0, 6, 0, 6), Background = Theme.Brush("Line"), HorizontalAlignment = HorizontalAlignment.Left });
        Grid.SetColumn(grid.Children[^1], 3);
        grid.Children.Add(bar.SearchScope);

        bar.SearchBox = new Border
        {
            Width = 330, Margin = new Thickness(8, 6, Metrics.Now.BarInset, 6), CornerRadius = Metrics.Now.RadiusField, BorderThickness = new Thickness(1),
            Background = Theme.Brush("Bg0"), BorderBrush = Theme.Brush("Line"), Child = grid, Cursor = Cursors.IBeam,
        };
        Sized(() => bar.SearchBox.MinHeight = Metrics.Now.FieldHeight);
        // clicking anywhere in the field (padding, icon) puts the caret in the text box
        bar.SearchBox.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is not TextBox) { bar.Search.Focus(); e.Handled = true; } };
        bar.SearchBox.IsKeyboardFocusWithinChanged += (_, _) => bar.SearchBox.BorderBrush = Theme.Brush(bar.SearchBox.IsKeyboardFocusWithin ? "Accent" : "Line");
        UpdateSearchChrome(bar, null);
    }

    private static void AutomationPropertiesName(DependencyObject d, string name) => System.Windows.Automation.AutomationProperties.SetName(d, name);

    private static Button SearchBoxButton(string glyph, string tip)
    {
        var b = Theme.SmallButton(glyph, "", tip);
        b.Background = System.Windows.Media.Brushes.Transparent;
        b.BorderThickness = new Thickness(0);
        b.Margin = new Thickness(0);
        b.Padding = new Thickness(7, 0, 7, 0);
        b.Cursor = Cursors.Arrow;
        b.VerticalAlignment = VerticalAlignment.Stretch;
        if (b.Content is StackPanel p && p.Children[0] is TextBlock t) { t.FontSize = 11; t.Foreground = Theme.Brush("Fg2"); }
        return b;
    }

    private void ShowSearchScopeMenu()
    {
        var menu = new ContextMenu { PlacementTarget = Bar.SearchScope, Placement = PlacementMode.Bottom };
        MenuItem Option(string text, SearchScope scope, string tip)
        {
            var mi = Theme.MenuItem(text, Settings.SearchScope == scope ? "" : null, () =>
            {
                Settings.SearchScope = scope;
                UpdateSearchChrome();
                SetStatus(scope == SearchScope.CurrentFolder ? "Search: this folder only (filters as you type)." : "Search: this folder and all subfolders (press Enter).");
                _search.Focus();
            });
            mi.ToolTip = tip;
            return mi;
        }
        menu.Items.Add(Option("This folder and subfolders", SearchScope.Subfolders, "Typing filters this folder at once; Enter searches every subfolder too. Ctrl+Enter opens the results in a new tab."));
        menu.Items.Add(Option("This folder only", SearchScope.CurrentFolder, "Typing filters the items in this folder. Nothing below it is searched."));
        menu.Items.Add(new Separator());
        menu.Items.Add(Theme.MenuItem("Advanced search…", "", AdvancedSearch, Keys("Advanced search…"), CurrentFolder != null));
        menu.IsOpen = true;
    }

    /// <summary>Hint text, scope label and the clear/stop button follow the scope, the text and whether a search is running.</summary>
    private void UpdateSearchChrome()
    {
        foreach (var (bar, view) in ShownBars) UpdateSearchChrome(bar, view);
    }

    private static TextBlock? ScopeLabel(FolderBar bar) => (bar.SearchScope.Content as StackPanel)?.Children.OfType<TextBlock>().Skip(1).FirstOrDefault();

    private void UpdateSearchChrome(FolderBar bar, FolderView? view)
    {
        bool sub = SearchesSubfolders;
        if (ScopeLabel(bar) is { } label) label.Text = sub ? "Subfolders" : "This folder";
        bar.SearchScope.ToolTip = sub ? "Searching this folder and its subfolders (Enter). Click to change." : "Searching this folder only. Click to change.";
        bar.Search.ToolTip = sub
            ? "Type to filter this folder; press Enter to search all subfolders too (wildcards * ? allowed). Ctrl+Enter: results in a new tab. Esc clears."
            : "Type to filter this folder. Esc clears.";

        bool searching = view is { IsSearching: true };
        bar.SearchClear.Visibility = bar.Search.Text.Length > 0 || view is { IsSearchResults: true } ? Visibility.Visible : Visibility.Collapsed;
        if (bar.SearchClear.Content is StackPanel cp && cp.Children[0] is TextBlock glyph) glyph.Text = searching ? "" : "";
        bar.SearchClear.ToolTip = searching ? "Stop searching" : "Clear search (Esc)";

        if (bar.Search.Text.Length > 0) { bar.SearchHint.Text = ""; return; }
        var name = view == null || view.IsThisPC ? null : view.IsSearchResults ? Path.GetFileName(view.CurrentPath.TrimEnd('\\')) : view.Title;
        if (string.IsNullOrEmpty(name)) name = view?.CurrentPath;
        bar.SearchHint.Text = name == null ? "Search" : sub && view is not { IsWeb: true } ? $"Search {name} and subfolders" : $"Filter {name}";
    }

    // ---- for tests: what typing + Enter / clicking does ----
    internal FrameworkElement SearchBoxElement => Bar.SearchBox;
    internal string SearchHintText => Bar.SearchHint.Text;
    internal string SearchScopeLabel => (Bar.SearchScope.Content as StackPanel)?.Children.OfType<TextBlock>().LastOrDefault()?.Text ?? "";
    internal void TypeSearch(string text) => _search.Text = text;
    internal void PressEnterInSearch(bool ctrl = false) => RunSearch(ctrl);
    internal void ClickSearchClearOrStop() => Bar.SearchClear.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    internal bool SearchStopVisible => Bar.SearchClear.IsVisible && Equals(Bar.SearchClear.ToolTip, "Stop searching");

    private void RunSearch(bool newTab)
    {
        if (View == null) return;
        var query = _search.Text.Trim();
        if (query.Length == 0) return;
        _filterTimer.Stop();
        if (!SearchesSubfolders) { View.SetFilter(query); return; }
        if (View.IsThisPC || View.IsArchive || View.IsWeb) { View.StartSearch(query); return; } // explains why it can't
        var root = View.CurrentPath;
        if (newTab)
        {
            _suppressSearchEvents = true;
            View.SetFilter("");
            _search.Text = "";
            _suppressSearchEvents = false;
            AddTab(root, activate: true);
        }
        View!.SetFilter("");
        View.StartSearch(query);
        _suppressSearchEvents = true;
        _search.Text = query;
        _suppressSearchEvents = false;
        UpdateSearchChrome();
    }

    private void ClearSearch()
    {
        if (View == null) return;
        _suppressSearchEvents = true;
        _search.Text = "";
        _suppressSearchEvents = false;
        View.SetFilter("");
        View.EndSearch();
        View.FocusList();
        UpdateSearchChrome();
    }
}
