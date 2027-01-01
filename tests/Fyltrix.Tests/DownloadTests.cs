using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Fyltrix.Core;
using Fyltrix.Core.Web;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Several downloads: never more than four at once, and pause, resume, cancel, try again and remove, in the engine and the tab.</summary>
[Collection("UI")]
public sealed class DownloadTests
{
    private static void Until(Func<bool> done, string what) => Assert.True(SpinWait.SpinUntil(done, 20_000), what);
    private static WebServerFixture Server(int files, int size = 300_000, int slowMs = 10)
    {
        var s = new WebServerFixture { SlowMs = slowMs };
        for (int i = 0; i < files; i++) s.Add($"f{i:000}.bin", WebFolderTests.Bytes(size, i));
        return s;
    }
    private static List<WebEntry> All(WebServerFixture s) => WebFolder.List(s.Root, default);
    private static int Count(DownloadManager m, DownloadState state) => m.Jobs.Count(j => j.State == state);
    private static void Complete(DownloadManager m, WebServerFixture s, string target, int files, bool steady = true)
    {
        Until(() => m.Unfinished == 0, "all finished"); Assert.Equal(files, Count(m, DownloadState.Completed)); Assert.Equal(0, m.Active);
        Assert.Equal(files, WebFolderTests.Files(target).Length);
        foreach (var j in m.Jobs) Assert.Equal(s.Files["/" + j.Source.Name], File.ReadAllBytes(j.Target!));
        Assert.True(m.MostActive <= DownloadManager.Most, $"{m.MostActive} active"); if (steady) Assert.True(s.MostSending <= DownloadManager.Most, $"{s.MostSending} connections");
    }

    [Theory]
    [InlineData(1)] [InlineData(4)] [InlineData(5)] [InlineData(20)] [InlineData(100)]
    public void Never_more_than_four_at_once_and_all_arrive(int files)
    {
        using var t = new TempDir(); using var s = Server(files, 150_000, 3); var m = new DownloadManager(); var ended = 0; m.Ended += _ => Interlocked.Increment(ref ended);
        Assert.Equal(files, m.Add(All(s), t.Path)); Complete(m, s, t.Path, files);
        Assert.Equal(Math.Min(files, 4), m.MostActive); Until(() => ended == files, "each said once");
        Assert.Equal(m.Jobs.Select(j => j.Source.Name).Order(), m.Jobs.Select(j => j.Source.Name)); // the order they were asked for
    }

    [Fact]
    public void A_free_place_goes_to_the_next_whether_one_is_paused_cancelled_fails_or_ends()
    {
        using var quick = new WebFolderTests.Quick(); using var t = new TempDir(); using var s = Server(9, 3_000_000, 15); s.AlwaysBreak = "/f002.bin"; var m = new DownloadManager(); m.Add(All(s), t.Path); var j = m.Jobs;
        Until(() => m.Active == 4 && j[0].State == DownloadState.Downloading && j[1].State == DownloadState.Downloading, "four"); Assert.Equal(5, Count(m, DownloadState.Queued));
        m.Pause(j[0]); Until(() => j[0].State == DownloadState.Paused && j[4].IsActive, "fifth instead of the paused");
        m.Cancel(j[1]); Until(() => j[1].State == DownloadState.Cancelled && j[5].State != DownloadState.Queued, "sixth instead of the cancelled");
        Until(() => j[2].State == DownloadState.Failed, "failed"); Assert.Contains("connection", j[2].Error);
        Until(() => m.Unfinished == 1, "the rest"); Assert.Equal(DownloadState.Paused, j[0].State); Assert.Equal(6, Count(m, DownloadState.Completed)); Assert.InRange(m.MostActive, 4, 4);
        Assert.Single(Directory.GetFiles(t.Path, "f000*.part")); Assert.Empty(Directory.GetFiles(t.Path, "f001*"));

        s.AlwaysBreak = null; m.Resume(j[0]); m.Resume(j[1]); m.Resume(j[2]); Complete(m, s, t.Path, 9, steady: false);
    }

    [Fact]
    public void A_paused_download_goes_on_where_it_was_or_starts_again_when_the_server_cannot()
    {
        using var t = new TempDir(); using var s = Server(1, 4_000_000, 10); var m = new DownloadManager(); m.Add(All(s), t.Path); var j = m.Jobs[0];
        Until(() => j.Done > 500_000, "some"); m.Pause(j); Until(() => j.State == DownloadState.Paused, "paused"); long had = j.Done; int asked = s.Requests.Count;
        Thread.Sleep(150); Assert.Equal((had, asked), (j.Done, s.Requests.Count)); Assert.Equal(had, new FileInfo(Assert.Single(Directory.GetFiles(t.Path))).Length);
        m.Resume(j); Until(() => s.Requests.Count > asked, "asked again"); Assert.EndsWith($"bytes={had}-", s.Requests.Last()); Until(() => j.Done > had + 300_000, "more");
        m.Pause(j); Until(() => j.State == DownloadState.Paused, "paused again"); s.Ranges = false; s.SlowMs = 0; m.Resume(j); Complete(m, s, t.Path, 1);
    }

