using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Compare's comments beside the PDFs (off-screen windows, real viewers, disposable files).</summary>
[Collection("UI")]
public class CompareSidebarTests
{
    internal static void With(Action<CompareWindow, TempDir> check, bool comments = true, double width = 1500, AppSettings? settings = null, string ext = "pdf")
    {
        using var t = new TempDir();
        if (ext != "pdf") { t.File("left." + ext, "one\ntwo"); t.File("right." + ext, "one\n2"); }
        else if (comments) { PdfCommentsListTests.ManyComments(t, 6, "left.pdf"); PdfCommentsListTests.ManyComments(t, 15, "right.pdf"); }
        else { NativePdfCompareTests.Pdf(t["left.pdf"], "Left", 2); NativePdfCompareTests.Pdf(t["right.pdf"], "Right", 2); }
        Sta.Run(() =>
        {
            var owner = new Window(); Sta.ShowOffscreen(owner);
            var w = new CompareWindow(owner, t["left." + ext], t["right." + ext], settings);
            try
            {
                Sta.ShowOffscreen(w);
                w.MaxWidth = w.MaxHeight = double.PositiveInfinity; w.Width = width; w.Height = 850;
                Sta.WaitUntil(() => w.LeftComments.LoadTask.IsCompleted && w.RightComments.LoadTask.IsCompleted, "comments read");
                Sta.DoEvents(100);
                check(w, t);
            }
            finally { w.Close(); owner.Close(); }
        });
    }

    internal static Button ByTip(CompareWindow w, string tip) => VisualTree.FindDescendants<Button>(w).First(b => Equals(b.ToolTip, tip));
    private static void Click(Button b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Sta.DoEvents(80); }
    private static Rect In(Window w, FrameworkElement e) => e.TransformToAncestor(w).TransformBounds(new Rect(e.RenderSize));

    [Fact]
    public void The_sidebar_has_its_own_column_and_gives_it_back() => With((w, t) =>
    {
        Assert.True(w.SidebarShown);
        Assert.Equal(344, w.SidebarWidth);
        Rect left = In(w, w.LeftPane), right = In(w, w.RightPane), bar = In(w, w.Sidebar);
        Assert.True(left.Right <= right.Left && right.Right <= bar.Left + 1.5, $"{left} {right} {bar}"); // beside, never above a PDF
        Assert.InRange(left.Width - right.Width, -1.5, 1.5);
        Assert.Contains(VisualTree.FindDescendants<TextBlock>(w.CommentsButton), x => x.Text == "21"); // both documents together
        Sta.Render(w, "compare-a-open");

        Click(w.Sidebar.CollapseButton);
        Assert.False(w.SidebarShown);
        Assert.Equal(0, w.SidebarWidth);
        Assert.True(In(w, w.RightPane).Right > right.Right + 150); // the documents get the room
        Sta.Render(w, "compare-a-closed");
        w.KeepSidebarWidth(420);                                    // the width is kept while it is closed
        Click(w.CommentsButton);
        Assert.True(w.SidebarShown);
        Assert.Equal(420, w.SidebarWidth);
    });

    [Fact]
    public void Width_and_open_or_closed_are_remembered()
    {
        var settings = new AppSettings();
        With((w, t) => { w.KeepSidebarWidth(400); Click(w.CommentsButton); Assert.False(w.SidebarShown); }, settings: settings);
        Assert.Equal((false, 400d), (settings.CompareComments, settings.CompareCommentsWidth));
        Assert.Equal((false, 400d), (AppSettings.Load().CompareComments, AppSettings.Load().CompareCommentsWidth));
        With((w, t) => { Assert.False(w.SidebarShown); Click(w.CommentsButton); Assert.Equal(400, w.SidebarWidth); }, settings: settings);
        settings.CompareCommentsWidth = double.NaN; // a damaged value
        With((w, t) => Assert.Equal(344, w.SidebarWidth), settings: settings);
        new AppSettings().Save();
    }

    [Fact]
    public void Without_comments_it_stays_out_of_the_way_until_asked_for() => With((w, t) =>
    {
        Assert.False(w.SidebarShown);
        Assert.True(w.CommentsButton.IsVisible);
        Click(w.CommentsButton);
        Assert.True(w.SidebarShown);
        Assert.Contains("No comments", w.Sidebar[0].Message);
    }, comments: false);

