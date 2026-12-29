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
        Assert.True(w.TabGhostShown);
        Key(w, System.Windows.Input.Key.Escape);
        Assert.False(w.TabGhostShown);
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
