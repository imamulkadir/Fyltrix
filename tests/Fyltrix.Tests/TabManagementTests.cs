using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Tabs in another order, pinned, and opened again; and where a drop would go.</summary>
[Collection("UI")]
public class TabManagementTests
{
    private static readonly string[] Names = { "one", "two", "three", "four" };

    private static void WithTabs(Action<TempDir, MainWindow> check)
    {
        using var t = new TempDir();
        foreach (var n in Names) t.File(n + "/" + n + ".txt");
        t.File("one/sub/deep.txt");
        Sta.Run(() =>
        {
            var w = Open(t, new AppSettings { OpenTabs = Names.Select(n => t[n]).ToList() });
            try { check(t, w); }
            finally { MainWindow.KeyModifiersForTest = null; if (w.IsLoaded) w.Close(); }
        });
    }

    private static MainWindow Open(TempDir t, AppSettings settings)
    {
        AppSettings.Folder = t.Dir("_settings");
        settings.PreviewVisible = false; settings.TrackRecent = false; settings.Theme = ThemeMode.Dark; settings.WindowWidth = 1200;
        var w = new MainWindow(settings, null);
        Sta.ShowOffscreen(w);
        Sta.WaitUntil(() => w.View is { Items.Count: > 0 }, "listing");
        return w;
    }

    private static void Key(MainWindow w, Key key, ModifierKeys mods)
    {
        MainWindow.KeyModifiersForTest = mods;
        w.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        MainWindow.KeyModifiersForTest = null;
    }

    private static MenuItem Item(ContextMenu m, string header) => m.Items.OfType<MenuItem>().Single(i => (string)i.Header == header);
    private static void Click(MenuItem i) => i.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    // ------------------------------------------------------------------ order

    [Fact]
    public void Dragging_a_tab_moves_it_and_keeps_what_it_shows() => WithTabs((t, w) =>
    {
        double width = w.TabHeader(0).Width;
        w.ActivateTabForTest(0);
        w.DragTabForTest(0, 20, 22);
        Assert.All(w.TabShifts, x => Assert.Equal(0, x)); // a click that shakes a little is no drag
        w.DragTabForTest(0, 20, 60, 20 + width * 1.6);
        Assert.Equal(new[] { width * 1.6, -width, -width, 0 }, w.TabShifts); // the others make room
        Assert.Equal(Names, w.TabTitles);
        w.DropTabForTest(keep: true);
        Assert.Equal(new[] { "two", "three", "one", "four" }, w.TabTitles);
        Assert.All(w.TabShifts, x => Assert.Equal(0, x));
        Assert.Equal(t["one"], w.View!.CurrentPath);

        w.DragTabForTest(3, width * 3.5, width * 3, -5000); // far beyond the end
        w.DropTabForTest(keep: true);
        Assert.Equal(new[] { "four", "two", "three", "one" }, w.TabTitles);
        w.Close();
        Assert.Equal(new[] { "four", "two", "three", "one" }.Select(n => t[n]), AppSettings.Load().OpenTabs);
    });

    [Fact]
    [Trait("Desktop", "Real")] // see tools/Test-OnOwnDesktop.ps1
    public void A_pressed_tab_holds_the_mouse_at_once_and_lets_it_go() => WithTabs((t, w) =>
    {
        // a quick drag is off the tab before the next mouse event arrives
        var header = w.TabHeader(1);
        MouseButtonEventArgs Button(RoutedEvent e) => new(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = e };
        header.RaiseEvent(Button(UIElement.MouseLeftButtonDownEvent));
        Assert.Same(header, Mouse.Captured);
        Assert.Equal(t["two"], w.View!.CurrentPath);
        header.RaiseEvent(Button(UIElement.MouseLeftButtonUpEvent));
        Assert.Null(Mouse.Captured);
        Assert.Equal(Names, w.TabTitles);
    });