    [Fact]
    public void In_a_narrow_window_the_documents_come_first_and_nothing_is_lost() => With((w, t) =>
    {
        Assert.False(w.SidebarShown);                                // two readable documents need the room
        foreach (var tip in new[] { "Show both files rendered next to each other", "Swap left and right", "Show or hide the comments of both PDFs" })
        {
            var b = ByTip(w, tip); var at = In(w, b);
            Assert.True(b.IsVisible && at.Left >= 0 && at.Right <= w.ActualWidth, tip);
        }
        Assert.True(w.SyncScrollCheck.IsVisible);
        Click(w.CommentsButton);                                     // but the button opens it
        Assert.True(w.SidebarShown);
        Assert.True(w.LeftPane.ActualWidth >= 239 && w.RightPane.ActualWidth >= 239, $"{w.LeftPane.ActualWidth} {w.RightPane.ActualWidth}");
        Assert.True(In(w, w.Sidebar).Right <= w.ActualWidth + 1);
        Sta.Render(w, "compare-a-narrow");
        w.Width = 1500; Sta.DoEvents(100);
        Assert.Equal(344, w.SidebarWidth);                           // room again
    }, width: 760);

    [Fact]
    public void Every_command_is_still_there_and_file_names_are_shown_once() => With((w, t) =>
    {
        foreach (var pane in new[] { w.LeftPane, w.RightPane })
        {
            var tips = VisualTree.FindDescendants<Button>(pane).Select(b => b.ToolTip?.ToString()).ToList();
            Assert.Contains("Choose a different file", tips);
            Assert.Contains("Open with the default app", tips);
            Assert.Contains(tips, x => x!.Contains("Unblock removes that mark"));
        }
        List<string> Names() => VisualTree.FindDescendants<TextBlock>(w).Where(x => x.IsVisible && x.Text == "left.pdf").Select(x => x.Text).ToList();
        Assert.Single(Names());                                      // the PDF's header, no longer the toolbar
        Assert.Equal("left.pdf", w.Sidebar.TabName(0));
        w.SetMode(true); Sta.DoEvents(100);
        Assert.False(w.SidebarShown);
        Assert.False(w.CommentsButton.IsVisible);
        Assert.Single(Names());                                      // the text diff has no headers: names and choosing are in the toolbar
        w.SetMode(false);
        Sta.WaitUntil(() => w.LeftComments.HasResult && w.RightComments.HasResult && w.SidebarShown, "side by side again");
    });

    [Fact]
    public void Every_button_is_reached_with_the_keyboard_and_has_a_name() => With((w, t) =>
    {
        w.Sidebar[0].Choose(w.Sidebar[0].Listed[1]); Sta.DoEvents(100);
        var d = w.Sidebar[0].Details;
        foreach (var b in new[] { ByTip(w, "Show both files rendered next to each other"), ByTip(w, "Swap left and right"), w.CommentsButton, w.Sidebar.CollapseButton, w.Sidebar.Tabs[0], w.Sidebar.Tabs[1], ByTip(w, "Choose a different file"), d.Previous, d.Next, d.Jump, d.Copy })
        {
            Assert.True(b.Focusable && b.IsTabStop && b.FocusVisualStyle != null, b.ToolTip?.ToString());
            var name = System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(b).GetName();
            Assert.False(string.IsNullOrWhiteSpace(name) || name.Contains("StackPanel") || name.Contains("DockPanel"), $"{b.ToolTip}: '{name}'");
        }
    });

    [Fact]
    public void Other_files_have_no_comments_button() => With((w, t) =>
    {
        w.SetMode(false); Sta.DoEvents(100);
        Assert.False(w.CommentsButton.IsVisible);
        Assert.False(w.SidebarShown);
    }, ext: "txt");

    [Fact]
    public void Active_parts_are_green_in_every_theme() => With((w, t) =>
    {
        try
        {
            foreach (var mode in new[] { ThemeMode.Dark, ThemeMode.Light })
                foreach (var colour in Enum.GetValues<ThemeColour>())
                {
                    Theme.Change(Application.Current, mode, colour, Density.Default);
                    Sta.DoEvents(50);
                    var tab = (System.Windows.Media.SolidColorBrush)w.Sidebar.Tabs[0].BorderBrush;
                    Assert.Equal(mode == ThemeMode.Dark ? "#FF41D98A" : "#FF0B7A45", tab.Color.ToString());
                    Assert.Equal(tab.Color, ((System.Windows.Media.SolidColorBrush)w.FindResource("AccentBrush")).Color);
                    Sta.Render(w, $"compare-a-{mode}-{colour}");
                }
            Assert.Empty(Theme.SnippetErrors);
        }
        finally { Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Default); }
    });
}
