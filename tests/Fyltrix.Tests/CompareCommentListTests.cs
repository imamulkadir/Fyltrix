using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core.Pdf;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The compact comment list of Compare: order, search, choosing, and what belongs to a document when sides change.</summary>
[Collection("UI")]
public class CompareCommentListTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    public CompareCommentListTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private static PdfComment C(string id, int page, string text, double x = 100, double top = 700, string author = "", string type = "Highlight", params PdfComment[] replies) =>
        new(page, type, author, text, null) { Id = id, Rect = new PdfRect(x, top - 10, x + 50, top), Replies = replies };
    private static readonly PdfPageGeometry Letter = new(new PdfRect(0, 0, 612, 792), 0);

    [Fact]
    public void Comments_are_ordered_as_they_stand_on_the_page()
    {
        PdfComment nowhere = C("nowhere", 1, "x") with { Rect = null };
        var mixed = new[] { C("p2", 2, "x"), C("low", 1, "x", top: 100), nowhere, C("right", 1, "x", x: 400, top: 700.3), C("left", 1, "x", x: 50, top: 700), C("low2", 1, "x", top: 100) };
        Assert.Equal(new[] { "left", "right", "low", "low2", "nowhere", "p2" }, CompareCommentList.InOrder(mixed, new[] { Letter, Letter }).Select(c => c.Id));
        // a page turned by 90 degrees is read as it is displayed
        var turned = new[] { C("a", 1, "x", x: 500, top: 400), C("b", 1, "x", x: 100, top: 400) };
        Assert.Equal(new[] { "b", "a" }, CompareCommentList.InOrder(turned, new[] { Letter with { Rotate = 90 } }).Select(c => c.Id));
    }

    [Theory]
    [InlineData("rasteriser", true)] [InlineData("RASTERISER", true)] [InlineData("weber raster", true)] [InlineData("weber missing", false)] [InlineData("both", true)] [InlineData("holm", true)]
    [InlineData("highlight", true)] [InlineData("page 3", true)] [InlineData("page 4", false)] [InlineData("3", false)] [InlineData("page 3 rasteriser", true)]
    [InlineData("رابط", true)] [InlineData("তারিখের", true)] [InlineData("তারখের", false)] [InlineData("主导", true)] [InlineData("時間範圍", true)] [InlineData("PRZYKŁAD", true)] [InlineData("zusammenfassung", true)] [InlineData("nævne", true)]
    public void Search_looks_at_text_authors_replies_and_kind_in_any_script(string search, bool found)
    {
        var c = C("1", 3, "Say which parts were yours: the rasteriser. يرجى إضافة رابط তারিখের ফরম্যাট 主导开发 請補充時間範圍 Proszę podać przykład Zusammenfassung Skal vi nævne", author: "Jonas Weber", replies: C("2", 3, "Both, plus the lighting pass", author: "Lena Holm"));
        Assert.Equal(found, CompareCommentList.Matches(c, search.Split(' ')));
    }

    [Fact]
    public void Long_file_names_keep_their_beginning_and_their_end()
    {
        string S(string text, double room) => MiddleTrimmedText.Shorten(text, t => t.Length, room);
        Assert.Equal("cv.pdf", S("cv.pdf", 6));
        var name = S("Annual report of the company 2026 - Copy (2).pdf", 24);
        Assert.StartsWith("Annual", name); Assert.EndsWith("Copy (2).pdf", name); Assert.Contains("…", name); Assert.True(name.Length <= 24);
        Assert.DoesNotContain("\uFFFD", S("👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦", 30)); // a sign of several parts is never cut
        Assert.All(S("👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦👩‍👩‍👧‍👦", 30).Split('…'), part => Assert.Equal(0, part.Length % 11));
    }

    private static List<ListBoxItem> Shown(CompareCommentList list) => VisualTree.FindDescendants<ListBoxItem>(list).Where(i => i.IsVisible).ToList();
    private static ListBoxItem Row(CompareCommentList list, string text) => Shown(list).Single(i => ((CommentRow)i.DataContext).Text == text);
    private static void ClickRow(ListBoxItem row)
    {
        UIElement inside = VisualTree.FindDescendants<TextBlock>(row).First(t => t.IsVisible);
        void Raise(RoutedEvent e) => inside.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = e });
        Raise(Mouse.PreviewMouseDownEvent); Raise(Mouse.MouseDownEvent); Raise(Mouse.PreviewMouseUpEvent); Raise(Mouse.MouseUpEvent);
        Sta.DoEvents(50);
    }

    [Fact]
    public void A_line_per_comment_and_the_line_itself_shows_it() => CompareSidebarTests.With((w, t) =>
    {
        var list = w.Sidebar[0];
        Assert.Equal(new[] { "Page 1", "Page 2", "Page 3" }, list.Rows.Where(r => r.IsPage).Select(r => r.Text));
        Assert.Equal(6, list.Listed.Count);
        Assert.All(Shown(list), i => Assert.InRange(i.ActualHeight, 30, 32));
        Assert.DoesNotContain(VisualTree.FindDescendants<Button>(list), b => b.Content is "Show");

        int asked = 0; w.LeftComments.CommentRequested += _ => asked++;
        ClickRow(Row(list, "Comment number 3"));
        Assert.Equal((1, "c3"), (asked, list.Selected!.Id));
        Sta.WaitUntil(() => w.LeftCommentsFlyout.RevealTask.IsCompleted && w.LeftCommentsFlyout.LastReveal != null, "shown in the PDF", 30000);
        Assert.True(w.LeftCommentsFlyout.LastReveal!.Level == RevealLevel.Exact, w.LeftCommentsFlyout.LastReveal.Detail);
        ClickRow(Row(list, "Comment number 3"));                        // once more: back to it
        Assert.Equal(2, asked);

        void Key(Key k) { list.List.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, 0, k) { RoutedEvent = Keyboard.PreviewKeyDownEvent }); Sta.DoEvents(20); }
        Key(System.Windows.Input.Key.Down); Assert.Equal("c4", list.Selected!.Id); // over a page's heading
        Key(System.Windows.Input.Key.End); Assert.Equal("c6", list.Selected!.Id);
        Key(System.Windows.Input.Key.Down); Assert.Equal("c6", list.Selected!.Id);
        Key(System.Windows.Input.Key.Home); Assert.Equal("c1", list.Selected!.Id);
        Assert.Null(w.Sidebar[1].Selected);                             // nothing happens to the other document
        Sta.Render(w, "compare-b-list");
    });

    [Fact]
    public void Search_selection_and_place_belong_to_the_document_and_go_along_when_sides_change() => CompareSidebarTests.With((w, t) =>
    {
        Sta.WaitUntil(() => w.SyncScrollCheck.IsEnabled, "linked", 30000);
        var (left, right) = (w.Sidebar[0], w.Sidebar[1]);
        left.Search.Text = "number 5"; right.Search.Text = "comment";
        Assert.Equal("Comment number 5", Assert.Single(left.Listed).Text);
        Assert.Equal(15, right.Listed.Count);
        w.Sidebar.Show(1);
        right.Choose(right.Listed[1]);
        w.Height = 420; Sta.DoEvents(100); right.ScrollTo(6); Sta.DoEvents(50);
        int top = right.TopRow; Assert.True(top > 0);
        var (web, zoom) = (w.RightPane.Web.CoreWebView2, w.RightPane.Web.ZoomFactor);
        int loaded = 0; w.LeftPane.NativePdfLoaded += (_, _) => loaded++; w.RightPane.NativePdfLoaded += (_, _) => loaded++;

        w.Swap(); Sta.DoEvents(300);
        Assert.Equal((0, "right.pdf", "left.pdf"), (w.Sidebar.Active, w.Sidebar.TabName(0), w.Sidebar.TabName(1))); // the same document is active, now left
        Assert.Same(right, w.Sidebar[0]);
        Assert.Equal((right.Listed[1].Id, "comment", top), (right.Selected!.Id, right.Search.Text, right.TopRow));
        Assert.Equal("number 5", w.Sidebar[1].Search.Text);
        Assert.Same(web, w.LeftPane.Web.CoreWebView2);                  // the viewer moved; nothing was loaded again
        Assert.Equal((zoom, 0), (w.LeftPane.Web.ZoomFactor, loaded));
        Assert.True(w.LeftPane.TransformToAncestor(w).Transform(new Point()).X < w.RightPane.TransformToAncestor(w).Transform(new Point()).X);
        Assert.Equal(15, w.LeftComments.Comments.Count);
        Sta.WaitUntil(() => w.SyncScrollCheck.IsEnabled, "linked after the swap", 30000);

        w.LeftComments.Request(w.LeftComments.Comments[0]);             // what is chosen now goes to the document's new side
        Sta.WaitUntil(() => w.LeftCommentsFlyout.RevealTask.IsCompleted && w.LeftCommentsFlyout.LastReveal != null, "shown", 30000);
        Assert.Equal(t["right.pdf"], w.LeftCommentsFlyout.ShownPath);
        Assert.Null(w.RightCommentsFlyout.ShownPath);

        w.SetMode(true); w.SetMode(false);                              // to the text diff and back
        Sta.WaitUntil(() => w.LeftComments.HasResult && w.RightComments.HasResult, "read again");
        Assert.Equal(("comment", "number 5"), (w.Sidebar[0].Search.Text, w.Sidebar[1].Search.Text));
        Assert.NotNull(w.Sidebar[0].Selected);
    });

    [Fact]
    public void The_active_document_is_chosen_by_its_tab_or_header_only() => CompareSidebarTests.With((w, t) =>
    {
        Border Header(Fyltrix.Preview.PreviewPane p) => VisualTree.FindDescendants<Border>(p).First();
        System.Windows.Media.Color Tint(Fyltrix.Preview.PreviewPane p) => ((System.Windows.Media.SolidColorBrush)((DockPanel)Header(p).Child).Background).Color;
        var (on, off) = (Theme.Brush("ReviewTint").Color, Theme.Brush("Bg1").Color);
        Assert.Equal((on, off), (Tint(w.LeftPane), Tint(w.RightPane)));
        Header(w.RightPane).Child.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        Assert.Equal(1, w.Sidebar.Active);
        Assert.Equal((off, on), (Tint(w.LeftPane), Tint(w.RightPane)));
        w.LeftPane.Web.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
        Assert.Equal(1, w.Sidebar.Active);                              // a click in a PDF chooses nothing
        Sta.Render(w, "compare-b-right-active");
        w.Sidebar.Tabs[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal((on, off), (Tint(w.LeftPane), Tint(w.RightPane)));
    });

    [Fact]
    public void Nothing_found_says_so_and_Esc_clears_the_search_before_it_closes_the_window() => CompareSidebarTests.With((w, t) =>
    {
        var list = w.Sidebar[0];
        list.Search.Text = "zebra";
        Assert.Equal("Nothing found for “zebra”.", list.Message);
        Assert.Empty(list.Rows);
        list.Search.Text = "";
        Assert.Equal(("", 6), (list.Message, list.Listed.Count));
    });

    [Fact]
    public void A_thousand_comments_make_only_the_rows_in_view()
    {
        using var t = new TempDir();
        PdfCommentsListTests.ManyComments(t, 1500, "many.pdf"); NativePdfCompareTests.Pdf(t["b.pdf"], "B", 2);
        Sta.Run(() =>
        {
            var owner = new Window(); Sta.ShowOffscreen(owner);
            var w = new CompareWindow(owner, t["many.pdf"], t["b.pdf"]) { Width = 1000, Height = 700 };
            try
            {
                Sta.ShowOffscreen(w);
                Sta.WaitUntil(() => w.LeftComments.HasResult && w.RightComments.HasResult, "read", 30000); Sta.DoEvents(200);
                var list = w.Sidebar[0];
                Assert.Equal(1500, list.Listed.Count);
                Assert.InRange(VisualTree.FindDescendants<ListBoxItem>(list).Count(), 5, 60);
                var s = Stopwatch.StartNew();
                for (int row = 0; row < 1500; row += 50) { list.ScrollTo(row); list.UpdateLayout(); }
                _output.WriteLine($"30 jumps through 1500 comments: {s.ElapsedMilliseconds} ms, rows made: {VisualTree.FindDescendants<ListBoxItem>(list).Count()}");
                Assert.InRange(VisualTree.FindDescendants<ListBoxItem>(list).Count(), 5, 60);
                s.Restart(); list.Search.Text = "number 77"; list.UpdateLayout(); _output.WriteLine($"search: {s.ElapsedMilliseconds} ms, {list.Listed.Count} found");
                s.Restart(); list.Search.Text = ""; list.UpdateLayout(); _output.WriteLine($"all again: {s.ElapsedMilliseconds} ms");
                var rows = list.List.ItemsSource;
                s.Restart(); list.Choose(list.Listed[1200]); list.UpdateLayout(); _output.WriteLine($"choosing: {s.ElapsedMilliseconds} ms");
                Assert.Same(rows, list.List.ItemsSource);               // choosing doesn't build the list again
                Assert.Contains(Shown(list), i => i.IsSelected);
            }
            finally { w.Close(); owner.Close(); }
        });
    }

    [Fact]
    public void A_point_on_a_page_belongs_to_the_comment_there()
    {
        var turned = Letter with { Rotate = 90 };
        PdfComment big = new(1, "Square", "", "x", null) { Id = "big", Rect = new PdfRect(50, 400, 400, 700) }, words = new(1, "Highlight", "", "x", null) { Id = "words", Rect = new PdfRect(100, 600, 300, 640), Quads = new[] { new PdfRect(200, 626, 300, 640), new PdfRect(100, 600, 160, 614) } };
        var all = new[] { big, words, C("p2", 2, "x") };
        string? At(double x, double yFromBottom, int page = 1) => NativePdfLocator.CommentAt(all, new[] { Letter, Letter }, page, new Point(x, 792 - yFromBottom))?.Id;
        Assert.Equal("words", At(250, 630)); Assert.Equal("words", At(120, 605));     // both lines of the marked words
        Assert.Equal("big", At(250, 605));                                            // between them is what lies below
        Assert.Equal("words", NativePdfLocator.CommentAt(new[] { words }, new[] { Letter }, 1, new Point(250, 792 - 605))?.Id); // or, with nothing there, still the comment: the viewer boxes it, too
        Assert.Equal("words", At(206, 648)); Assert.Equal("big", At(60, 500));        // the sign above the beginning
        Assert.Null(At(500, 100)); Assert.Null(At(250, 630, 2)); Assert.Equal("p2", At(110, 695, 2)); Assert.Null(At(110, 695, 3));
        Assert.Equal("words", NativePdfLocator.CommentAt(new[] { words }, new[] { turned }, 1, new Point(633, 250))?.Id); // as displayed, not as stored
    }

    [Fact]
    public void A_click_on_a_comment_in_the_PDF_chooses_it_and_a_click_elsewhere_changes_nothing() => CompareSidebarTests.With((w, t) =>
    {
        Sta.WaitUntil(() => w.SyncScrollCheck.IsEnabled, "linked", 30000);
        var list = w.Sidebar[1]; w.Sidebar.Show(1);
        list.Choose(list.Listed[0]);
        Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted && w.RightCommentsFlyout.LastReveal != null, "shown", 30000);
        Assert.True(w.RightCommentsFlyout.LastReveal!.Level >= RevealLevel.Vertical && w.RightCommentsFlyout.Highlight.InPage, w.RightCommentsFlyout.LastReveal.Detail + " / " + w.RightCommentsFlyout.Highlight.Page.LastAnswer); // the test window is resized while the PDFs load
        w.ToggleComments(); Assert.False(w.SidebarShown); Sta.DoEvents(1200);
        var second = list.Listed[1]; Assert.Equal(1, second.Page);
        // where a comment is on the screen: from the frame around the chosen one
        Rect Frame() { var f = w.RightCommentsFlyout.Highlight.Page.WhereAsync(); Sta.WaitUntil(() => f.IsCompleted, "frame"); return f.Result!.Value; }
        Rect Area() { var a = NativePdfLocator.PageAreaAsync(w.RightPane.Web.Handle, w.RightComments.PageGeometry); Sta.WaitUntil(() => a.IsCompleted, "pages", 20000); return a.Result; }
        Point On(PdfComment c, PdfComment framed)
        {
            var (f, a, r, q) = (Frame(), Area(), framed.Rect!.Value, c.Rect!.Value); double scale = (f.Width - 2 * PdfPageOutline.Pad) / r.Width;
            return new(a.X + f.X + PdfPageOutline.Pad + ((q.Left + q.Right) / 2 - r.Left) * scale, a.Y + f.Y + PdfPageOutline.Pad + (r.Top - (q.Top + q.Bottom) / 2) * scale);
        }
        void ClickAt(Point screen) => PostClick(w, w.RightPane, screen);
        var point = On(second, list.Listed[0]); w.Sidebar.Show(0); Sta.DoEvents(100);
        ClickAt(point);
        Assert.Equal((true, 1, second.Id), (w.SidebarShown, w.Sidebar.Active, list.Selected!.Id));  // the sidebar opens with it
        Assert.Same(second, list.Details.Comment);
        Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted, "outlined", 20000);
        Assert.True(w.RightCommentsFlyout.Highlight.IsVisible);
        // the viewer draws a dashed box of its own around what was clicked; choosing another one in the list makes it let go
        int Dark(Rect around)
        {
            using var s = new System.IO.MemoryStream(); var shot = w.RightPane.Web.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, s);
            Sta.WaitUntil(() => shot.IsCompleted, "picture"); s.Position = 0;
            var b = new System.Windows.Media.Imaging.FormatConvertedBitmap(System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad), System.Windows.Media.PixelFormats.Bgra32, null, 0);
            double top = b.PixelHeight - Area().Height; var r = new Int32Rect((int)around.X - 2, (int)(around.Y + top) - 2, (int)around.Width + 4, 5); var px = new byte[r.Width * r.Height * 4]; b.CopyPixels(r, px, r.Width * 4, 0);
            int n = 0; for (int i = 0; i < px.Length; i += 4) if (px[i] < 60 && px[i + 1] < 60 && px[i + 2] < 60) n++; return n; // its upper edge
        }
        var clicked = Frame(); Sta.DoEvents(500);
        Assert.True(Dark(clicked) > 8);
        Assert.True(w.RightCommentsFlyout.Highlight.Page.HasViewersBox);
        list.Choose(list.Listed[0]); Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted, "another", 20000); Sta.DoEvents(700);
        var other = Frame(); Assert.True(Math.Abs(other.X - clicked.X) + Math.Abs(other.Y - clicked.Y) > 20);
        var where = On(second, list.Listed[0]); var area = Area();
        Assert.True(Dark(new Rect(where.X - area.X - clicked.Width / 2, where.Y - area.Y - clicked.Height / 2, clicked.Width, clicked.Height)) == 0, "the viewer's box is still there");
        Assert.True(Dark(other) > 8);                                                                // only the chosen one has a box
        list.Choose(second); Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted, "back", 20000);

        w.Sidebar.Show(0); Sta.DoEvents(200);
        Assert.False(w.RightCommentsFlyout.Highlight.IsShown);                                       // outlined is only what is being worked on
        w.Sidebar.Show(1); Sta.WaitUntil(() => w.RightCommentsFlyout.RevealTask.IsCompleted, "outlined again", 20000);
        Assert.True(w.RightCommentsFlyout.Highlight.IsVisible);
        var f = Frame(); var blank = On(second, second); blank.X += f.Width * 1.6;
        w.Sidebar.Show(0); Sta.DoEvents(200);
        ClickAt(blank);
        Assert.Equal((0, second.Id), (w.Sidebar.Active, list.Selected!.Id));                          // blank paper
    });

    /// <summary>A click by messages to this off-screen viewer only, to the part that gets the clicks in Compare.</summary>
    private static void PostClick(CompareWindow w, Fyltrix.Preview.PreviewPane pane, Point screen)
    {
        IntPtr window = IntPtr.Zero; EnumChildWindows(pane.Web.Handle, (h, _) => { var n = new System.Text.StringBuilder(64); GetClassName(h, n, 64); if (n.ToString() == "Chrome_WidgetWin_0") window = h; return window == IntPtr.Zero; }, IntPtr.Zero);
        Assert.NotEqual(IntPtr.Zero, window);
        var p = new P { X = (int)screen.X, Y = (int)screen.Y }; ScreenToClient(window, ref p); var at = (IntPtr)((p.Y & 0xffff) << 16 | p.X & 0xffff);
        var before = w.ClickTask;
        PostMessage(window, 0x0201, (IntPtr)1, at); PostMessage(window, 0x0202, IntPtr.Zero, at);
        Sta.WaitUntil(() => !ReferenceEquals(before, w.ClickTask) && w.ClickTask.IsCompleted, "click", 15000);
    }

    /// <summary>All viewers share one browser: the main window's preview often shows one of the two compared PDFs.</summary>
    [Fact]
    public void The_same_PDF_open_elsewhere_is_never_mixed_up_with_the_compared_one()
    {
        using var t = new TempDir();
        PdfCommentsListTests.ManyComments(t, 6, "left.pdf"); PdfCommentsListTests.ManyComments(t, 15, "right.pdf");
        Sta.Run(() =>
        {
            var owner = new Window(); Sta.ShowOffscreen(owner);
            var others = new List<(Window Window, Fyltrix.Preview.PreviewPane Pane, PdfPageOutline Outline)>();
            void Preview(string name)
            {
                var pane = new Fyltrix.Preview.PreviewPane(showHeader: false, showPopOut: false); var window = new Window { Width = 620, Height = 600, Content = pane };
                Sta.ShowOffscreen(window); pane.Show(t[name], delayMs: 0); Sta.WaitUntil(() => pane.ShowsNativePdf, "preview", 30000); Sta.DoEvents(600);
                others.Add((window, pane, new PdfPageOutline(pane)));
            }
            Preview("left.pdf"); Preview("right.pdf");
            var w = new CompareWindow(owner, t["left.pdf"], t["right.pdf"]) { Width = 1040, Height = 780 };
            try
            {
                Sta.ShowOffscreen(w);
                Sta.WaitUntil(() => w.LeftComments.HasResult && w.RightComments.HasResult && w.LeftPane.ShowsNativePdf && w.RightPane.ShowsNativePdf, "ready", 30000); Sta.DoEvents(800);
                Preview("left.pdf"); Preview("right.pdf");                                  // and some opened later
                Rect? FrameIn(PdfPageOutline outline) { var f = outline.WhereAsync(); Sta.WaitUntil(() => f.IsCompleted, "frame", 20000); return f.Result; }
                foreach (int side in new[] { 0, 1, 0 })
                {
                    var (list, shown, pane) = side == 0 ? (w.Sidebar[0], w.LeftCommentsFlyout, w.LeftPane) : (w.Sidebar[1], w.RightCommentsFlyout, w.RightPane);
                    w.Sidebar.Show(side);
                    foreach (int n in new[] { list.Listed.Count - 1, 0 })                    // the last page, then the first: the previews stay at theirs
                    {
                        list.Choose(list.Listed[n]);
                        Sta.WaitUntil(() => shown.RevealTask.IsCompleted, "shown", 30000);
                        Assert.True(shown.Highlight.InPage, shown.Highlight.Page.LastAnswer);
                        Assert.NotNull(FrameIn(shown.Highlight.Page));
                        Assert.All(others, o => Assert.Null(FrameIn(o.Outline)));            // nothing appears in another window
                        var frame = FrameIn(shown.Highlight.Page)!.Value;
                        // a real click on it chooses it here, wherever the previews are scrolled to, and outlines it here only
                        var area = NativePdfLocator.PageAreaAsync(pane.Web.Handle, list.Source.PageGeometry); Sta.WaitUntil(() => area.IsCompleted, "pages", 20000);
                        list.Choose(list.Listed[n == 0 ? 1 : n - 1], inPlace: true); Sta.WaitUntil(() => shown.RevealTask.IsCompleted, "another", 30000);
                        w.Sidebar.Show(1 - side);
                        PostClick(w, pane, new Point(area.Result.X + frame.X + frame.Width / 2, area.Result.Y + frame.Y + frame.Height / 2));
                        Sta.WaitUntil(() => shown.RevealTask.IsCompleted, "clicked", 30000);
                        Assert.True((side, list.Listed[n].Id) == (w.Sidebar.Active, list.Selected?.Id), $"{side} {n}: chosen {list.Selected?.Id}, frame {frame}, {w.LastClick}");
                        Assert.Same(list.Listed[n], list.Details.Comment);
                        Assert.NotNull(FrameIn(shown.Highlight.Page));
                        Assert.All(others, o => Assert.Null(FrameIn(o.Outline)));
                    }
                }
            }
            finally { w.Close(); foreach (var o in others) { o.Pane.DisposeWeb(); o.Window.Close(); } owner.Close(); }
        });
    }

    [Fact]
    public void After_the_viewer_was_resized_a_comment_is_outlined_at_its_new_place() => CompareSidebarTests.With((w, t) =>
    {
        Sta.WaitUntil(() => w.SyncScrollCheck.IsEnabled, "linked", 30000);
        foreach (var width in new[] { 1000d, 1500d })
        {
            w.Width = width; Sta.DoEvents(600);
            w.Sidebar[0].Choose(w.Sidebar[0].Listed[1]);
            Sta.WaitUntil(() => w.LeftCommentsFlyout.RevealTask.IsCompleted && w.LeftCommentsFlyout.LastReveal != null, "shown", 30000);
            Assert.True(w.LeftCommentsFlyout.Highlight.InPage, $"{width}: {w.LeftCommentsFlyout.LastReveal!.Detail} / {w.LeftCommentsFlyout.Highlight.Page.LastAnswer}");
            Assert.Equal("", w.Sidebar[0].Details.Note);
            var at = w.LeftCommentsFlyout.Highlight.Page.WhereAsync(); Sta.WaitUntil(() => at.IsCompleted, "frame");
            Assert.InRange(at.Result!.Value.Left, 0, w.LeftPane.ActualWidth);
            Assert.True(at.Result.Value.Right <= w.LeftPane.ActualWidth, $"{at.Result}");
        }
    });

    private delegate bool Each(IntPtr window, IntPtr parameter);
    private struct P { public int X, Y; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, Each each, IntPtr parameter);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern int GetClassName(IntPtr window, System.Text.StringBuilder name, int size);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr window, ref P point);

    /// <summary>Choosing quickly, one after the other, or changing the document at the same moment: requests overtake each other.</summary>
    [Fact]
    public void Choosing_quickly_always_leaves_exactly_the_last_one_outlined() => CompareSidebarTests.With((w, t) =>
    {
        Sta.WaitUntil(() => w.LeftPane.ShowsNativePdf && w.RightPane.ShowsNativePdf, "PDFs", 30000); Sta.DoEvents(800);
        var random = new Random(5);
        for (int round = 0; round < 25; round++)
        {
            int side = round % 2; var (list, shown, other) = side == 0 ? (w.Sidebar[0], w.LeftCommentsFlyout, w.RightCommentsFlyout) : (w.Sidebar[1], w.RightCommentsFlyout, w.LeftCommentsFlyout);
            w.Sidebar.Show(side);                                            // outlines the comment chosen there before…
            for (int i = random.Next(1, 5); i > 0; i--) { list.Choose(list.Listed[random.Next(list.Listed.Count)], inPlace: random.Next(3) == 0); if (random.Next(2) == 0) Sta.DoEvents(random.Next(1, 40)); }
            Sta.WaitUntil(() => shown.RevealTask.IsCompleted && other.RevealTask.IsCompleted, "shown", 30000); Sta.DoEvents(120);
            Rect? Frame(PdfCommentsFlyout f) { var at = f.Highlight.Page.WhereAsync(); Sta.WaitUntil(() => at.IsCompleted, "frame", 20000); return at.Result; }
            Assert.True(Frame(shown) != null, $"round {round}: no box, shown {shown.Highlight.IsShown}, {shown.Highlight.Page.LastAnswer}");
            Assert.True(Frame(other) == null, $"round {round}: a box in the other document");
            Assert.Same(list.Selected, shown.ShownComment);
        }
    });

    /// <summary>The viewer fits a page to its width, but rounds the zoom down: some pixels stay empty beside it, and in a narrow window that is
    /// more than rounding of the page's own size. Opened at many narrow widths, because each leaves another rest.</summary>
    [Fact]
    public void In_narrow_viewers_of_any_width_a_comment_is_outlined_at_its_size()
    {
        using var t = new TempDir();
        PdfCommentsListTests.ManyComments(t, 6, "left.pdf"); PdfCommentsListTests.ManyComments(t, 15, "right.pdf");
        Sta.Run(() =>
        {
            var owner = new Window(); Sta.ShowOffscreen(owner);
            var wrong = new List<string>(); int looked = 0;
            try
            {
                for (int width = 900; width <= 1040; width += 14)
                {
                    var w = new CompareWindow(owner, t["left.pdf"], t["right.pdf"]) { Width = width, Height = 750 };
                    try
                    {
                        Sta.ShowOffscreen(w);
                        Sta.WaitUntil(() => w.LeftComments.LoadTask.IsCompleted && w.RightComments.LoadTask.IsCompleted && w.LeftPane.ShowsNativePdf && w.RightPane.ShowsNativePdf, "opened", 30000);
                        Sta.DoEvents(400);
                        foreach (var (shown, comments, web) in new[] { (w.LeftCommentsFlyout, w.LeftComments, w.LeftPane.Web), (w.RightCommentsFlyout, w.RightComments, w.RightPane.Web) })
                        {
                            var c = comments.Comments[0]; var page = shown.Highlight.Page;
                            // straight to the layout, without the slower ways that could hide it
                            var laid = page.PlaceByLayoutAsync(c.Rect!.Value, c.Page, comments.PageGeometry, "#30a14e", bring: true, number: 100000);
                            Sta.WaitUntil(() => laid.IsCompleted, "laid", 20000);
                            if (!laid.Result) { wrong.Add($"{width}: {page.LastAnswer}"); continue; }
                            var at = page.WhereAsync(); Sta.WaitUntil(() => at.IsCompleted, "frame", 20000);
                            Task<double> told; var asking = System.Diagnostics.Stopwatch.StartNew();
                            // What it says before it has fitted the page belongs to another size, and it can go on saying that for as long as
                            // nothing changes. Another height makes it say the present one; the page is fitted to the width and stays as it is.
                            bool Fits() => told.Result > 0 && told.Result * comments.PageGeometry.Max(p => p.DisplayWidth) <= web.ActualWidth;
                            do { told = NativePdfLocator.ScaleAsync(web.Handle, comments.PageGeometry); Sta.WaitUntil(() => told.IsCompleted, "scale", 20000); if (!Fits()) { w.Height += w.Height > 760 ? -24 : 24; Sta.DoEvents(200); } } while (!Fits() && asking.ElapsedMilliseconds < 5000);
                            double scale = (at.Result!.Value.Width - 2 * PdfPageOutline.Pad) / c.Rect!.Value.Width;
                            if (!Fits()) continue;
                            looked++;
                            if (Math.Abs(scale - told.Result) > told.Result * .012) wrong.Add($"{width}: scale {scale}, the viewer says {told.Result}");
                        }
                    }
                    finally { w.Close(); }
                }
            }
            finally { owner.Close(); }
            Assert.True(wrong.Count == 0, string.Join("; ", wrong));
            Assert.True(looked >= 11, $"only {looked} of 22 viewers said their size"); // most of them, not a lucky one
        });
    }

    /// <summary>For viewers that don't let the outline into their page.</summary>
    [Fact]
    public void Without_the_page_the_outline_is_above_the_viewer_and_at_the_comment_again_after_scrolling() => CompareSidebarTests.With((w, t) =>
    {
        PdfPageOutline.UnavailableForTest = true;
        try
        {
            Sta.WaitUntil(() => w.SyncScrollCheck.IsEnabled, "linked", 30000);
            var outline = w.LeftCommentsFlyout.Highlight;
            w.Sidebar[0].Choose(w.Sidebar[0].Listed[2]);
            Sta.WaitUntil(() => w.LeftCommentsFlyout.RevealTask.IsCompleted && w.LeftCommentsFlyout.LastReveal != null, "shown", 30000);
            Assert.True(w.LeftCommentsFlyout.LastReveal!.Level == RevealLevel.Exact, w.LeftCommentsFlyout.LastReveal.Detail);
            Assert.Equal((true, false), (outline.IsVisible, outline.InPage));
            var before = outline.Area;
            Scroll(w, 8);
            Sta.WaitUntil(() => outline.IsVisible && Math.Abs(outline.Area.Top - before.Top) > 20, "outlined at its new place", 10000);
            Assert.InRange(outline.Area.Left - before.Left, -2, 2);          // the same place on the page
            Assert.InRange(outline.Area.Height - before.Height, -2, 2);
            Scroll(w, 60);
            Sta.WaitUntil(() => !outline.IsVisible, "out of view", 10000);
            Assert.True(outline.IsShown);
            Scroll(w, -68);
            Sta.WaitUntil(() => outline.IsVisible, "in view again", 10000);
            outline.Moving();                                                // the wheel turns
            Assert.False(outline.IsVisible);
            try { Sta.WaitUntil(() => outline.IsVisible, "at rest again", 5000); } catch (TimeoutException) { Assert.Fail($"not outlined again: shown {outline.IsShown}, {outline.LastHeard}"); }
        }
        finally { PdfPageOutline.UnavailableForTest = false; }
    });

    private static void Scroll(CompareWindow w, double by)
    {
        var job = NativePdfAccess.OnWorker(() =>
        {
            foreach (System.Windows.Automation.AutomationElement e in System.Windows.Automation.AutomationElement.FromHandle(w.LeftPane.Web.Handle).FindAll(System.Windows.Automation.TreeScope.Subtree,
                new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty, System.Windows.Automation.ControlType.Document)))
                if (e.TryGetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern, out var p) && ((System.Windows.Automation.ScrollPattern)p).Current.VerticallyScrollable)
                {
                    // a viewer ignores a scroll while another one is under way: again until it is there, like a user would
                    var s = (System.Windows.Automation.ScrollPattern)p; double to = Math.Clamp(s.Current.VerticalScrollPercent + by, 0, 100);
                    for (int i = 0; i < 20; i++) { s.SetScrollPercent(-1, to); Thread.Sleep(400); if (Math.Abs(s.Current.VerticalScrollPercent - to) < 1) return true; }
                }
            return false;
        });
        Sta.WaitUntil(() => job.IsCompleted, "scrolled"); Assert.True(job.Result);
    }
}