    [Fact]
    public void Esc_puts_a_dragged_tab_back() => WithTabs((t, w) =>
    {
        w.DragTabForTest(0, 20, 60, 500);
        Assert.Contains(w.TabShifts, x => x != 0);
        Key(w, System.Windows.Input.Key.Escape, ModifierKeys.None);
        Assert.All(w.TabShifts, x => Assert.Equal(0, x));
        Assert.Equal(Names, w.TabTitles);
        w.DropTabForTest(keep: true); // the button is let go afterwards
        Assert.Equal(Names, w.TabTitles);
    });

    // ------------------------------------------------------------------ pinned

    [Fact]
    public void Pinned_tabs_stay_at_the_left_and_open() => WithTabs((t, w) =>
    {
        Click(Item(w.TabMenuForTest(2), "Pin tab"));
        w.PinTabForTest(3, true);
        Assert.Equal(new[] { "*three", "*four", "one", "two" }, w.TabTitles);
        Assert.InRange(w.TabHeader(0).Width, 56, 140);
        Assert.True(w.TabHeader(0).Width < w.TabHeader(2).Width);

        // the groups don't mix
        w.DragTabForTest(0, 10, 30, 5000); w.DropTabForTest(true);
        Assert.Equal(new[] { "*four", "*three", "one", "two" }, w.TabTitles);
        w.DragTabForTest(3, 500, 480, -5000); w.DropTabForTest(true);
        Assert.Equal(new[] { "*four", "*three", "two", "one" }, w.TabTitles);

        // only its own menu closes it
        w.ActivateTabForTest(0);
        Key(w, System.Windows.Input.Key.W, ModifierKeys.Control);
        w.CloseTabForTest(1);
        Assert.Equal(4, w.TabCountForTest);
        Assert.Contains("pinned", w.OperationStatusForTest);
        w.CloseOtherTabsForTest();
        Assert.Equal(new[] { "*four", "*three" }, w.TabTitles);
        Click(Item(w.TabMenuForTest(0), "Close tab"));
        Assert.Equal(new[] { "*three" }, w.TabTitles);
        Click(Item(w.TabMenuForTest(0), "Unpin tab"));
        Assert.Equal(new[] { "three" }, w.TabTitles);
    });

    [Fact]
    public void Pinned_tabs_open_at_every_start_even_when_their_folder_is_away()
    {
        using var t = new TempDir();
        foreach (var n in Names) t.File(n + "/" + n + ".txt");
        var away = t["not connected"];
        Sta.Run(() =>
        {
            var w = Open(t, new AppSettings { RestoreTabs = false, StartupFolder = t["four"], OpenTabs = { t["one"], away, t["two"] }, PinnedTabs = 2 });
            Assert.Equal(new[] { "*one", "*This PC", "four" }, w.TabTitles); // "two" wasn't pinned
            Assert.Equal(t["four"], w.View!.CurrentPath);
            w.Close();
            var saved = AppSettings.Load();
            Assert.Equal(new[] { t["one"], away, t["four"] }, saved.OpenTabs); // the missing one is not forgotten
            Assert.Equal(2, saved.PinnedTabs);

            saved.RestoreTabs = true;
            w = Open(t, saved);
            Assert.Equal(new[] { "*one", "*This PC", "four" }, w.TabTitles);
            w.TabViews[1].Navigate(t["two"]);
            w.TabViews[1].Navigate(FolderView.ThisPC);
            w.Close();
            Assert.Equal(FolderView.ThisPC, AppSettings.Load().OpenTabs[1]); // the user's own choice now
        });
    }

    // ------------------------------------------------------------------ closed

