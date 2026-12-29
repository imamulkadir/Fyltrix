using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Fyltrix.UI;

/// <summary>How the Settings tab is laid out: categories, search, and the bar with Save, Apply and Close.</summary>
public sealed partial class SettingsPage
{
    private readonly List<(string Name, TabItem Tab, StackPanel Panel)> _pages = new();
    private Action? _onShown;

    string ITabContent.TabTitle => "Settings";
    string ITabContent.TabTip => "Settings";
    (string Glyph, string Brush) ITabContent.TabIcon => ("\uE713", "Accent");
    bool ITabContent.CloseTab() => Close();
    void ITabContent.Shown()
    {
        Sync();
        _onShown?.Invoke();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (IsVisible && !IsKeyboardFocusWithin) (Tabs.SelectedItem as TabItem)?.Focus(); });
    }

    /// <summary>Finds settings by any word they show. The main window puts it in the row of the address bar.</summary>
    internal TextBox SearchBox { get; } = new() { ToolTip = "Find a setting (Ctrl+F). Esc clears.", VerticalContentAlignment = VerticalAlignment.Center };
    internal Grid SearchField { get; } = new();
    private readonly TextBlock _noMatch = new() { Foreground = Theme.Brush("Fg2"), Margin = new Thickness(20, 24, 20, 0), Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
    internal string? NoMatchText => _noMatch.Visibility == Visibility.Visible ? _noMatch.Text : null;

    internal void FocusSearch() { SearchBox.Focus(); SearchBox.SelectAll(); }

    private void BuildLayout(TextBlock problem)
    {
        _problem = problem;
        SetResourceReference(BackgroundProperty, "Bg1Brush");
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AutomationProperties.SetName(Tabs, "Settings categories");
        KeyboardNavigation.SetTabNavigation(Tabs, KeyboardNavigationMode.Local);
        Tabs.SetResourceReference(Control.TemplateProperty, "FlSettingsWide");
        Children.Add(Tabs);
        Children.Add(_noMatch);

        foreach (var (name, _, panel) in _pages)
        {
            foreach (var b in panel.Children.OfType<Button>()) b.Margin = new Thickness(0, b.Margin.Top, 0, Math.Max(b.Margin.Bottom, 6)); // in line with the text
            // lists and boxes have a fixed width; in a narrow window they give way
            var fields = Fields(panel).Where(f => f.Width > 0).ToList();
            panel.SizeChanged += (_, e) => { if (e.WidthChanged) foreach (var f in fields) f.MaxWidth = Math.Max(60, e.NewSize.Width); };
            if (name is "Context menu" or "Toolbar") continue; // they have a button of their own
            var reset = Dialogs.Button("Reset this category");
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            reset.Margin = new Thickness(0, 24, 0, 0);
            reset.ToolTip = "Shows the default settings of this category. They are kept when you press Apply or Save.";
            reset.Click += (_, _) => ResetPage(name);
            panel.Children.Add(reset);
        }

        // ---- what isn't applied yet, and the buttons
        var bar = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 8, 12, 8) };
        bar.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        SetRow(bar, 1);
        var line = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var save = Dialogs.Button("Save", primary: true);
        save.ToolTip = "Apply the changes and close Settings";
        save.Click += (_, _) => { if (TrySave()) Close(); };
        ApplyButton.ToolTip = "Apply the changes and keep Settings open";
        ApplyButton.Click += (_, _) => TrySave();
        var close = Dialogs.Button("Close");
        close.Click += (_, _) => Close();
        foreach (var b in new[] { save, ApplyButton, close }) buttons.Children.Add(b);
        DockPanel.SetDock(buttons, Dock.Right);
        line.Children.Add(buttons);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        _changesText.Margin = new Thickness(0, 0, 8, 0);
        problem.Margin = new Thickness(0, 0, 8, 0);
        text.Children.Add(problem);
        text.Children.Add(_changesText);
        line.Children.Add(text);
        bar.Child = line;
        Children.Add(bar);

        SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool narrow = e.NewSize.Width < 560;
            Tabs.SetResourceReference(Control.TemplateProperty, narrow ? "FlSettingsNarrow" : "FlSettingsWide");
            DockPanel.SetDock(buttons, narrow ? Dock.Bottom : Dock.Right);
            foreach (Button b in buttons.Children) { b.MinWidth = narrow ? 60 : 88; b.Padding = narrow ? new Thickness(8, 6, 8, 6) : new Thickness(14, 6, 14, 6); }
        };

        // ---- search
        var hint = new TextBlock { Text = "Search settings", Foreground = Theme.Brush("Fg3"), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        AutomationProperties.SetName(SearchBox, "Search settings");
        SearchBox.Padding = new Thickness(8, 0, 8, 0);
        SearchField.Children.Add(SearchBox);
        SearchField.Children.Add(hint);
        SearchBox.TextChanged += (_, _) => { hint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Search(SearchBox.Text); };
        SearchBox.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && SearchBox.Text.Length > 0) { SearchBox.Text = ""; e.Handled = true; }
            else if (e.Key is Key.Down or Key.Enter) { (Tabs.SelectedItem as TabItem)?.Focus(); e.Handled = true; }
        };
    }

    private static IEnumerable<FrameworkElement> Fields(DependencyObject o) => LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>()
        .SelectMany(c => c is ComboBox or TextBox ? new[] { (FrameworkElement)c } : Fields(c));

    // ------------------------------------------------------------------ search

    /// <summary>What the search has hidden, to show again.</summary>
    private readonly List<UIElement> _hidden = new();

    /// <summary>Leaves the categories and rows that show all the words; a matching heading keeps its section, a matching name its category.</summary>
    internal void Search(string query)
    {
        foreach (var e in _hidden) e.Visibility = Visibility.Visible;
        _hidden.Clear();
        _noMatch.Visibility = Visibility.Collapsed;
        Tabs.Visibility = Visibility.Visible;
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return;
        bool Has(string text) => words.All(w => text.Contains(w, StringComparison.CurrentCultureIgnoreCase));
        void Hide(UIElement e) { if (e.Visibility != Visibility.Visible || ReferenceEquals(e, UpdateProgress) || ReferenceEquals(e, UpdateNotes.Parent)) return; e.Visibility = Visibility.Collapsed; _hidden.Add(e); }

        TabItem? first = null;
        foreach (var (name, tab, panel) in _pages)
        {
            bool all = Has(name), any = all;
            if (!all)
            {
                UIElement? heading = null;
                bool section = false, inSection = false;
                void EndSection() { if (heading != null && !inSection && !section) Hide(heading); }
                foreach (UIElement row in panel.Children)
                {
                    if (row is TextBlock { FontWeight: var weight } title && weight == FontWeights.SemiBold)
                    {
                        EndSection();
                        (heading, section, inSection) = (row, Has(title.Text), false);
                        any |= section;
                        continue;
                    }
                    if (section) continue;
                    if (!Has(Words(row))) { Hide(row); continue; }
                    any = inSection = true;
                    // of a block of ticks only the matching ones
                    if (row is WrapPanel ticks && ticks.Children.OfType<CheckBox>().ToList() is { Count: > 0 } boxes && boxes.Any(b => Has(Words(b))))
                        foreach (var b in boxes.Where(b => !Has(Words(b)))) Hide(b);
                }
                EndSection();
            }
            if (any) first ??= tab; else Hide(tab);
        }
        if (first == null)
        {
            Tabs.Visibility = Visibility.Hidden;
            _noMatch.Text = $"No setting matches '{query.Trim()}'.";
            _noMatch.Visibility = Visibility.Visible;
        }
        else if (Tabs.SelectedItem is not TabItem { Visibility: Visibility.Visible }) Tabs.SelectedItem = first;
    }

    /// <summary>All text in a row: labels, ticks, and the choices of a list.</summary>
    private static string Words(object? o) => o switch
    {
        null => "",
        string s => s,
        TextBlock t => t.Text,
        TextBox or Image => "",
        ChoiceCard card => card.Label,
        ItemsControl list => string.Join(" ", list.Items.Cast<object>().Select(Words)),
        ContentControl c => Words(c.Content),
        Decorator d => Words(d.Child),
        Panel p => string.Join(" ", p.Children.Cast<object>().Select(Words)),
        _ => "",
    };
}
