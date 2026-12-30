using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core.Pdf;

namespace Fyltrix.UI;

/// <summary>A row of the list: a page's heading or a comment. One flat list, because WPF doesn't virtualize a grouped one reliably.</summary>
internal sealed class CommentRow
{
    public PdfComment? Comment { get; init; }
    public bool IsPage => Comment == null;
    public string Text { get; init; } = "";
    public string Count { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string Name { get; init; } = "";
    public FlowDirection Direction { get; init; }
}

/// <summary>
/// One PDF's comments in the sidebar of Compare: a line per comment, by page and position on it, with a search of its own. Choosing a
/// line shows the comment in the PDF. It belongs to a document, not to a side: selection, search and scroll position go along when the
/// documents change sides. What it shows was read by <see cref="PdfCommentsPanel"/>; searching reads nothing again.
/// </summary>
internal sealed class CompareCommentList : DockPanel
{
    private readonly PdfCommentsPanel _source;
    private readonly TextBox _search = new();
    private readonly TextBlock _hint = new(), _message = new(), _note = new();
    private readonly Button _clear;
    private readonly ListBox _list = new();
    private IReadOnlyList<PdfComment> _of = Array.Empty<PdfComment>(), _ordered = Array.Empty<PdfComment>();
    private List<CommentRow> _rows = new();
    private string? _path, _selected;
    private bool _quiet;

    internal PdfCommentsPanel Source => _source;
    /// <summary>The chosen comment, with its text, replies and commands.</summary>
    internal CompareCommentDetails Details { get; } = new();
    internal ListBox List => _list;
    internal TextBox Search => _search;
    internal string Message => _message.Text;
    internal IReadOnlyList<CommentRow> Rows => _rows;
    /// <summary>The comments that are listed, in their order: all, or what the search found.</summary>
    internal IReadOnlyList<PdfComment> Listed { get; private set; } = Array.Empty<PdfComment>();
    internal PdfComment? Selected => _selected == null ? null : _of.FirstOrDefault(c => c.Id == _selected);

    internal CompareCommentList(PdfCommentsPanel source)
    {
        _source = source;
        LastChildFill = true;

        // ---------- search ----------
        _search.Height = 32; _search.Background = Theme.Brush("Bg1"); _search.BorderBrush = Theme.Brush("Scroll"); _search.Padding = new Thickness(30, 0, 28, 0);
        _hint.Foreground = Theme.Brush("Fg3"); _hint.IsHitTestVisible = false; _hint.VerticalAlignment = VerticalAlignment.Center;
        _hint.Margin = new Thickness(34, 0, 28, 0); _hint.TextTrimming = TextTrimming.CharacterEllipsis;
        var glass = Theme.Icon(LocationIcons.Search, 13, "Fg2"); glass.Margin = new Thickness(11, 0, 0, 0); glass.HorizontalAlignment = HorizontalAlignment.Left; glass.IsHitTestVisible = false;
        _clear = Theme.SmallButton("\uE711", "", "Clear the search"); _clear.HorizontalAlignment = HorizontalAlignment.Right; _clear.VerticalAlignment = VerticalAlignment.Center;
        _clear.Padding = new Thickness(6, 4, 6, 4); _clear.Margin = new Thickness(0, 0, 3, 0); _clear.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(_clear, "Clear the search");
        _clear.Click += (_, _) => { _search.Text = ""; _search.Focus(); };
        var field = new Grid { Margin = new Thickness(12, 10, 12, 4), Children = { _search, glass, _hint, _clear } };
        SetDock(field, Dock.Top); Children.Add(field);
        _search.TextChanged += (_, _) =>
        {
            _hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _clear.Visibility = _search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            Fill(keepPlace: false);
        };
        _search.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Down or Key.Enter && Listed.Count > 0) { e.Handled = true; Choose(Selected is { } now && Listed.Contains(now) ? now : Listed[0]); FocusSelected(); }
        };

