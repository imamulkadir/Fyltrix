using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core.Pdf;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The chosen comment in Compare's sidebar. The clipboard is replaced: the user's is never touched.</summary>
[Collection("UI")]
public class CompareCommentDetailsTests
{
    private static PdfComment Reply(string author, string text, DateTime? when = null) => new(1, "Reply", author, text, when);
    private static readonly PdfComment Full = new(1, "Highlight", "Claire Dubois", "This is the strongest line in the project, and it is buried in the third bullet. Move it to the top.\n\nSecond paragraph.", new DateTime(2026, 12, 16, 9, 30, 0))
    {
        Id = "full", Replies = new[] { Reply("Lena Holm", "Agreed. I'll add that figure.", new DateTime(2026, 12, 16)), Reply("Jonas Weber", "Passt. Bitte bei „2,4 s“ die Messmethode angeben.", new DateTime(2027, 1, 2)) },
    };

    private static void With(Action<CompareCommentDetails, Window> check, double height = 420) => Sta.Run(() =>
    {
        var details = new CompareCommentDetails();
        var w = new Window { Width = 360, Height = height, Content = new DockPanel { LastChildFill = false, Children = { details } } };
        DockPanel.SetDock(details, Dock.Bottom);
        Sta.ShowOffscreen(w);
        try { check(details, w); } finally { w.Close(); }
    });

    private static List<string> Lines(DependencyObject o) => VisualTree.FindDescendants<TextBlock>(o).Where(t => t.IsVisible && t.Text.Length > 0).Select(t => t.Text).ToList();
    private static void Click(Button b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Sta.DoEvents(30); }

    [Fact]
    public void Author_date_text_and_replies_are_shown_and_missing_ones_leave_no_gap() => With((d, w) =>
    {
        Assert.False(d.IsVisible);                                       // nothing chosen
        d.Show(Full); Sta.DoEvents(30);
        var lines = Lines(d);
        var date = System.Globalization.CultureInfo.CurrentCulture;
        foreach (var expected in new[] { "Claire Dubois", Full.Modified!.Value.ToString("d MMM yyyy", date), "Lena Holm", Full.Replies[0].Modified!.Value.ToString("d MMM", date), Full.Replies[1].Modified!.Value.ToString("d MMM yyyy", date) }) Assert.Contains(expected, lines);
        Assert.Equal(new[] { Full.Text, Full.Replies[0].Text, Full.Replies[1].Text }, d.Texts.Select(t => t.Text));
        Sta.Render(w, "details-full");

        d.Show(new PdfComment(3, "Underline", "", "Only text", null) { Id = "bare" }); Sta.DoEvents(30);
        lines = Lines(d);
        Assert.Contains("Underline", lines);                             // instead of an author
        Assert.Equal(new[] { "Underline", "Jump to annotation", "Copy" }, lines.Where(l => l.Any(char.IsLetter)));
        d.Show(new PdfComment(3, "Highlight", "A", "", null) { Id = "silent", Replies = new[] { Reply("", "an answer") } }); Sta.DoEvents(30);
        Assert.Equal("an answer", Assert.Single(d.Texts).Text);
        Assert.False(d.Copy.IsEnabled);                                  // no text of its own
        d.Show(null);
        Assert.False(d.IsVisible);
    });

