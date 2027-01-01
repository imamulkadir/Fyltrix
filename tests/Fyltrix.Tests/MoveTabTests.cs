using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Core.Sharing;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>A tab gets a window of its own: it arrives as it was, or stays where it is.</summary>
[Collection("UI")]
public class MoveTabTests
{
    /// <summary>The window a tab moved to, here in the same process and off-screen.</summary>
    private static MainWindow? _arrived;

    private static void WithTabs(Action<TempDir, MainWindow> check, Func<string, bool>? open = null)
    {
        using var t = new TempDir();
        foreach (var n in new[] { "one", "two", "three" }) { t.File(n + "/a.txt"); t.File(n + "/b.txt"); }
        t.File("one/sub/deep.txt");
        var limit = MainWindow.MoveOutLimit;
        Sta.Run(() =>
        {
            AppSettings.Folder = t.Dir("_settings");
            WindowPlacement.OffscreenForTest = true;
            MainWindow.OpenMovedTabForTest = open ?? (file =>
            {
                var moved = MovedTab.Read(file)!;
                _arrived = new MainWindow(AppSettings.Load(), null, moved);
                Sta.ShowOffscreen(_arrived);
                moved.Arrived();
                return true;
            });
            var w = new MainWindow(new AppSettings { PreviewVisible = false, TrackRecent = false, Theme = ThemeMode.Dark, WindowWidth = 1200, OpenTabs = { t["one"], t["two"], t["three"] } }, null);
            Sta.ShowOffscreen(w);
            Sta.WaitUntil(() => w.View is { Items.Count: > 0 }, "listing");
            try { check(t, w); }
            finally
            {
                if (_arrived is { IsLoaded: true }) _arrived.Close();
                _arrived = null;
                if (w.IsLoaded) w.Close();
                (MainWindow.OpenMovedTabForTest, WindowPlacement.OffscreenForTest, MainWindow.MoveOutLimit) = (null, false, limit);
            }
        });
    }

    private static MenuItem Item(MainWindow w, int tab, string header) => w.TabMenuForTest(tab).Items.OfType<MenuItem>().Single(i => (string)i.Header == header);
    private static string[] Handovers() => Directory.GetFiles(Path.GetTempPath(), "Fyltrix-tab-*.json");