    [Fact]
    public void Quick_changes_of_mind_leave_nothing_wrong()
    {
        using var t = new TempDir(); using var s = Server(12, 600_000, 4); var m = new DownloadManager(); m.Add(All(s), t.Path); var jobs = m.Jobs;
        Parallel.For(0, 4, n => { var r = new Random(n); for (int i = 0; i < 150; i++) { var j = jobs[r.Next(jobs.Count)]; switch (r.Next(4)) { case 0: m.Pause(j); break; case 1: m.Cancel(j); break; default: m.Resume(j); break; } if (r.Next(10) == 0) Thread.Sleep(5); } });
        while (m.Unfinished > 0 || Count(m, DownloadState.Cancelled) > 0) { foreach (var j in jobs) m.Resume(j); Thread.Sleep(20); }
        Complete(m, s, t.Path, 12, steady: false); // the server notices only later that a connection was given up
    }

    [Fact]
    public void Removing_cancels_what_runs_and_never_deletes_a_complete_file()
    {
        using var t = new TempDir(); using var s = Server(6, 2_000_000, 15); s.Files["/f000.bin"] = [1, 2, 3]; var m = new DownloadManager(); m.Add(All(s), t.Path); var j = m.Jobs;
        Until(() => j[0].State == DownloadState.Completed && j[1].Done > 0, "first");
        Assert.Equal(0, m.Add([j[1].Source, j[5].Source], t.Path.ToUpperInvariant())); Assert.Equal(6, m.Jobs.Count); // not the same twice at once
        m.Remove(j[0]); m.Remove(j[1]); m.Remove(j[5]); Assert.Equal(3, m.Jobs.Count); Assert.True(File.Exists(t["f000.bin"]));
        m.Cancel(j[2]); Until(() => m.Unfinished == 0, "rest"); m.ClearFinished(); Assert.Empty(m.Jobs);
        Until(() => m.Active == 0, "stopped"); Assert.Equal(["f000.bin", "f003.bin", "f004.bin"], WebFolderTests.Files(t.Path));
    }

    [Fact]
    public void A_folder_is_one_download_that_can_be_paused_and_tries_only_what_is_missing_again()
    {
        using var quick = new WebFolderTests.Quick(); using var t = new TempDir(); using var s = new WebServerFixture { SlowMs = 5 }; s.Add("Series/a.txt", "one").Add("Series/S1/b.bin", WebFolderTests.Bytes(900_000)).Add("Series/S1/c.txt", "three").Add("Series/S2/d.txt", "four").Add("Other/e.txt", "five");
        s.AlwaysBreak = "/Series/S1/c.txt"; var m = new DownloadManager(); m.Add(All(s).Where(e => e.Name == "Series"), t.Path); var j = Assert.Single(m.Jobs);
        Until(() => j.Done > 100_000, "b"); m.Pause(j); Until(() => j.State == DownloadState.Paused, "paused"); Assert.Equal((4, "Series"), (j.Files, Path.GetFileName(j.Target))); m.Resume(j);
        Until(() => j.IsFinished, "end"); Assert.Equal((DownloadState.Failed, 3), (j.State, j.FilesDone)); Assert.StartsWith("c.txt: ", j.Error);
        Assert.Equal([@"Series\S1\b.bin", @"Series\S2\d.txt", @"Series\a.txt"], WebFolderTests.Files(t.Path));
        s.AlwaysBreak = null; s.Requests.Clear(); m.Resume(j); Until(() => j.State == DownloadState.Completed, "again"); Assert.Contains("c.txt", Assert.Single(s.Requests)); Assert.Equal("three", File.ReadAllText(t["Series/S1/c.txt"])); Assert.Equal((4, 900_012L), (j.FilesDone, j.Done));

        // cancelled before anything arrived: its folders go again
        s.Silent = false; s.AlwaysBreak = "/Other/e.txt"; m.Add(All(s).Where(e => e.Name == "Other"), t.Path); j = m.Jobs[1]; Until(() => Directory.Exists(t["Other"]), "made"); m.Cancel(j); Until(() => j.State == DownloadState.Cancelled && !Directory.Exists(t["Other"]), "cancelled, and its folder gone");
    }