    [Fact]
    public void Text_is_selected_and_copied_as_text_and_Copy_takes_the_whole_comment() => With((d, w) =>
    {
        var clipboard = new List<string>(); var saved = CompareCommentDetails.PutOnClipboard;
        try
        {
            CompareCommentDetails.PutOnClipboard = clipboard.Add;
            d.Show(Full); Sta.DoEvents(30);
            Assert.All(d.Texts, t => { Assert.True(t.IsReadOnly && t.Focusable && t.TextWrapping == TextWrapping.Wrap); Assert.Null(t.ContextMenu); }); // the text menu is Fyltrix's for every text box
            var text = d.Texts[0];
            text.Select(12, 9);
            Assert.Equal("strongest", text.SelectedText);
            Assert.True(ApplicationCommands.Copy.CanExecute(null, text));   // Ctrl+C: what is selected
            Assert.False(ApplicationCommands.Cut.CanExecute(null, text));
            Assert.False(ApplicationCommands.Copy.CanExecute(null, d.Texts[1]));
            ApplicationCommands.SelectAll.Execute(null, d.Texts[1]);
            Assert.Equal(Full.Replies[0].Text, d.Texts[1].SelectedText);
            d.Show(Full);                                                // chosen again: the selection stays
            Assert.Equal("strongest", text.SelectedText);

            Click(d.Copy);
            Assert.Equal(new[] { Full.Text }, clipboard);                // everything, line breaks as they are
            Assert.Contains("Copied", Lines(d.Copy));
            Sta.WaitUntil(() => Lines(d.Copy).Contains("Copy"), "back to Copy", 5000);
            CompareCommentDetails.PutOnClipboard = _ => throw new System.Runtime.InteropServices.COMException("busy");
            Click(d.Copy);
            Assert.Contains("Clipboard is busy", Lines(d.Copy));
        }
        finally { CompareCommentDetails.PutOnClipboard = saved; }
    });

    [Fact]
    public void A_long_comment_scrolls_and_never_pushes_the_buttons_out() => With((d, w) =>
    {
        d.MaxHeight = 220;
        d.Show(new PdfComment(1, "Highlight", new string('W', 300), string.Join("\n", Enumerable.Range(0, 400).Select(i => $"Line {i} of a very long comment")), DateTime.Now) { Id = "long" }); Sta.DoEvents(50);
        Assert.InRange(d.ActualHeight, 100, 220);
        foreach (var b in new[] { d.Jump, d.Copy, d.Previous, d.Next })
        {
            var at = b.TransformToAncestor(d).TransformBounds(new Rect(b.RenderSize));
            Assert.True(at.Top >= 0 && at.Bottom <= d.ActualHeight + .5 && at.Left >= 0 && at.Right <= d.ActualWidth + .5, $"{b.ToolTip}: {at}");
        }
        var scroll = VisualTree.FindDescendants<ScrollViewer>(d).First();
        Assert.True(scroll.ScrollableHeight > 1000);
        Sta.Render(w, "details-long");
    });

    [Fact]
    public void In_a_narrow_sidebar_nothing_overlaps() => With((d, w) =>
    {
        w.Width = 262;
        d.Show(new PdfComment(1, "Highlight", "A rather long name of a reviewer", "text", new DateTime(2026, 12, 30)) { Id = "n" }); d.ShowPosition(3, 1200, true); Sta.DoEvents(80);
        var parts = VisualTree.FindDescendants<TextBlock>(d).Where(t => t.IsVisible && t.Text.Length > 0 && t.TransformToAncestor(d).Transform(new Point()).Y < 30).Concat<FrameworkElement>(new[] { d.Previous, d.Next })
            .Select(e => (e, At: e.TransformToAncestor(d).TransformBounds(new Rect(e.RenderSize)))).Where(p => p.e is Button || VisualTree.FindAncestor<Button>(p.e) == null).OrderBy(p => p.At.Left).ToList();
        for (int i = 1; i < parts.Count; i++) Assert.True(parts[i].At.Left >= parts[i - 1].At.Right - .5, $"{parts[i - 1].At} {parts[i].At}");
        Assert.Equal(d.Jump.TransformToAncestor(d).Transform(new Point()).Y, d.Copy.TransformToAncestor(d).Transform(new Point()).Y); // side by side
        Sta.Render(w, "details-narrow");
    });

