using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Fyltrix.Core.Pdf;

namespace Fyltrix.UI;

/// <summary>The chosen comment below the list in Compare's sidebar: who and when, the whole text and its replies as selectable text,
/// and what can be done with it. Comment text is only ever text: no markup, links or actions.</summary>
internal sealed class CompareCommentDetails : Border
{
    private readonly TextBlock _author = new(), _date = new(), _position = new(), _note = new(), _copied;
    private readonly StackPanel _body = new();
    private readonly Action? Fit;
    private readonly ScrollViewer _scroll;
    private readonly DispatcherTimer _copiedTimer = new() { Interval = TimeSpan.FromSeconds(1.6) };
    internal Button Jump { get; }
    internal Button Copy { get; }
    internal Button Previous { get; }
    internal Button Next { get; }
    internal PdfComment? Comment { get; private set; }
    internal string Position => _position.Text;
    internal string Note => _note.Text;
    /// <summary>The comment's and its replies' texts, as they are shown.</summary>
    internal IReadOnlyList<TextBox> Texts { get; private set; } = Array.Empty<TextBox>();
    /// <summary>Puts text on the clipboard; tests replace it.</summary>
    internal static Action<string> PutOnClipboard = text => Clipboard.SetText(text, TextDataFormat.UnicodeText);