    [Fact]
    public void Closing_stops_everything_and_leaves_only_complete_files()
    {
        using var t = new TempDir(); using var s = Server(8, 5_000_000, 20); s.Files["/f000.bin"] = [1]; var m = new DownloadManager(); m.Add(All(s), t.Path);
        Until(() => m.Jobs[0].State == DownloadState.Completed && m.Jobs[1].Done > 0, "running"); m.Pause(m.Jobs[2]); m.Close();
        Assert.Equal(0, m.Active); Assert.Equal(["f000.bin"], WebFolderTests.Files(t.Path)); Assert.Equal(0, m.Add(All(s), t.Path));
    }

    // ------------------------------------------------------------------ the tab and the toolbar

    private static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    [Fact]
    public void The_tab_and_the_toolbar_show_and_steer_the_downloads()
    {
        using var t = new TempDir(); using var s = Server(6, 4_000_000, 25); t.File("here/mine.txt"); t.Dir("to"); int tabs;
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false; bool closed = false; w.Closed += (_, _) => closed = true;
            try
            {
                Button Toolbar() => (Button)w.ToolbarForTest.Single(b => b.Id == "downloads").Element;
                Assert.True(Toolbar().IsVisible); Assert.Equal("Download manager", Toolbar().ToolTip); Assert.Contains(w.PaletteEntries(""), e => e.Title == "Download manager");
                tabs = w.TabCountForTest; w.DropWeb(All(s), t["to"]); Sta.WaitUntil(() => w.Downloads.Active == 4, "running"); Sta.WaitUntil(() => Toolbar().IsVisible && Toolbar().ToolTip is string tip && tip.StartsWith("Downloads: 4 running, in queue 2, "), "toolbar");
                Click(Toolbar()); var page = w.DownloadsTab!; Sta.WaitUntil(() => page.IsVisible && page.Rows.Count == 6, "tab"); Assert.Null(w.View);
                Sta.WaitUntil(() => page.Rows[0].Speed.EndsWith("/s") && page.Rows[0].Added.StartsWith("Remaining "), "speed"); Sta.DoEvents(50); var first = page.Rows[0];
                Assert.Equal(("3.8 MB", s.Root["http://".Length..], ""), (first.Size, first.Server, first.Files)); Assert.Matches(@"^\d+%$", first.Status); Assert.Equal("4 running · in queue 2", page.Summary); Assert.Equal(("Queued", "", Visibility.Collapsed), (page.Rows[5].Status, page.Rows[5].Speed, page.Rows[5].BarShown)); Assert.StartsWith("Today ", page.Rows[5].Added);
                Assert.EndsWith("/s", page.TotalSpeed.Text); Assert.Equal(page.ActualWidth / 2, page.TotalSpeed.TranslatePoint(new(page.TotalSpeed.ActualWidth / 2, 0), page).X, 1.5); Assert.Equal(Theme.Brush("Ok").Color, ((System.Windows.Media.SolidColorBrush)page.TotalSpeed.Foreground).Color); // of all, green and in the middle
                foreach (var (name, value) in new[] { ("Name", first.Name), ("Size", first.Size), ("Speed", first.Speed), ("Added", first.Added) }) { double X(DependencyObject from, string text) => VisualTree.FindDescendants<TextBlock>(from).First(x => x.Text == text).TranslatePoint(new(), page).X; Assert.Equal(X(page, name), X(page.List, value), 1.0); } // below its heading
                Sta.Render(w, "downloads");
                w.OpenDownloads(); Assert.Equal(tabs + 1, w.TabCountForTest); // one tab

                // the buttons of the first row, as shown
                Button Of(int row, string tag) => VisualTree.FindDescendants<Button>(page.List.ItemContainerGenerator.ContainerFromIndex(row)).First(b => Equals(b.Tag, tag));
                Assert.Equal("Pause", Of(0, "main").ToolTip); Click(Of(0, "main")); Sta.WaitUntil(() => page.Rows[0].Status.StartsWith("Paused"), "paused"); Assert.Equal("Resume", Of(0, "main").ToolTip); Assert.Equal("Cancel", Of(0, "end").ToolTip);
                Click(Of(1, "end")); Sta.WaitUntil(() => page.Rows[1].Status == "Stopped", "cancelled"); Assert.Equal("Try again", Of(1, "main").ToolTip); Click(Of(1, "end")); Sta.WaitUntil(() => page.Rows.Count == 5, "removed");
                page.TickAll(true); Assert.Equal("Pause", page.Pause.ToolTip); Click(page.Pause); Sta.WaitUntil(() => w.Downloads.Active == 0 && page.Rows.All(r => r.Status.StartsWith("Paused")), "all paused"); Assert.False(page.Pause.IsEnabled); // all of them are selected

                // the window asks before it stops them; paused ones are only kept
                int asked = 0; w.CloseChoiceForTest = () => { asked++; return "cancel"; }; Assert.Equal("Wait for downloads to finish, or cancel them.", w.UpdateWorkProblem());
                s.SlowMs = 25; Click(page.Start); w.Close(); Assert.False(closed); Assert.Equal(1, asked); s.SlowMs = 0; Sta.WaitUntil(() => w.Downloads.Unfinished == 0 && page.Rows.All(r => r.Status == "Completed"), "finished", 30000);
                Assert.Equal("Downloads: all finished", Toolbar().ToolTip); Assert.Equal("Show in folder", Of(0, "main").ToolTip); Assert.Contains("the file stays", (string)Of(0, "end").ToolTip);

                // closing the tab ends nothing; the file is shown in its folder
                Click(Of(0, "main")); Sta.WaitUntil(() => w.View is { } v && v.CurrentPath == t["to"] && v.SelectedItems.Count == 1 && v.SelectedItems[0].Name == "f000.bin", "in its folder");
                w.OpenDownloads(); w.CloseTabForTest(tabs); Assert.Null(w.DownloadsTab); Assert.Equal(5, w.Downloads.Jobs.Count); Assert.NotNull(w.View);
                page = w.OpenDownloads(); Assert.Equal(5, page.Rows.Count); Click(page.Clear); Sta.WaitUntil(() => page.Rows.Count == 0 && Equals(Toolbar().ToolTip, "Download manager"), "cleared"); Assert.Equal(5, WebFolderTests.Files(t["to"]).Length);
            }
            finally { w.CloseChoiceForTest = () => "stop"; w.Close(); }
        });
    }

    [Fact]
    public void Ticked_downloads_are_paused_started_stopped_removed_and_deleted_together()
    {
        using var t = new TempDir(); using var s = Server(7, 3_000_000, 25); s.Files["/f000.bin"] = [1]; s.Files["/f001.bin"] = [2]; t.File("here/mine.txt"); t.Dir("to");
        var gone = new List<string>(); var before = WebDownload.Discard; WebDownload.Discard = p => { if (p.EndsWith("f001.bin")) return; gone.Add(Path.GetFileName(p)); File.Delete(p); };
        try
        {
            Sta.Run(() =>
            {
                var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false;
                try
                {
                    w.DropWeb(All(s), t["to"]); var page = w.OpenDownloads(); Sta.WaitUntil(() => page.Rows.Count == 7 && Count(w.Downloads, DownloadState.Completed) == 2 && w.Downloads.Active == 4, "running");
                    void Tick(params int[] rows) { page.TickAll(false); foreach (var i in rows) VisualTree.FindDescendants<CheckBox>(page.List.ItemContainerGenerator.ContainerFromIndex(i)).Single().IsChecked = true; Assert.Equal(rows.Length, page.Chosen.Count); }
                    DownloadState State(int i) => page.Rows[i].Job.State;
                    Button[] top = [page.Start, page.Pause, page.Stop, page.Remove, page.Delete, page.Clear]; Assert.DoesNotContain(top, b => b.IsVisible); Tick(4); Sta.DoEvents(30); Assert.DoesNotContain(top, b => b.IsVisible); // one has its own buttons and the menu
                    List<string> Menu() => MainWindowUiTests.AllItems(page.BuildMenu()).Where(m => m.IsEnabled).Select(m => (string)m.Header).ToList(); Assert.Equal(["Pause", "Stop", "Remove from list", "Delete file", "Pause all", "Clear finished"], Menu()); Tick(0); Assert.Equal(["Open", "Show in folder", "Remove from list", "Delete file", "Pause all", "Clear finished"], Menu()); Tick(); Assert.Equal(["Pause all", "Clear finished"], Menu());
                    Tick(4, 5); Sta.DoEvents(30); foreach (var b in top) { Assert.True(b.IsVisible); Assert.False(string.IsNullOrEmpty((string)b.ToolTip)); Assert.DoesNotContain("\n", System.Windows.Automation.AutomationProperties.GetName(b)); Assert.DoesNotContain(VisualTree.FindDescendants<TextBlock>(b), x => x.Text.Any(char.IsAsciiLetter)); } // icons only, with their names on hover
                    Tick(); Assert.False(page.CheckAll.IsChecked);

                    Tick(2, 3, 6); Assert.Null(page.CheckAll.IsChecked); Assert.Equal("3 selected", page.Summary); Assert.True(page.Pause.IsEnabled && page.Stop.IsEnabled && page.Delete.IsEnabled); Assert.False(page.Start.IsEnabled); Assert.Equal("Pause", page.Pause.ToolTip); Sta.Render(w, "downloads-selected");
                    Click(page.Pause); Sta.WaitUntil(() => State(2) == DownloadState.Paused && State(3) == DownloadState.Paused && State(6) == DownloadState.Paused, "paused"); Sta.WaitUntil(() => State(4) == DownloadState.Downloading, "the one not ticked goes on"); Assert.Equal(3, page.Chosen.Count); // still ticked
                    Sta.WaitUntil(() => page.Start.IsEnabled, "start"); Click(page.Start); Sta.WaitUntil(() => page.Rows[2].Job.IsActive && page.Rows[3].Job.IsActive, "started");
                    Click(page.Stop); Sta.WaitUntil(() => State(2) == DownloadState.Cancelled && State(3) == DownloadState.Cancelled && State(6) == DownloadState.Cancelled, "stopped");
                    Tick(2); MainWindowUiTests.Click(MainWindowUiTests.Item(page.BuildMenu(), "Remove from list")); Sta.WaitUntil(() => page.Rows.Count == 6, "removed"); Assert.Equal(DownloadState.Cancelled, State(2)); Assert.Empty(page.Chosen);

                    int asked = 0; w.ConfirmDeleteDownloadsForTest = n => { asked = n; return false; }; Tick(0, 1, 3); Click(page.Delete); Assert.Equal((2, 6), (asked, page.Rows.Count)); Assert.Empty(gone); Assert.True(File.Exists(t["to/f000.bin"]));
                    w.ConfirmDeleteDownloadsForTest = _ => true; Click(page.Delete); Sta.WaitUntil(() => page.Rows.Count == 4 && gone.Count == 1, "deleted"); Assert.Equal("f001.bin", page.Rows[0].Name); Assert.True(File.Exists(t["to/f001.bin"])); Assert.False(File.Exists(t["to/f000.bin"])); // one couldn't be deleted: it stays in the list

                    page.CheckAll.IsChecked = true; Click(page.CheckAll); Assert.Equal(4, page.Chosen.Count); Click(page.Remove); Sta.WaitUntil(() => page.Rows.Count == 0 && w.Downloads.Active == 0, "all removed"); Assert.True(File.Exists(t["to/f001.bin"])); Assert.Equal(["f001.bin"], WebFolderTests.Files(t["to"])); Assert.False(page.CheckAll.IsVisible);
                }
                finally { w.CloseChoiceForTest = () => "stop"; w.Close(); }
            });
        }
        finally { WebDownload.Discard = before; }
    }

    [Fact]
    public void What_is_highlighted_is_ticked_and_can_be_let_go_again_with_the_mouse()
    {
        using var t = new TempDir(); using var s = Server(3, 4_000_000, 60); t.File("here/mine.txt"); t.Dir("to");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false;
            try
            {
                w.DropWeb(All(s), t["to"]); var page = w.OpenDownloads(); Sta.WaitUntil(() => page.Rows.Count == 3 && page.List.ItemContainerGenerator.ContainerFromIndex(2) != null, "rows"); Sta.DoEvents(200); Assert.Empty(page.Chosen); // opening the tab selects nothing
                ListBoxItem Item(int i) => (ListBoxItem)page.List.ItemContainerGenerator.ContainerFromIndex(i);
                void Mouse(UIElement at, RoutedEvent e) => at.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left) { RoutedEvent = e });
                void ClickOn(UIElement on) { var at = on; UIElement inside = on is ListBoxItem row ? VisualTree.FindDescendants<TextBlock>(row).First() : VisualTree.FindDescendant<ScrollViewer>(on)!; void Press(RoutedEvent e) { Mouse(inside, e); } Press(System.Windows.Input.Mouse.PreviewMouseDownEvent); if (at is ListBoxItem i && !i.IsSelected) { page.List.SelectedItems.Clear(); i.IsSelected = true; } Press(System.Windows.Input.Mouse.PreviewMouseUpEvent); } // Windows' own part of a click in between
                ClickOn(Item(0)); Assert.True(page.Rows[0].Checked); Assert.Equal("1 selected", page.Summary);
                ClickOn(Item(0)); Assert.Empty(page.Chosen); Assert.False(Item(0).IsSelected); // once more
                ClickOn(Item(1)); ClickOn(page.List); Assert.Empty(page.Chosen); Assert.Empty(page.List.SelectedItems); // empty space
                page.Rows[0].Checked = true; page.Rows[2].Checked = true; Assert.True(Item(0).IsSelected && Item(2).IsSelected && !Item(1).IsSelected); page.Rows[0].Checked = false; Assert.False(Item(0).IsSelected); // the boxes do the same, one at a time
                page.TickAll(true); Assert.Equal(3, page.List.SelectedItems.Count); page.TickAll(false); Assert.Empty(page.List.SelectedItems);
            }
            finally { w.CloseChoiceForTest = () => "stop"; w.Close(); }
        });
    }

    [Theory]
    [InlineData(43, "43s")] [InlineData(0.2, "1s")] [InlineData(125, "2m 5s")] [InlineData(3599.6, "59m 59s")] [InlineData(7380, "2h 3m")]
    public void What_is_left_is_said_shortly(double seconds, string text) => Assert.Equal(text, DownloadRow.Left(seconds));

    [Fact]
    public void Columns_go_one_after_another_when_there_is_no_room()
    {
        var c = new DownloadColumns(); int Shown(double width) { c.Fit(width); return new[] { c.Size, c.Status, c.Speed, c.Added, c.Server }.Count(x => x.Value > 0); }
        Assert.Equal([5, 4, 3, 2, 1], new[] { 1200.0, 760, 600, 500, 400 }.Select(Shown)); var now = new DateTime(2026, 12, 30, 9, 0, 0);
        Assert.StartsWith("Today ", DownloadRow.When(now.AddHours(-1), now)); Assert.StartsWith("Yesterday ", DownloadRow.When(now.AddHours(-10), now)); Assert.Equal(now.AddDays(-2).ToString("d"), DownloadRow.When(now.AddDays(-2), now));
    }

    // ------------------------------------------------------------------ names that are there already

    [Fact]
    public void The_toolbar_button_asks_once_for_the_folder_and_once_for_each_name_that_is_there()
    {
        using var t = new TempDir(); using var s = Server(4, 2000, 0); s.Add("Series/x.txt", "new"); t.File("here/mine.txt"); t.Dir("to");
        foreach (var n in new[] { "f000.bin", "f001.bin", "f002.bin", "Series/old.txt" }) t.File("to/" + n, "old");
        var gone = new List<string>(); var before = WebDownload.Discard; WebDownload.Discard = p => { gone.Add(Path.GetFileName(p)); Assert.Equal("old", File.ReadAllText(p)); File.Delete(p); };
        try
        {
            Sta.Run(() =>
            {
                var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false;
                try
                {
                    Button button = (Button)w.ToolbarForTest.Single(b => b.Id == "download").Element; Assert.Equal(Visibility.Collapsed, button.Visibility);
                    var v = w.View!; v.Navigate(s.Root); Sta.WaitUntil(() => v.Items.Count == 5 && button.IsVisible, "web folder"); Assert.False(button.IsEnabled);
                    foreach (var i in v.Items) v.List.SelectedItems.Add(i);
                    Sta.WaitUntil(() => button.IsEnabled, "selected"); w.Width = 1500; Sta.Render(w, "download-toolbar");
                    int folders = 0; var asked = new List<string>(); w.PickDownloadFolderForTest = () => { folders++; return t["to"]; };

                    w.ConflictForTest = p => { asked.Add(Path.GetFileName(p)); return (ConflictChoice.Cancel, false); }; Click(button); Assert.Equal((1, 1), (folders, asked.Count)); Assert.Empty(w.Downloads.Jobs);

                    asked.Clear(); // a folder is asked about by itself: it can't be replaced
                    w.ConflictForTest = p => { asked.Add(Path.GetFileName(p)); return asked[^1] switch { "f000.bin" => (ConflictChoice.Skip, false), "Series" => (ConflictChoice.KeepBoth, false), _ => (ConflictChoice.Replace, true) }; };
                    Click(button); Sta.WaitUntil(() => w.Downloads.Jobs.Count == 4 && w.Downloads.Unfinished == 0, "downloaded"); Assert.Equal(2, folders);
                    Assert.Equal(["Series", "f000.bin", "f001.bin"], asked.Order(StringComparer.Ordinal)); Assert.Equal(["f001.bin", "f002.bin"], gone.Order());
                    Assert.Equal(["Series (2)\\x.txt", "Series\\old.txt", "f000.bin", "f001.bin", "f002.bin", "f003.bin"], WebFolderTests.Files(t["to"]));
                    Assert.Equal("old", File.ReadAllText(t["to/f000.bin"])); Assert.Equal(s.Files["/f001.bin"], File.ReadAllBytes(t["to/f001.bin"]));

                    w.ConflictForTest = _ => (ConflictChoice.KeepBoth, true); v.List.SelectedItems.Clear(); v.List.SelectedItem = v.Items.First(i => i.Name == "f003.bin"); Click(button); Sta.WaitUntil(() => File.Exists(t["to/f003 (2).bin"]), "both kept");
                }
                finally { w.CloseChoiceForTest = () => "stop"; w.Close(); }
            });
        }
        finally { WebDownload.Discard = before; }
    }

    [Fact]
    public void A_replaced_file_stays_until_the_new_one_is_complete_and_both_are_kept_when_it_cannot_go()
    {
        using var quick = new WebFolderTests.Quick(); using var t = new TempDir(); using var s = Server(1, 5000, 0); t.File("f000.bin", "old"); s.AlwaysBreak = "/f000.bin"; int gone = 0; var before = WebDownload.Discard; WebDownload.Discard = _ => gone++; // refuses
        try
        {
            var m = new DownloadManager(); m.Add(All(s), t.Path, _ => true); var j = m.Jobs[0]; Until(() => j.State == DownloadState.Failed, "failed"); Assert.Equal((0, "old"), (gone, File.ReadAllText(t["f000.bin"])));
            s.AlwaysBreak = null; m.Resume(j); Until(() => j.State == DownloadState.Completed, "complete"); Assert.Equal((1, "old", "f000 (2).bin"), (gone, File.ReadAllText(t["f000.bin"]), Path.GetFileName(j.Target)));
        }
        finally { WebDownload.Discard = before; }
    }

    // ------------------------------------------------------------------ after closing

    [Fact]
    public void Unfinished_downloads_go_on_at_the_next_start_where_they_were()
    {
        using var quick = new WebFolderTests.Quick(); using var t = new TempDir(); using var s = Server(7, 4_000_000, 15); s.Add("Series/a/0.txt", "one").Add("Series/b/c.bin", WebFolderTests.Bytes(3_000_000)); var to = t.Dir("to");
        var m = new DownloadManager(); Assert.Equal(0, m.Keep(new DownloadStore(t["store"], 11, _ => true))); m.Add(All(s), to); var series = m.Jobs.Single(j => j.Source.IsDirectory);
        foreach (var j in m.Jobs.Where(j => j.Source.Name is "f005.bin" or "f006.bin")) m.Pause(j);
        Until(() => series.FilesDone == 1 && series.Done > 300_000 && m.Jobs.Count(j => j.Done > 300_000) == 4, "running"); m.Pause(m.Jobs.First(j => j.State == DownloadState.Downloading && j != series)); m.Close();
        Assert.True(File.Exists(t["store/11.json"])); var had = m.Jobs.ToDictionary(j => j.Source.Name, j => j.Done);

        Assert.Empty(new DownloadStore(t["store"], 12, id => id == 11).TakeOver()); // of one that is still running
        s.Requests.Clear(); s.SlowMs = 0; var next = new DownloadManager(); Assert.Equal(8, next.Keep(new DownloadStore(t["store"], 12, _ => false)));
        Assert.Equal(3, Count(next, DownloadState.Paused)); Until(() => next.Unfinished == 3, "the others go on"); Assert.True(3 == s.Requests.Count(r => r.Contains("bytes=")), string.Join("\n", s.Requests) + "\n" + string.Join(", ", had));
        foreach (var r in s.Requests.Where(r => r.Contains("bytes=f0"))) Assert.Contains(had.Values, d => r.EndsWith($"bytes={d}-"));
        next.ResumeAll(); Until(() => next.Unfinished == 0, "all"); Assert.Equal(8, Count(next, DownloadState.Completed));
        foreach (var j in next.Jobs.Where(j => !j.Source.IsDirectory)) Assert.Equal(s.Files["/" + j.Source.Name], File.ReadAllBytes(j.Target!));
        Assert.Equal(s.Files["/Series/b/c.bin"], File.ReadAllBytes(Path.Combine(to, @"Series\b\c.bin"))); Assert.Equal(9, WebFolderTests.Files(to).Length);
        next.Close(); Assert.Empty(Directory.GetFiles(t["store"])); // nothing left to keep
    }

    [Fact]
    public void After_a_crash_only_what_was_surely_written_counts()
    {
        using var t = new TempDir(); using var s = Server(1, 4_000_000, 15); var to = t.Dir("to"); var m = new DownloadManager(); m.Keep(new DownloadStore(t["store"], 11, _ => true)); m.Add(All(s), to); var j = m.Jobs[0];
        Until(() => j.Done > 500_000, "some"); m.Pause(j); Until(() => j.State == DownloadState.Paused, "paused"); long safe = j.Done; s.SlowMs = 120; m.Resume(j); Until(() => j.Done > safe + 500_000, "more");
        string? list = null; Until(() => { try { list = File.ReadAllText(t["store/11.json"]); } catch (IOException) { return false; } return list.Contains($"\"PartSafe\":{safe}"); }, "saved"); File.WriteAllText(t["crashed.json"], list); var part = Directory.GetFiles(to).Single(); File.Copy(part, t["part"]); m.Close();

        // as it is after a power cut: a list from before, and a file whose end is zeros
        File.Delete(t["store/11.json"]); File.Copy(t["crashed.json"], t["store/11.json"]); var bytes = File.ReadAllBytes(t["part"]); Array.Clear(bytes, (int)safe, bytes.Length - (int)safe); File.WriteAllBytes(part, bytes); s.Requests.Clear(); s.SlowMs = 0;
        var next = new DownloadManager(); next.Keep(new DownloadStore(t["store"], 12, _ => false)); Until(() => next.Unfinished == 0, "complete"); Assert.EndsWith($"bytes={safe}-", s.Requests.First()); Assert.Equal(s.Files["/f000.bin"], File.ReadAllBytes(next.Jobs[0].Target!)); next.Close();
    }

    [Fact]
    public void A_damaged_or_foreign_list_touches_nothing_outside_the_chosen_folder()
    {
        using var t = new TempDir(); var mine = t.File("mine.part", "precious"); var to = t.Dir("to"); t.Dir("store"); int n = 0;
        SavedDownload Good() => new() { Url = "http://127.0.0.1:1/a.bin", Name = "a.bin", Folder = to, State = DownloadState.Paused };
        void Try(Action<SavedDownload> change, int expected) { var d = Good(); change(d); new DownloadStore(t["store"], ++n, _ => false).Save([d]); var m = new DownloadManager(); Assert.Equal(expected, m.Keep(new DownloadStore(t["store"], 999, _ => false))); foreach (var j in m.Jobs) m.Remove(j); m.Close(); Assert.Equal("precious", File.ReadAllText(mine)); }
        Try(_ => { }, 1); Try(d => d.Part = mine, 0); Try(d => d.Part = Path.Combine(to, @"..\mine.part"), 0); Try(d => d.Part = Path.Combine(to, "film.mkv"), 0); Try(d => d.Url = "file:///C:/x", 0); Try(d => d.Folder = "to", 0); Try(d => d.State = DownloadState.Completed, 0);
        Try(d => { d.IsDirectory = true; d.Target = Path.Combine(to, "S"); d.Made = [t.Path]; }, 0); Try(d => { d.IsDirectory = true; d.Target = Path.Combine(to, "S"); d.Left = [new("http://127.0.0.1:1/x", to, @"..\x", 1)]; }, 0);
        File.WriteAllText(t["store/77.json"], "[{nonsense"); Assert.Empty(new DownloadStore(t["store"], 999, _ => false).TakeOver());
    }

    [Theory]
    [InlineData("keep")] [InlineData("stop")] [InlineData("cancel")]
    public void Closing_the_window_continues_in_the_background_stops_for_now_or_stays(string choice)
    {
        using var t = new TempDir(); using var s = Server(2, 3_000_000, 20); t.File("here/mine.txt"); t.Dir("to");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false; w.NoTrayForTest = true; bool closed = false; w.Closed += (_, _) => closed = true;
            try
            {
                w.KeepDownloads(new DownloadStore(t["store"], 11, _ => true)); w.DropWeb(All(s), t["to"]); Sta.WaitUntil(() => w.Downloads.Jobs.Count == 2 && w.Downloads.Jobs.All(j => j.Done > 0), "running");
                w.CloseChoiceForTest = () => choice; w.Close();
                if (choice == "cancel") { Assert.False(closed); Assert.True(w.IsVisible); Assert.False(w.InBackground); return; }
                if (choice == "stop") { Assert.True(closed); Assert.True(File.Exists(t["store/11.json"])); Assert.Equal(2, Directory.GetFiles(t["to"], "*.part").Length); return; }
                Assert.False(closed); Assert.False(w.IsVisible); Assert.True(w.InBackground); Assert.Equal(2, w.Downloads.Active);

                // Fyltrix is started again meanwhile: this window comes back, with its downloads
                var answer = w.AnswerAsync("back from downloading"); Sta.WaitUntil(() => answer.IsCompleted, "answer"); Assert.Contains("\"Can\":true", answer.Result.Reply); answer.Result.After!(); Sta.WaitUntil(() => w.IsVisible && !w.InBackground, "back"); Assert.Equal(2, w.Downloads.Active);
                answer = w.AnswerAsync("back from downloading"); Sta.WaitUntil(() => answer.IsCompleted, "answer"); Assert.Contains("\"Can\":false", answer.Result.Reply); // it has a window

                w.Close(); Assert.True(w.InBackground); s.SlowMs = 0; Sta.WaitUntil(() => closed, "closes by itself when they are finished"); Assert.Equal(["f000.bin", "f001.bin"], WebFolderTests.Files(t["to"])); Assert.False(File.Exists(t["store/11.json"]));
            }
            finally { if (!closed) { w.CloseChoiceForTest = () => "stop"; w.Close(); } }
        });
    }
}