    [Theory]
    [InlineData("Proszę podać przykład takiej dokumentacji.", false)] [InlineData("„Barrierefreiheit“ auch in der Zusammenfassung", false)] [InlineData("“Co-developing” 建议改为“主导开发”，更有力。", false)]
    [InlineData("請補充時間範圍，例如每天或每週。", false)] [InlineData("তারিখের ফরম্যাট সব জায়গায় একই রাখুন।", false)] [InlineData("يرجى إضافة رابط لمعرض الأعمال", true)] [InlineData("(12) يرجى إضافة GitHub", true)] [InlineData("GitHub: يرجى", false)] [InlineData("2026 – 12", false)] [InlineData("", false)]
    public void Each_text_runs_the_way_its_language_does(string text, bool rightToLeft) =>
        Assert.Equal(rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, TextDirection.Of(text));

    [Fact]
    public void Languages_are_kept_letter_by_letter_and_only_their_own_text_is_turned() => With((d, w) =>
    {
        const string mixed = "Skal vi nævne versionen? Préciser le rôle. يرجى إضافة رابط তারিখের ফরম্যাট 请注明 👩‍👩‍👧‍👦 e\u0301";
        d.Show(new PdfComment(1, "Highlight", "نور", mixed, null) { Id = "m", Replies = new[] { Reply("Lena", "يرجى إضافة رابط لمعرض الأعمال بجانب اسم المشروع"), Reply("সুমনা", "তারিখের ফরম্যাট সব জায়গায় একই রাখুন।") } }); Sta.DoEvents(50);
        Assert.Equal(mixed, d.Texts[0].Text);
        Assert.Equal(new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft, FlowDirection.LeftToRight }, d.Texts.Select(t => t.FlowDirection));
        Assert.Equal(FlowDirection.LeftToRight, d.FlowDirection);
        Sta.Render(w, "details-languages");
    });

    [Fact]
    public void Previous_next_and_jump_work_among_the_listed_comments() => CompareSidebarTests.With((w, t) =>
    {
        w.Sidebar.Show(1);
        var list = w.Sidebar[1]; var d = list.Details;
        Assert.False(d.IsVisible);
        list.Choose(list.Listed[0]); Sta.DoEvents(50);
        Assert.Equal(("1 of 15", false, true), (d.Position, d.Previous.IsEnabled, d.Next.IsEnabled));
        Click(d.Next); Click(d.Next);
        Assert.Equal((list.Listed[2].Id, "3 of 15"), (list.Selected!.Id, d.Position));
        Assert.Same(list.Selected, d.Comment);
        Click(d.Previous); Assert.Equal("2 of 15", d.Position);
        list.Choose(list.Listed[^1]); Assert.Equal((true, false), (d.Previous.IsEnabled, d.Next.IsEnabled));

        // with a search they go through what it found
        list.Choose(list.Listed.Single(c => c.Text == "Comment number 5"));
        list.Search.Text = "number 1";                                   // 1, 10 to 15
        Assert.Equal(7, list.Listed.Count);
        Assert.Equal("7 found", d.Position);                             // the chosen one stays, although it isn't listed
        Assert.Equal("Comment number 5", d.Comment!.Text);
        Click(d.Next);                                                   // the next one after its place in the document
        Assert.Equal(("Comment number 10", "2 of 7 found"), (d.Comment!.Text, d.Position));
        list.Search.Text = "";

        int asked = 0; w.RightComments.CommentRequested += _ => asked++;
        d.Texts[0].Select(0, 7); Sta.DoEvents(30);
        Assert.Equal(0, asked);                                          // selecting text goes nowhere
        Click(d.Jump);
        Assert.Equal(1, asked);
        Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted && w.RightCommentsFlyout.LastReveal != null, "shown in the PDF", 30000);
        Assert.Equal(w.RightCommentsFlyout.LocationNote, d.Note);
        if (w.RightCommentsFlyout.LastReveal!.Level == RevealLevel.Exact) Assert.Equal("", d.Note);
        Assert.False(w.RightCommentsFlyout.Card.Popup.IsOpen);           // nothing above the PDF
        Assert.Null(w.Sidebar[0].Details.Comment);
        Sta.Render(w, "compare-c");
    });
}