    [Fact]
    public void A_tab_arrives_with_both_folders_history_order_and_selection() => WithTabs((t, w) =>
    {
        var before = Handovers();
        w.View!.Navigate(t["one/sub"]);
        Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "deep.txt"), "sub");
        w.ToggleSides();
        w.View!.Navigate(t["two"]);
        Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "b.txt"), "two");
        w.View.SortBy(SortColumn.Name, ascending: false);
        w.View.SelectPaths(new[] { t["two/a.txt"], t["two/b.txt"] });
        w.MoveOutForTest(0, 100, 100);
        Sta.WaitUntil(() => w.TabCountForTest == 2, "the tab leaves");
        Assert.Equal(new[] { "two", "three" }, w.TabTitles);

        var there = _arrived!;
        Assert.True(there.IsForMovedTab);
        Assert.Equal(new[] { "sub  |  two" }, there.TabTitles);
        Sta.WaitUntil(() => there.ShownSides[1].SelectedItems.Count == 2, "the selection");
        Assert.True(there.SideHasFocusFrame(1));
        Assert.Equal(new[] { "b.txt", "a.txt" }, there.View!.Items.Select(i => i.Name));
        there.ShownSides[0].GoBack();
        Sta.WaitUntil(() => there.ShownSides[0].CurrentPath == t["one"], "back");
        Assert.Equal(before, Handovers());
        w.ReopenTab(); // it was moved, not closed
        Assert.Equal(2, w.TabCountForTest);
    });

    [Fact]
    public void Its_window_does_not_change_what_comes_back_at_the_next_start() => WithTabs((t, w) =>
    {
        w.MoveOutForTest(1, 100, 100);
        Sta.WaitUntil(() => w.TabCountForTest == 2, "the tab leaves");
        double width = w.Width; // less than asked for on a small screen
        w.Close();
        var there = _arrived!;
        Assert.True(there.IsLoaded);
        there.Width = 700;
        there.Settings.Favourites.Add(t["three"]);
        there.Close(); // last
        var saved = AppSettings.Load();
        Assert.Equal(new[] { t["one"], t["three"] }, saved.OpenTabs);
        Assert.Equal(width, saved.WindowWidth, 1.0);
        Assert.Contains(t["three"], saved.Favourites); // everything else is kept as usual
    });

    [Fact]
    public void A_window_that_does_not_open_leaves_the_tab()
    {
        var before = Handovers();
        WithTabs((t, w) =>
        {
            w.MoveOutForTest(0, 100, 100);
            Assert.Equal(3, w.TabCountForTest);
            Assert.Contains("could not be moved", w.OperationStatusForTest);
        }, _ => false);
        WithTabs((t, w) =>
        {
            MainWindow.MoveOutLimit = TimeSpan.FromMilliseconds(300);
            w.MoveOutForTest(0, 100, 100);
            Assert.False(Item(w, 0, "Move to new window").IsEnabled); // not twice
            Sta.WaitUntil(() => w.OperationStatusForTest.Contains("stays here"), "giving up");
            Assert.Equal(3, w.TabCountForTest);
            Assert.Equal(1, w.TabHeader(0).Opacity);
            Assert.True(Item(w, 0, "Move to new window").IsEnabled);
        }, _ => true);
        Assert.Equal(before, Handovers()); // too late now: a window that starts after all finds nothing
        Assert.Null(MovedTab.Read(Path.Combine(Path.GetTempPath(), "Fyltrix-tab-none.json")));
    }

    [Fact]
    public void Dragging_a_tab_far_out_of_the_row_moves_it_out() => WithTabs((t, w) =>
    {
        w.DragTabOutForTest(0, 20, 70); // a little below: still in the row
        Assert.False(w.TabGhostShown);
        w.DropTabForTest(false);
        w.DragTabOutForTest(0, 20, 200);
        Assert.True(w.StandInForTest); Assert.False(w.TabGhostShown); // the window itself, not a label
        Key(w, System.Windows.Input.Key.Escape);
        Assert.False(w.StandInForTest); Assert.False(w.TabGhostShown);
        Assert.Equal(1, w.TabHeader(0).Opacity);
        w.DropTabForTest(true);
        Assert.Equal(3, w.TabCountForTest);

        w.DragTabOutForTest(0, 20, 200);
        w.DropTabForTest(true);
        Assert.False(w.TabGhostShown);
        Sta.WaitUntil(() => w.TabCountForTest == 2, "the tab leaves");
        Assert.Equal(new[] { "one" }, _arrived!.TabTitles);
    });

    [Fact]
    public void Pinned_tabs_settings_and_the_only_tab_stay() => WithTabs((t, w) =>
    {
        w.PinTabForTest(0, true);
        Assert.False(Item(w, 0, "Move to new window").IsEnabled);
        w.DragTabOutForTest(0, 10, 300);
        Assert.False(w.TabGhostShown);
        w.DropTabForTest(true);
        w.OpenSettings(null);
        w.DragTabOutForTest(3, 10, 300);
        Assert.False(w.TabGhostShown);
        w.DropTabForTest(true);
        w.SettingsTab!.Close();
        w.PinTabForTest(0, false);
        while (w.TabCountForTest > 1) w.CloseTabForTest(0);
        Assert.False(Item(w, 0, "Move to new window").IsEnabled);
        Assert.Null(_arrived);
    });

    // ------------------------------------------------------------------ prepared while it is dragged

    /// <summary>The window is prepared in this process, as the other copy does it. <paramref name="seen"/>: shown, or ended without.</summary>
    private static void WithPreparing(Action<TempDir, MainWindow, List<bool>> check) => WithTabs((t, w) =>
    {
        var seen = new List<bool>();
        MainWindow.PrepareForTest = file => System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(() =>
        {
            if (MovedTab.Read(file) is not { } moved) { seen.Add(false); return; }
            Assert.Equal(Environment.ProcessId, moved.WaitsFor);
            var made = new MainWindow(AppSettings.Load(), null, moved);
            made.WhenLetGo(moved, shows => { seen.Add(shows); if (!shows) return; Sta.ShowOffscreen(_arrived = made); moved.Arrived(); });
        });
        try { check(t, w, seen); } finally { MainWindow.PrepareForTest = null; }
    });

    [Fact]
    public void Its_window_is_prepared_when_the_tab_leaves_the_row_and_appears_when_it_is_let_go() => WithPreparing((t, w, seen) =>
    {
        var before = Handovers();
        w.DragTabOutForTest(1, 20, 5); Assert.False(w.HasPreparedForTest); w.DropTabForTest(true);            // only put in order
        w.DragTabOutForTest(1, 20, 75); Assert.True(w.HasPreparedForTest); Assert.Null(_arrived); Assert.Single(Handovers().Except(before)); // on its way, not out yet
        Sta.DoEvents(300); Assert.Empty(seen);                                                                  // it waits
        w.DragTabOutForTest(1, 20, 300); w.DropTabForTest(true); Assert.False(w.HasPreparedForTest);
        Sta.WaitUntil(() => w.TabCountForTest == 2 && _arrived != null, "the tab leaves");
        Assert.Equal(new[] { true }, seen); Assert.Equal(new[] { "two" }, _arrived!.TabTitles); Assert.True(_arrived.IsVisible); Assert.Equal(before, Handovers()); // one window only
        Sta.WaitUntil(() => _arrived.View is { Items.Count: 2 }, "its files");
    });

    /// <summary>A picture of the new window follows the pointer, and stays where the tab is let go until the window itself is there.</summary>
    [Fact]
    public void A_picture_of_the_window_stands_in_until_it_is_there() => WithPreparing((t, w, seen) =>
    {
        w.DragTabOutForTest(1, 20, 75); Assert.False(w.StandInForTest); w.DragTabOutForTest(1, 20, 200); Assert.True(w.StandInForTest);
        w.DropTabForTest(false); Assert.False(w.StandInForTest); w.DragTabOutForTest(1, 20, 200); Assert.True(w.StandInForTest); // given up, and another time
        w.DropTabForTest(true); Assert.True(w.StandInForTest); Assert.Null(_arrived);                                                    // no gap after letting go
        Sta.WaitUntil(() => _arrived != null && w.TabCountForTest == 2, "the window"); Assert.False(w.StandInForTest);

        var picture = new StandInWindow(); picture.Picture((FrameworkElement)w.Content, "\uE8B7", "two", w.ActualWidth, w.ActualHeight);
        Assert.False(picture.ShowActivated); Assert.False(picture.ShowInTaskbar); Assert.False(picture.IsVisible);
        var brush = (System.Windows.Media.VisualBrush)((System.Windows.Shapes.Rectangle)((DockPanel)picture.Content).Children[1]).Fill;
        Assert.Same(w.Content, brush.Visual); Assert.Equal(MainWindow.TitleBarHeight, brush.Viewbox.Y); // all below the row of tabs
        picture.PutAway(); Assert.Null(((System.Windows.Shapes.Rectangle)((DockPanel)picture.Content).Children[1]).Fill); picture.Close();
    });

    [Theory] [InlineData("esc")] [InlineData("back")] [InlineData("joins")]
    public void A_prepared_window_that_isnt_needed_ends_unseen(string how) => WithPreparing((t, w, seen) =>
    {
        var before = Directory.GetFiles(Path.GetTempPath(), "Fyltrix-tab-*"); var titles = w.TabTitles.ToArray();
        w.DragTabOutForTest(0, 20, 300); Assert.True(w.HasPreparedForTest); Sta.DoEvents(200);
        if (how == "esc") { Key(w, System.Windows.Input.Key.Escape); w.DropTabForTest(true); }
        else if (how == "back") { w.DropTabForTest(false); }
        else { (CopyLink.OthersForTest, MainWindow.RowAtForTest) = (() => [1], (_, _) => 1); try { w.DragTabOutForTest(0, 20, 300); w.DropTabForTest(true); } finally { (CopyLink.OthersForTest, MainWindow.RowAtForTest) = (null, null); } } // nobody answers there: it stays
        Assert.False(w.HasPreparedForTest); Sta.WaitUntil(() => seen.Count == 1, "it ends"); Assert.False(seen[0]); Assert.Null(_arrived);
        Sta.WaitUntil(() => w.TabHeader(0).Opacity == 1, "the tab is as before", 9000); Assert.Equal(titles, w.TabTitles); Assert.Equal(before, Directory.GetFiles(Path.GetTempPath(), "Fyltrix-tab-*"));
    });

    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern nint CommandLineToArgvW(string line, out int count);
    [Fact]
    public void Arguments_arrive_as_they_were_and_a_quiet_start_starts()
    {
        foreach (var a in new[] { "plain", "two words", "", @"C:\folder\", @"C:\my folder\", "a\"b", @"x\""y z\\", "ä ✓" })
        {
            var all = CommandLineToArgvW("p.exe " + QuietStart.Quoted(a) + " end", out int count); Assert.Equal(3, count);
            Assert.Equal(a, System.Runtime.InteropServices.Marshal.PtrToStringUni(System.Runtime.InteropServices.Marshal.ReadIntPtr(all, IntPtr.Size)));
        }
        using var t = new TempDir(); var to = t["made here.txt"];
        using var p = QuietStart.Run(Path.Combine(Environment.SystemDirectory, "where.exe"), t.Path, "/q", "cmd.exe"); Assert.True(p.WaitForExit(10000));
        Assert.Throws<System.ComponentModel.Win32Exception>(() => QuietStart.Run(t["none.exe"], t.Path));
    }

    // ------------------------------------------------------------------ into another window

    /// <summary>A second window that answers as another copy does, over the real connection. It was opened for a tab, unless it is a normal one.</summary>
    private static void WithTwo(Action<TempDir, MainWindow, MainWindow, int> check, bool normal = false) => WithTabs((t, w) =>
    {
        int number = 700_000_000 + Random.Shared.Next(1_000_000);
        if (normal) { _arrived = new MainWindow(AppSettings.Load(), t["three"]); Sta.ShowOffscreen(_arrived); }
        else { w.MoveOutForTest(2, 100, 100); Sta.WaitUntil(() => w.TabCountForTest == 2, "a second window"); }
        var other = _arrived!; other.AnswerOtherCopies(number);
        Sta.WaitUntil(() => other.View is { Items.Count: > 0 }, "its listing");
        (CopyLink.OthersForTest, MainWindow.RowAtForTest) = (() => [number], (_, _) => null);
        try { check(t, w, other, number); }
        finally { (CopyLink.OthersForTest, MainWindow.RowAtForTest) = (null, null); }
    });

    [Fact]
    public void A_tab_joins_another_window_where_it_is_dropped() => WithTwo((t, w, other, number) =>
    {
        var before = Handovers();
        w.View!.Navigate(t["one/sub"]); Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "deep.txt"), "sub");
        w.JoinForTest(0, number, other.ScreenXOfTab(0, .2)); // left half of its tab: before it
        Sta.WaitUntil(() => w.TabCountForTest == 1, "the tab leaves");
        Assert.Equal(new[] { "sub", "three" }, other.TabTitles); Assert.Equal(new[] { "two" }, w.TabTitles); Assert.True(w.IsLoaded);
        Assert.Equal(t["one/sub"], other.View!.CurrentPath); Assert.Equal(before, Handovers());
        other.View.GoBack(); Sta.WaitUntil(() => other.View.CurrentPath == t["one"], "its history came along");
        Assert.True(other.IsGuestForTest); // the first window goes on and keeps the tabs for the next start
    });

    [Fact]
    public void While_it_is_dragged_the_other_window_shows_where_it_goes() => WithTwo((t, w, other, number) =>
    {
        MainWindow.RowAtForTest = (_, _) => number;
        w.DragTabForTest(0, 20, 60); Assert.True(w.TabGhostShown); // also at the same height: the windows stand side by side
        Sta.WaitUntil(() => other.JoinMarkForTest != null, "the line");
        Sta.DoEvents(700); Assert.NotNull(other.JoinMarkForTest);   // as long as the pointer is there
        Sta.Render(other, "tab-joins");
        Key(w, System.Windows.Input.Key.Escape); Assert.False(w.TabGhostShown); Sta.WaitUntil(() => other.JoinMarkForTest == null, "gone");
        w.DropTabForTest(true); Assert.Equal(2, w.TabCountForTest);
        w.DragTabForTest(0, 20, 60); w.DropTabForTest(true);
        Sta.WaitUntil(() => w.TabCountForTest == 1 && other.TabCountForTest == 2, "it joins"); Assert.Null(other.JoinMarkForTest);
        other.PinTabForTest(1, true); other.UpdateLayout();
        w.JoinForTest(0, number, other.ScreenXOfTab(0, .1)); Sta.WaitUntil(() => other.TabCountForTest == 3, "the last one"); Assert.Equal("two", other.TabTitles.ElementAt(1)); // behind the pinned one
    });

    [Theory] [InlineData(false)] [InlineData(true)]
    public void The_last_tab_takes_its_window_with_it_and_the_other_keeps_the_tabs(bool normal) => WithTwo((t, w, other, number) =>
    {
        bool closed = false; w.Closed += (_, _) => closed = true;
        while (w.TabCountForTest > 1) { int n = w.TabCountForTest; w.JoinForTest(0, number, other.ScreenXOfTab(other.TabCountForTest - 1, .9)); Sta.WaitUntil(() => w.TabCountForTest == n - 1, "one more"); }
        Assert.False(closed);
        w.JoinForTest(0, number, other.ScreenXOfTab(other.TabCountForTest - 1, .9)); Sta.WaitUntil(() => closed, "the empty window closes");
        Assert.True(other.IsLoaded); Assert.False(other.IsGuestForTest);
        var all = other.TabTitles.ToArray(); Assert.Equal(new[] { "one", "two", "three" }.Order(), all.Distinct().Where(n => n != "Desktop").Order()); // a normal window has the start folder, too
        other.Close(); Assert.Equal(all, AppSettings.Load().OpenTabs.Select(Path.GetFileName)); // for the next start
    }, normal);

    [Fact]
    public void A_window_that_cant_take_it_leaves_the_tab_where_it_is() => WithTwo((t, w, other, number) =>
    {
        var before = Handovers(); int tabs = w.TabCountForTest;
        other.IsEnabled = false; w.JoinForTest(0, number, 0); Sta.WaitUntil(() => w.OperationStatusForTest.Contains("can't take the tab"), "refused"); // a question is open there
        other.IsEnabled = true; w.JoinForTest(0, number + 1, 0); Sta.WaitUntil(() => w.OperationStatusForTest.Contains("didn't answer"), "no answer", 9000);
        Assert.Equal((tabs, 1, 1.0), (w.TabCountForTest, other.TabCountForTest, w.TabHeader(0).Opacity)); Assert.Equal(before, Handovers());
        MainWindow.RowAtForTest = (_, _) => number; w.PinTabForTest(0, true); w.DragTabOutForTest(0, 10, 300); Assert.False(w.TabGhostShown); w.DropTabForTest(true); Assert.Equal(tabs, w.TabCountForTest);
    });

    private static void Key(MainWindow w, Key key) =>
        w.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });

    [Fact]
    public void The_window_goes_under_the_pointer_and_stays_inside_the_screen()
    {
        var work = SystemParameters.WorkArea;
        foreach (var (x, y) in new[] { (300, 300), (-50000, -50000), (50000, 50000) })
        {
            var r = WindowPlacement.UnderPoint(x, y, 800, 500);
            Assert.True(r.Right > r.Left && r.Bottom > r.Top);
            if ((x, y) == (300, 300)) Assert.True(r.Left <= 300 && r.Top <= 300 && r.Right > 300);
        }
        var huge = WindowPlacement.UnderPoint(300, 300, 20000, 20000);
        Assert.True(huge.Right - huge.Left < 20000 && huge.Bottom - huge.Top < 20000);
    }

    // ------------------------------------------------------------------ shares, which each copy keeps to itself

    [Fact]
    public void Shares_of_another_running_copy_are_left_alone()
    {
        using var t = new TempDir();
        t.File("a.txt"); t.File("b.txt");
        var store = t["shares.json"];
        List<(string State, int Pid)> Stored() => JsonDocument.Parse(File.ReadAllText(store)).RootElement.EnumerateArray()
            .Select(e => (e.GetProperty("State").ToString(), e.GetProperty("ProcessId").GetInt32())).ToList();
        var running = ShareHost.IsRunning;
        try
        {
            using var first = new ShareHost(store, 0);
            first.Start(new[] { t["a.txt"] }, new ShareOptions { Lifetime = TimeSpan.FromHours(1), AllowLan = false });
            Assert.Equal(Environment.ProcessId, Stored().Single().Pid);

            var second = new ShareHost(store, 0);
            second.Dispose(); // only opened and closed: writes nothing
            Assert.Equal(Environment.ProcessId, Stored().Single().Pid);

            // as another process sees it
            File.WriteAllText(store, File.ReadAllText(store).Replace($"\"ProcessId\": {Environment.ProcessId}", "\"ProcessId\": 999999"));
            ShareHost.IsRunning = _ => true;
            second = new ShareHost(store, 0);
            Assert.Empty(second.Sessions); // not shown as paused
            second.Start(new[] { t["b.txt"] }, new ShareOptions { Lifetime = TimeSpan.FromHours(1), AllowLan = false });
            Assert.Equal(new[] { 999999, Environment.ProcessId }, Stored().Select(s => s.Pid));
            second.Dispose();
            Assert.Equal(new[] { 999999, 0 }, Stored().Select(s => s.Pid));

            ShareHost.IsRunning = _ => false; // that copy has crashed: now it can be resumed
            using var third = new ShareHost(store, 0);
            Assert.Equal(2, third.Sessions.Count(s => s.State == ShareState.Interrupted));
        }
        finally { ShareHost.IsRunning = running; }
    }
}