    internal CompareCommentDetails()
    {
        Background = Theme.Brush("SideDetails"); BorderBrush = Theme.Brush("Line"); BorderThickness = new Thickness(0, 1, 0, 0);
        Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(this, "Chosen comment");

        _author.FontWeight = FontWeights.SemiBold; _author.Foreground = Theme.Brush("Fg1"); _author.TextTrimming = TextTrimming.CharacterEllipsis; _author.VerticalAlignment = VerticalAlignment.Center; _author.TextSized(13);
        _date.Foreground = Theme.Brush("Fg2"); _date.Margin = new Thickness(9, 0, 8, 0); _date.VerticalAlignment = VerticalAlignment.Center; _date.TextSized(12);
        _position.Foreground = Theme.Brush("Fg2"); _position.Margin = new Thickness(0, 0, 6, 0); _position.VerticalAlignment = VerticalAlignment.Center; _position.TextSized(12);
        Button Step(string glyph, string tip) { var b = Theme.SmallButton(glyph, "", tip); b.Focusable = true; b.Padding = new Thickness(7, 5, 7, 5); b.Margin = new Thickness(0); AutomationProperties.SetName(b, tip); return b; }
        Previous = Step("\uE70E", "Previous comment"); Next = Step("\uE70D", "Next comment");
        var steps = new StackPanel { Orientation = Orientation.Horizontal, Children = { _position, Previous, Next } };
        var head = new DockPanel { Margin = new Thickness(14, 8, 8, 0), LastChildFill = true };
        DockPanel.SetDock(steps, Dock.Right); head.Children.Add(steps);
        var who = new Grid(); who.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); who.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); who.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_date, 1); who.Children.Add(_author); who.Children.Add(_date);
        head.Children.Add(who);
        head.SizeChanged += (_, _) => FitHead();
        steps.SizeChanged += (_, _) => FitHead();
        Fit = FitHead;
        void FitHead() // the name gives way first, then the date
        {
            double room = Math.Max(0, head.ActualWidth - steps.ActualWidth), date = 0;
            if (_date.Text.Length > 0)
            {
                _date.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                bool fits = room >= _date.DesiredSize.Width + 48;
                _date.Visibility = fits ? Visibility.Visible : Visibility.Collapsed;
                if (fits) date = _date.DesiredSize.Width;
            }
            _author.MaxWidth = Math.Max(30, room - date);
        }

        _note.Foreground = Theme.Brush("Fg2"); _note.TextWrapping = TextWrapping.Wrap; _note.Margin = new Thickness(14, 4, 14, 0); _note.TextSized(11.5);

        Jump = new Button { Padding = new Thickness(10, 0, 11, 0), Height = 30, Focusable = true, ToolTip = "Go back to this comment in the PDF" };
        Copy = new Button { Padding = new Thickness(10, 0, 11, 0), Height = 30, Focusable = true, Margin = new Thickness(6, 0, 0, 0), ToolTip = "Copy the whole text of this comment", BorderBrush = Theme.Brush("Line"), Background = Theme.Brush("Line") };
        TextBlock Label(Button b, string glyph, string text, string colour)
        {
            var icon = Theme.Icon(glyph, 14, colour); var label = new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.Brush(colour) };
            label.TextSized(13);
            b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, label } };
            AutomationProperties.SetName(b, text);
            return label;
        }
        var jump = Label(Jump, "\uE1D2", "Jump to annotation", "OnReview"); jump.FontWeight = FontWeights.SemiBold;
        SizeChanged += (_, _) => jump.Text = ActualWidth is > 0 and < 290 ? "Jump" : "Jump to annotation";
        _copied = Label(Copy, "\uE8C8", "Copy", "Fg1");
        foreach (var b in new[] { Previous, Next, Jump, Copy }) CompareWindow.Reachable(b);
        PaintJump();
        var buttons = new WrapPanel { Margin = new Thickness(14, 8, 14, 12), Children = { Jump, Copy } };
        Copy.Click += (_, _) => CopyText();
        _copiedTimer.Tick += (_, _) => { _copiedTimer.Stop(); _copied.Text = "Copy"; };

        _body.Margin = new Thickness(14, 8, 10, 0);
        _scroll = new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        // the text gives way when there is little room, never the buttons
        var layout = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(_note, Dock.Top); DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(head); layout.Children.Add(_note); layout.Children.Add(buttons); layout.Children.Add(_scroll);
        Child = layout;
    }

    internal void PaintJump() => Jump.Background = Jump.BorderBrush = Theme.Brush("Review");

    internal void Show(PdfComment? comment)
    {
        Visibility = comment == null ? Visibility.Collapsed : Visibility.Visible;
        if (ReferenceEquals(Comment, comment)) return; // what is selected in the text stays
        Comment = comment;
        SetNote("");
        _body.Children.Clear();
        Texts = Array.Empty<TextBox>();
        if (comment == null) return;
        _author.Text = comment.Author.Length > 0 ? comment.Author : comment.Type;
        ShowDate(_date, comment, year: true); Fit?.Invoke();
        _author.ToolTip = $"{comment.Type}, page {comment.Page}{(comment.Author.Length > 0 ? ", by " + comment.Author : "")}";
        var texts = new List<TextBox>();
        if (comment.Text.Length > 0) { var text = PlainText(comment.Text, 14, "Comment"); texts.Add(text); _body.Children.Add(text); }
        foreach (var reply in comment.Replies)
        {
            var who = new TextBlock { Text = reply.Author, FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush("Fg1"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 9, 0) }.TextSized(12);
            var when = new TextBlock { Foreground = Theme.Brush("Fg2") }.TextSized(12); ShowDate(when, reply, year: (reply.Modified ?? reply.Created)?.Year != (comment.Modified ?? comment.Created)?.Year);
            if (reply.Author.Length == 0) who.Visibility = Visibility.Collapsed;
            var head = new DockPanel { LastChildFill = false, Children = { who, when } };
            if (reply.Author.Length == 0 && when.Text.Length == 0) head.Visibility = Visibility.Collapsed;
            var text = PlainText(reply.Text, 13, reply.Author.Length > 0 ? "Reply by " + reply.Author : "Reply"); text.Foreground = Theme.Brush("FgCell"); text.Margin = new Thickness(0, 2, 0, 0);
            texts.Add(text);
            _body.Children.Add(new Border { BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(11, 1, 0, 1), Margin = new Thickness(0, _body.Children.Count == 0 ? 0 : 11, 0, 0),
                Child = new StackPanel { Children = { head, text } } });
        }
        Texts = texts;
        _scroll.ScrollToTop();
        _copiedTimer.Stop(); _copied.Text = "Copy";
        Copy.IsEnabled = comment.Text.Length > 0;
    }

    private static void ShowDate(TextBlock into, PdfComment comment, bool year)
    {
        var when = comment.Modified ?? comment.Created;
        into.Text = when?.ToString(year ? "d MMM yyyy" : "d MMM", CultureInfo.CurrentCulture) ?? "";
        into.ToolTip = when?.ToString("f", CultureInfo.CurrentCulture);
        into.Visibility = into.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <param name="index">The place of the comment among those listed, or -1 when the search doesn't list it.</param>
    internal void ShowPosition(int index, int count, bool searching)
    {
        _position.Text = index < 0 ? $"{count} found" : searching ? $"{index + 1} of {count} found" : $"{index + 1} of {count}";
        Previous.IsEnabled = count > 0 && index != 0;
        Next.IsEnabled = count > 0 && index != count - 1;
    }

    /// <summary>How exactly the PDF could be moved to the comment; empty when exactly, or not said yet.</summary>
    internal void SetNote(string note) { _note.Text = note; _note.Visibility = note.Length == 0 ? Visibility.Collapsed : Visibility.Visible; }

    private void CopyText()
    {
        if (Comment is not { Text.Length: > 0 } comment) return;
        try { PutOnClipboard(comment.Text); _copied.Text = "Copied"; }
        catch (System.Runtime.InteropServices.ExternalException) { _copied.Text = "Clipboard is busy"; }
        _copiedTimer.Stop(); _copiedTimer.Start();
    }

    private static ControlTemplate? _plain;

    /// <summary>Looks like ordinary text, but can be selected with mouse and keyboard; Ctrl+C, Ctrl+A and the text menu are the text box's own.</summary>
    private static TextBox PlainText(string text, double size, string name)
    {
        if (_plain == null)
        {
            var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            host.SetValue(FocusableProperty, false); host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden); host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
            host.SetValue(MarginProperty, new Thickness(-2, 0, -2, 0));
            _plain = new ControlTemplate(typeof(TextBox)) { VisualTree = host };
        }
        var box = new TextBox
        {
            Text = text, IsReadOnly = true, IsReadOnlyCaretVisible = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, BorderThickness = new Thickness(0), Padding = new Thickness(0),
            Background = Brushes.Transparent, Foreground = Theme.Brush("Fg1"), Template = _plain, FlowDirection = TextDirection.Of(text), SelectionBrush = Theme.Brush("TextSelection"), SelectionOpacity = 0.55, IsUndoEnabled = false,
        };
        box.TextSized(size);
        TextBlock.SetLineHeight(box, Metrics.Now.Scaled(size) * 1.5); // at least: scripts that need more get it
        AutomationProperties.SetName(box, name);
        return box;
    }
}