        // ---------- the chosen comment ----------
        SetDock(Details, Dock.Bottom); Children.Add(Details);
        Details.Jump.Click += (_, _) => { if (Selected is { } now) Choose(now); };
        Details.Previous.Click += (_, _) => Step(-1);
        Details.Next.Click += (_, _) => Step(1);
        SizeChanged += (_, _) => Details.MaxHeight = Math.Max(150, ActualHeight * 0.55);

        // ---------- what couldn't be read ----------
        _note.Foreground = Theme.Brush("Fg2"); _note.TextWrapping = TextWrapping.Wrap; _note.Margin = new Thickness(14, 4, 14, 8); _note.Visibility = Visibility.Collapsed;
        _note.TextSized(12);
        SetDock(_note, Dock.Bottom); Children.Add(_note);

        // ---------- list ----------
        _list.Background = Brushes.Transparent; _list.BorderThickness = new Thickness(0); _list.Padding = new Thickness(0);
        _list.Margin = new Thickness(6, 0, 4, 4); _list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
        ScrollViewer.SetCanContentScroll(_list, true);
        VirtualizingPanel.SetIsVirtualizing(_list, true);
        VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Item); // a position is a row: exact also for rows that were never made
        _list.ItemContainerStyle = RowStyle();
        _list.ItemTemplate = RowTemplate();
        _list.SelectionChanged += (_, _) => { if (!_quiet && _list.SelectedItem is CommentRow { Comment: { } comment }) Choose(comment); };
        // the chosen one once more: back to it after scrolling away
        _list.PreviewMouseLeftButtonDown += (_, e) => _again = (e.OriginalSource as DependencyObject) is { } hit && RowOf(hit) is { IsSelected: true } row ? row.DataContext as CommentRow : null;
        _list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (_again is { Comment: { } comment } && e.OriginalSource is DependencyObject hit && ReferenceEquals(RowOf(hit)?.DataContext, _again)) Choose(comment);
            _again = null;
        };
        _list.PreviewKeyDown += OnListKey;
        _message.Foreground = Theme.Brush("Fg2"); _message.TextWrapping = TextWrapping.Wrap; _message.TextAlignment = TextAlignment.Center; _message.Margin = new Thickness(20, 28, 20, 0);
        _message.VerticalAlignment = VerticalAlignment.Top;
        Children.Add(new Grid { Children = { _list, _message } });

        source.StateChanged += (_, _) => Take();
        source.CommentRequested += c => { if (_selected != c.Id) { _selected = c.Id; Mark(); } }; // chosen elsewhere
        Take();
    }

    private CommentRow? _again;
    private static ListBoxItem? RowOf(DependencyObject from) => from as ListBoxItem ?? VisualTree.FindAncestor<ListBoxItem>(from);

    // ------------------------------------------------------------------ content

    /// <summary>The document was read, read again, or replaced.</summary>
    private void Take()
    {
        var path = _source.DocumentPath;
        if (string.IsNullOrEmpty(path)) return; // the text diff: everything stays for coming back
        if (_path != null && !string.Equals(_path, path, StringComparison.OrdinalIgnoreCase))
        {
            // another document: nothing of the old one
            _selected = null; Details.Show(null); _of = _ordered = Array.Empty<PdfComment>(); _rows = new();
            _list.ItemsSource = null;
            _search.Text = "";
        }
        _path = path;
        _hint.Text = "Search in " + Path.GetFileName(path);
        AutomationProperties.SetName(_search, _hint.Text);
        AutomationProperties.SetName(_list, "Comments of " + Path.GetFileName(path));
        _search.IsEnabled = _source.Comments.Count > 0;
        if (_source.HasResult && !ReferenceEquals(_of, _source.Comments))
        {
            _of = _source.Comments;
            _ordered = InOrder(_of, _source.PageGeometry);
            Fill(keepPlace: true);
        }
        else Say();
    }

    /// <summary>By page, then from top to bottom and from left to right as the page is displayed. Without a position on the page, in the
    /// order of the file after the others: no place is guessed.</summary>
    internal static IReadOnlyList<PdfComment> InOrder(IReadOnlyList<PdfComment> comments, IReadOnlyList<PdfPageGeometry> pages) =>
        comments.Select((c, i) =>
        {
            (double Left, double Top, double Right, double Bottom)? at = c.Target is { } target && c.Page >= 1 && c.Page <= pages.Count ? PdfAnnotationGeometry.ToPageFraction(pages[c.Page - 1], target) : null;
            return (Comment: c, Index: i, Row: at is { } a ? Math.Round(a.Top * 250) : double.MaxValue, Column: at?.Left ?? 0);
        }).OrderBy(x => x.Comment.Page).ThenBy(x => x.Row).ThenBy(x => x.Column).ThenBy(x => x.Index).Select(x => x.Comment).ToList();

    /// <summary>Every word has to be in the comment, its replies, an author or the kind; "page 3" is that page. Accents and vowel signs count: without
    /// them, words of many languages would be mixed up.</summary>
    internal static bool Matches(PdfComment c, string[] words)
    {
        static bool In(string text, string word) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, word, CompareOptions.IgnoreCase) >= 0;
        for (int i = 0; i < words.Length; i++)
        {
            var w = words[i];
            if (i + 1 < words.Length && w.Equals("page", StringComparison.OrdinalIgnoreCase) && int.TryParse(words[i + 1], out int page) && page == c.Page) { i++; continue; }
            if (!(In(c.Text, w) || In(c.Author, w) || In(c.Type, w) || c.Replies.Any(r => In(r.Text, w) || In(r.Author, w)))) return false;
        }
        return true;
    }

    private void Fill(bool keepPlace)
    {
        int top = keepPlace && _rows.Count > 0 ? TopRow : -1;
        var words = _search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        Listed = words.Length == 0 ? _ordered : _ordered.Where(c => Matches(c, words)).ToList();
        var rows = new List<CommentRow>(Listed.Count + 8);
        foreach (var page in Listed.GroupBy(c => c.Page))
        {
            rows.Add(new CommentRow { Text = "Page " + page.Key, Count = page.Count().ToString(), Name = $"Page {page.Key}, {page.Count()} comment{(page.Count() == 1 ? "" : "s")}" });
            foreach (var c in page)
            {
                var line = OneLine(c.Text.Length > 0 ? c.Text : c.Replies.FirstOrDefault()?.Text ?? c.Type);
                rows.Add(new CommentRow
                {
                    Comment = c, Text = line, Direction = TextDirection.Of(line), Glyph = GlyphOf(c.Type), Count = c.Replies.Count == 0 ? "" : c.Replies.Count.ToString(),
                    Name = $"{c.Type}{(c.Author.Length > 0 ? " by " + c.Author : "")}: {line}{(c.Replies.Count == 0 ? "" : $", {c.Replies.Count} repl{(c.Replies.Count == 1 ? "y" : "ies")}")}",
                });
            }
        }
        _rows = rows;
        _quiet = true;
        _list.ItemsSource = rows;
        _quiet = false;
        Mark();
        if (top >= 0) ScrollTo(top);
        else if (_list.SelectedItem != null) _list.ScrollIntoView(_list.SelectedItem);
        else if (rows.Count > 0) ScrollTo(0);
        Say();
    }

    private void Say()
    {
        _message.Text = !_source.HasResult && _of.Count == 0 ? "Reading comments…" : _of.Count == 0 ? _source.Status : Listed.Count == 0 ? $"Nothing found for “{_search.Text.Trim()}”." : "";
        _message.Visibility = _message.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        bool partial = _source.Partial && _of.Count > 0;
        _note.Text = partial ? "Some annotations couldn't be read." : "";
        _note.Visibility = partial ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string OneLine(string text)
    {
        if (text.Length > 400) text = text[..(char.IsHighSurrogate(text[399]) ? 399 : 400)];
        return string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    internal static string GlyphOf(string type) => type switch
    {
        "Highlight" => "\uE7E6", "Underline" => "\uE8DC", "Strikeout" => "\uEDE0", "Sticky note" => "\uE70B", "Free text" => "\uE8D2",
        "Replace text" or "Caret" => "\uE70F", "Ink" => "\uED63", "Square" => "\uE739", "Circle" => "\uEA3A", "Line" => "\uE738",
        _ => "\uE8BD",
    };

    // ------------------------------------------------------------------ choosing

    /// <summary>Selects the comment and shows it in its PDF.</summary>
    /// <param name="inPlace">It was clicked in the PDF: the page stays where it is.</param>
    internal void Choose(PdfComment comment, bool inPlace = false)
    {
        _selected = comment.Id;
        Mark();
        _source.Request(comment, inPlace);
    }

    /// <summary>To the comment before or after, among those listed: all of the document, or what the search found.</summary>
    internal void Step(int by)
    {
        if (Listed.Count == 0) return;
        int now = Selected is { } s ? IndexOf(s) : -1;
        if (now < 0 && Selected is { } hidden) // the search doesn't list the chosen one: from its place in the document
        {
            var all = _ordered.ToList(); int at = all.IndexOf(hidden);
            var next = by > 0 ? Listed.FirstOrDefault(c => all.IndexOf(c) > at) : Listed.LastOrDefault(c => all.IndexOf(c) < at);
            Choose(next ?? (by > 0 ? Listed[^1] : Listed[0]));
            return;
        }
        Choose(Listed[Math.Clamp(now + by, 0, Listed.Count - 1)]);
    }

    /// <summary>Marks the chosen comment's line, without showing it in the PDF again.</summary>
    private void Mark()
    {
        _quiet = true;
        try
        {
            _list.SelectedItem = _selected == null ? null : _rows.FirstOrDefault(r => r.Comment?.Id == _selected);
            if (_list.SelectedItem != null && _list.IsVisible) _list.ScrollIntoView(_list.SelectedItem);
        }
        finally { _quiet = false; }
        var chosen = Selected;
        bool opens = chosen != null && Details.Visibility != Visibility.Visible;
        Details.Show(chosen);
        if (chosen != null) Details.ShowPosition(IndexOf(chosen), Listed.Count, _search.Text.Trim().Length > 0);
        if (opens) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => { if (_list.SelectedItem is { } row) _list.ScrollIntoView(row); }); // the list became lower
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if (Listed.Count == 0) return;
        int now = Selected is { } s ? IndexOf(s) : -1, page = Math.Max(1, (int)(Scroller()?.ViewportHeight ?? 10) - 1);
        int? to = e.Key switch
        {
            Key.Down => now + 1, Key.Up => now < 0 ? 0 : now - 1, Key.Home => 0, Key.End => Listed.Count - 1,
            Key.PageDown => now + page, Key.PageUp => now - page, Key.Enter or Key.Space => Math.Max(0, now), _ => null,
        };
        if (to == null || Keyboard.Modifiers != ModifierKeys.None) return;
        e.Handled = true;
        int index = Math.Clamp(to.Value, 0, Listed.Count - 1);
        if (index == now && e.Key is not (Key.Enter or Key.Space)) return;
        Choose(Listed[index]);
        FocusSelected();
    }

    private int IndexOf(PdfComment comment) { for (int i = 0; i < Listed.Count; i++) if (Listed[i].Id == comment.Id) return i; return -1; }

    private void FocusSelected()
    {
        if (_list.SelectedItem == null) return;
        _list.ScrollIntoView(_list.SelectedItem);
        _list.UpdateLayout();
        (_list.ItemContainerGenerator.ContainerFromItem(_list.SelectedItem) as ListBoxItem)?.Focus();
    }

    // ------------------------------------------------------------------ place

    private ScrollViewer? Scroller() => VisualTree.FindDescendant<ScrollViewer>(_list);
    /// <summary>The first row in view.</summary>
    internal int TopRow => Scroller() is { } s ? (int)s.VerticalOffset : 0;
    internal void ScrollTo(int row) { _list.UpdateLayout(); Scroller()?.ScrollToVerticalOffset(row); }

    // ------------------------------------------------------------------ look

    private static Style RowStyle()
    {
        var style = new Style(typeof(ListBoxItem));
        void Set(DependencyProperty p, object v) => style.Setters.Add(new Setter(p, v));
        Set(HeightProperty, 32d); Set(MarginProperty, new Thickness(0)); Set(Control.PaddingProperty, new Thickness(0)); Set(FocusVisualStyleProperty, null!); Set(CursorProperty, Cursors.Arrow);
        style.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding(nameof(CommentRow.Name))));
        style.Setters.Add(new Setter(ToolTipProperty, null));
        var template = new ControlTemplate(typeof(ListBoxItem));
        var frame = new FrameworkElementFactory(typeof(Border), "Row");
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); frame.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        frame.SetValue(Border.BorderThicknessProperty, new Thickness(1)); frame.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        var grid = new FrameworkElementFactory(typeof(Grid));
        var mark = new FrameworkElementFactory(typeof(Border), "Mark");
        mark.SetValue(WidthProperty, 3d); mark.SetValue(HeightProperty, 16d); mark.SetValue(Border.CornerRadiusProperty, new CornerRadius(1.5)); mark.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left);
        mark.SetResourceReference(Border.BackgroundProperty, "ReviewBrush"); mark.SetValue(VisibilityProperty, Visibility.Collapsed);
        grid.AppendChild(mark); grid.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        frame.AppendChild(grid); template.VisualTree = frame;
        Trigger On(DependencyProperty p, params Setter[] setters) { var t = new Trigger { Property = p, Value = true }; foreach (var s in setters) t.Setters.Add(s); return t; }
        template.Triggers.Add(On(IsMouseOverProperty, new Setter(Border.BackgroundProperty, new DynamicResourceExtension("HoverBrush"), "Row")));
        template.Triggers.Add(On(ListBoxItem.IsSelectedProperty, new Setter(Border.BackgroundProperty, new DynamicResourceExtension("ReviewRowBrush"), "Row"), new Setter(VisibilityProperty, Visibility.Visible, "Mark")));
        template.Triggers.Add(On(IsKeyboardFocusedProperty, new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Fg3Brush"), "Row")));
        // a page's heading is no choice
        var heading = new DataTrigger { Binding = new Binding(nameof(CommentRow.IsPage)), Value = true };
        heading.Setters.Add(new Setter(IsHitTestVisibleProperty, false)); heading.Setters.Add(new Setter(FocusableProperty, false)); heading.Setters.Add(new Setter(HeightProperty, 30d));
        template.Triggers.Add(heading);
        Set(Control.TemplateProperty, template);
        return style;
    }

    private static DataTemplate RowTemplate()
    {
        var page = new Binding(nameof(CommentRow.IsPage)) { Converter = new BoolToVisibility() };
        var comment = new Binding(nameof(CommentRow.IsPage)) { Converter = new BoolToVisibility { Invert = true } };
        FrameworkElementFactory Text(string path, string colour, double size, Thickness margin)
        {
            var t = new FrameworkElementFactory(typeof(TextBlock));
            t.SetBinding(TextBlock.TextProperty, new Binding(path) { Mode = BindingMode.OneTime });
            t.SetResourceReference(TextBlock.ForegroundProperty, colour + "Brush"); t.TextSized(size);
            t.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); t.SetValue(MarginProperty, margin);
            return t;
        }
        var root = new FrameworkElementFactory(typeof(Grid));

        var heading = new FrameworkElementFactory(typeof(StackPanel));
        heading.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); heading.SetBinding(VisibilityProperty, page);
        var number = Text(nameof(CommentRow.Text), "Fg1", 12, new Thickness(8, 4, 0, 0)); number.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        heading.AppendChild(number); heading.AppendChild(Text(nameof(CommentRow.Count), "Fg2", 12, new Thickness(9, 4, 0, 0)));

        var line = new FrameworkElementFactory(typeof(DockPanel));
        line.SetBinding(VisibilityProperty, comment);
        var icon = Text(nameof(CommentRow.Glyph), "Fg2", 13, new Thickness(0)); icon.SetValue(TextBlock.FontFamilyProperty, new FontFamily(Theme.IconFont));
        icon.SetValue(WidthProperty, 33d); icon.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center); icon.SetValue(DockPanel.DockProperty, Dock.Left);
        line.AppendChild(icon);
        var replies = new FrameworkElementFactory(typeof(StackPanel));
        replies.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); replies.SetValue(DockPanel.DockProperty, Dock.Right); replies.SetValue(MarginProperty, new Thickness(8, 0, 9, 0));
        var arrow = new FrameworkElementFactory(typeof(TextBlock)); arrow.SetValue(TextBlock.TextProperty, "\uE97A"); arrow.SetValue(TextBlock.FontFamilyProperty, new FontFamily(Theme.IconFont));
        arrow.SetValue(TextBlock.FontSizeProperty, 10d); arrow.SetResourceReference(TextBlock.ForegroundProperty, "Fg3Brush"); arrow.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        replies.AppendChild(arrow); replies.AppendChild(Text(nameof(CommentRow.Count), "Fg2", 12, new Thickness(4, 0, 0, 0)));
        var none = new Style(typeof(StackPanel)); none.Triggers.Add(new DataTrigger { Binding = new Binding(nameof(CommentRow.Count)), Value = "", Setters = { new Setter(VisibilityProperty, Visibility.Collapsed) } });
        replies.SetValue(StyleProperty, none);
        line.AppendChild(replies);
        var preview = Text(nameof(CommentRow.Text), "Fg1", 13, new Thickness(0, 0, 8, 0)); preview.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        preview.SetBinding(FlowDirectionProperty, new Binding(nameof(CommentRow.Direction)) { Mode = BindingMode.OneTime });
        line.AppendChild(preview);

        root.AppendChild(heading); root.AppendChild(line);
        return new DataTemplate { VisualTree = root };
    }
}