    /// <summary>As in a browser: the last tab takes the window with it, whichever way it is closed. It doesn't come back at the next start.</summary>
    [Theory]
    [InlineData("button")] [InlineData("keyboard")] [InlineData("settings")]
    public void Closing_the_last_tab_closes_the_window(string how) => WithTabs((t, w) =>
    {
        bool closed = false; w.Closed += (_, _) => closed = true; w.Settings.RestoreTabs = true;
        while (w.TabCountForTest > 1) { w.CloseTabForTest(0); Assert.False(closed); }
        if (how == "settings") { w.OpenSettings(null); w.CloseTabForTest(0); Assert.False(closed); Assert.Equal(1, w.TabCountForTest); }
        if (how == "keyboard") Key(w, System.Windows.Input.Key.W, ModifierKeys.Control);
        else w.CloseTabForTest(0);
        Assert.True(closed); Assert.Empty(AppSettings.Load().OpenTabs);
    });

    /// <summary>When something keeps the window open, the tab stays, and is kept for the next start as always.</summary>
    [Fact]
    public void The_last_tab_stays_when_the_window_is_kept_open() => WithTabs((t, w) =>
    {
        bool stay = true; w.Closing += (_, e) => e.Cancel |= stay; w.Settings.RestoreTabs = true;
        while (w.TabCountForTest > 1) w.CloseTabForTest(0);
        string folder = w.View!.CurrentPath; w.CloseTabForTest(0);
        Assert.Equal(1, w.TabCountForTest); Assert.Equal(folder, w.View!.CurrentPath);
        stay = false; w.Close(); Assert.Equal(new[] { folder }, AppSettings.Load().OpenTabs);
    });

    [Fact]
    public void A_closed_tab_comes_back_where_it_was_with_its_history() => WithTabs((t, w) =>
    {
        w.ActivateTabForTest(0);
        w.View!.Navigate(t["one/sub"]);
        Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "deep.txt"), "sub");
        w.CloseTabForTest(0);
        w.ActivateTabForTest(1);
        w.ToggleSides();
        w.View!.Navigate(t["four"]);
        w.CloseTabForTest(1);
        Assert.Equal(new[] { "two", "four" }, w.TabTitles);