/// <summary>A name that is shortened in the middle: of a file name, the end tells files apart.</summary>
internal sealed class MiddleTrimmedText : FrameworkElement
{
    internal static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(nameof(Foreground), typeof(Brush), typeof(MiddleTrimmedText), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    private string _text = "";
    private bool _bold;
    internal string Text { get => _text; set { if (_text == value) return; _text = value; InvalidateMeasure(); InvalidateVisual(); } }
    internal bool Bold { get => _bold; set { if (_bold == value) return; _bold = value; InvalidateMeasure(); InvalidateVisual(); } }
    /// <summary>What is drawn.</summary>
    internal string Shown { get; private set; } = "";

    private FormattedText Format(string text) => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
        new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this), FontStyles.Normal, _bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
        System.Windows.Documents.TextElement.GetFontSize(this), Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    protected override Size MeasureOverride(Size room)
    {
        Shown = Shorten(_text, t => Format(t).WidthIncludingTrailingWhitespace, room.Width);
        var f = Format(Shown.Length == 0 ? " " : Shown);
        return new Size(Math.Min(Math.Ceiling(f.WidthIncludingTrailingWhitespace), room.Width), Math.Ceiling(f.Height));
    }

    protected override void OnRender(DrawingContext dc) => dc.DrawText(Format(Shown), new Point(0, Math.Max(0, (RenderSize.Height - Format(Shown).Height) / 2)));

    /// <summary>Whole characters only, also of scripts that need several code units for one.</summary>
    internal static string Shorten(string text, Func<string, double> width, double room)
    {
        if (double.IsInfinity(room) || width(text) <= room) return text;
        var parts = new List<string>(); for (var e = StringInfo.GetTextElementEnumerator(text); e.MoveNext();) parts.Add((string)e.Current);
        int low = 0, high = parts.Count - 1;
        string Of(int keep) { int end = (keep * 3 + 4) / 5; return string.Concat(parts.Take(keep - end)) + "…" + string.Concat(parts.Skip(parts.Count - end)); }
        while (low < high) { int mid = (low + high + 1) / 2; if (width(Of(mid)) <= room) low = mid; else high = mid - 1; }
        return Of(low);
    }
}