        Key(w, System.Windows.Input.Key.T, ModifierKeys.Control | ModifierKeys.Shift);
        Assert.Equal(new[] { "two", "three  |  four", "four" }, w.TabTitles);
        Assert.Equal(new[] { t["three"], t["four"] }, w.ShownSides.Select(v => v.CurrentPath));
        Assert.True(w.SideHasFocusFrame(1));
        Click(Item(w.TabMenuForTest(0), "Reopen closed tab"));
        Assert.Equal(new[] { "sub", "two", "three  |  four", "four" }, w.TabTitles);
        w.View!.GoBack();
        Sta.WaitUntil(() => w.View.CurrentPath == t["one"], "back");
        Assert.False(Item(w.TabMenuForTest(0), "Reopen closed tab").IsEnabled);
        Key(w, System.Windows.Input.Key.T, ModifierKeys.Control | ModifierKeys.Shift); // nothing left: no new tab either
        Assert.Equal(4, w.TabCountForTest);
    });

    [Fact]
    public void A_closed_pinned_tab_comes_back_pinned_and_a_deleted_folder_is_passed_over() => WithTabs((t, w) =>
    {
        w.PinTabForTest(1, true);
        Click(Item(w.TabMenuForTest(0), "Close tab"));
        w.CloseTabForTest(2);
        Assert.Equal(new[] { "one", "three" }, w.TabTitles);
        Directory.Delete(t["four"], true);
        w.ReopenTab();
        Assert.Equal(new[] { "*two", "one", "three" }, w.TabTitles);
    });

    // ------------------------------------------------------------------ where a drop goes

    private static DragEventArgs Drag(RoutedEvent e, string[] files, UIElement over, Point at)
    {
        var data = new DataObject(DataFormats.FileDrop, files);
        var args = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.NonPublic | BindingFlags.Instance, null,
            new object[] { data, DragDropKeyStates.LeftMouseButton, DragDropEffects.Copy | DragDropEffects.Move, over, at }, null)!;
        args.RoutedEvent = e;
        over.RaiseEvent(args);
        return args;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(96)]
    public void The_folder_a_drop_would_go_into_is_highlighted(int size)
    {
        using var t = new TempDir();
        t.File("here/a.txt"); t.File("here/target/x.txt"); t.File("here/other/x.txt"); t.File("elsewhere/b.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["here"], s => { s.ViewTileSize = size; s.Theme = ThemeMode.Dark; });
            try
            {
                var v = w.View!;
                Sta.DoEvents(200);
                FileItem Item(string n) => v.Items.Single(i => i.Name == n);
                ListViewItem Row(string n) => (ListViewItem)v.List.ItemContainerGenerator.ContainerFromItem(Item(n));
                Border Face(string n) => (Border)Row(n).Template.FindName("Bd", Row(n));
                var inside = new Point(30, 12);
                var file = new[] { t["here/a.txt"] };

                Assert.Equal(DragDropEffects.Move, Drag(DragDrop.DragOverEvent, file, Row("target"), inside).Effects);
                Assert.Same(Item("target"), v.DropItemForTest);
                Assert.Equal((Color)ColorConverter.ConvertFromString(Theme.Colors["Drop"]), ((SolidColorBrush)Face("target").Background).Color);
                Assert.Equal((Color)ColorConverter.ConvertFromString(Theme.Colors["Accent"]), ((SolidColorBrush)Face("target").BorderBrush).Color);
                Assert.False(v.DropHereForTest);
                Sta.Render(w, "drop-into-folder-" + size);

                // on to the next one: only that is marked
                Drag(DragDrop.DragLeaveEvent, file, Row("target"), inside);
                Drag(DragDrop.DragEnterEvent, file, Row("other"), inside);
                Assert.Equal((false, true), (Item("target").IsDropTarget, Item("other").IsDropTarget));

                // over a file of the same folder nothing would happen; from elsewhere it goes into the folder shown
                Drag(DragDrop.DragOverEvent, file, Row("a.txt"), inside);
                Assert.Equal(((FileItem?)null, false), (v.DropItemForTest, v.DropHereForTest));
                Drag(DragDrop.DragOverEvent, new[] { t["elsewhere/b.txt"] }, Row("a.txt"), inside);
                Assert.Equal(((FileItem?)null, true), (v.DropItemForTest, v.DropHereForTest));
                Sta.Render(w, "drop-here-" + size);

                // a folder can't go into itself
                Assert.Equal(DragDropEffects.None, Drag(DragDrop.DragOverEvent, new[] { t["here/target"] }, Row("target"), inside).Effects);
                Assert.Null(v.DropItemForTest);

                // cancelled or left: nothing stays marked
                Drag(DragDrop.DragOverEvent, file, Row("target"), inside);
                Drag(DragDrop.DragLeaveEvent, file, Row("target"), inside);
                Assert.False(Item("target").IsDropTarget);
                Drag(DragDrop.DragOverEvent, file, Row("target"), inside);
                Drag(DragDrop.DropEvent, file, Row("target"), inside);
                Assert.False(Item("target").IsDropTarget);
                Sta.DoEvents(50);
                Sta.WaitUntil(() => w.DropTask.IsCompleted && File.Exists(t["here/target/a.txt"]), "dropped into the folder");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Tabs_render_pinned_and_while_moving() => WithTabs((t, w) =>
    {
        w.PinTabForTest(2, true);
        w.PinTabForTest(3, true);
        w.ActivateTabForTest(2);
        Sta.DoEvents(200);
        Sta.Render(w, "tabs-pinned", 2);
        double at = w.TabHeader(0).Width + w.TabHeader(1).Width + 20;
        w.DragTabForTest(2, at, at + 10, at + 90);
        Sta.Render(w, "tabs-moving", 2);
        w.DropTabForTest(false);
        double right = w.TabHeader(3).TranslatePoint(new Point(w.TabHeader(3).ActualWidth, 0), w).X;
        Assert.True(right < w.ActualWidth - 140, $"{right} of {w.ActualWidth}"); // clear of the window's buttons
    });
}
