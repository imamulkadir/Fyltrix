using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Two folders side by side: the side with the focus is the one every command acts on, and never the other.</summary>
[Collection("UI")]
public class TwoSidesTests
{
    private sealed class MemoryClipboard : IFileClipboard
    {
        internal IDataObject? Data;
        public IDataObject? Read() => Data;
        public System.Windows.Media.Imaging.BitmapSource? ReadImage() => null;
        public void Write(IDataObject data) => Data = data;
        public void Clear() => Data = null;
    }

    private static void WithTwo(Action<TempDir, MainWindow> check, Action<AppSettings>? configure = null)
    {
        using var t = new TempDir();
        t.File("left/a.txt", "a"); t.File("left/b.txt", "b"); t.File("left/sub/deep.txt", "d"); t.File("right/x.txt", "x"); t.File("right/y.txt", "y"); t.File("third/z.txt");
        var before = MainWindow.ClipboardFactory;
        MainWindow.ClipboardFactory = () => new MemoryClipboard();
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["left"], s => { s.Theme = ThemeMode.Dark; s.TrackRecent = false; s.RestoreTabs = false; configure?.Invoke(s); });
            while (w.TabCountForTest > 1) w.CloseTabForTest(0);
            try
            {
                w.ToggleSides();
                w.View!.Navigate(t["right"]);
                Listed(w, 1, "x.txt");
                check(t, w);
            }
            finally { MainWindow.KeyModifiersForTest = null; w.Settings.ConfirmCloseTabs = false; w.Close(); MainWindow.ClipboardFactory = before; }
        });
    }

    private static void Listed(MainWindow w, int side, string name) => Sta.WaitUntil(() => w.ShownSides.Count > side && w.ShownSides[side].Items.Any(i => i.Name == name), $"{name} on side {side}");
    private static void Click(MainWindow w, int side) => w.SideFrame(side).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent });
    private static void Press(MainWindow w, string id) => w.ToolbarForTest.Single(b => b.Id == id).Element.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static bool Enabled(MainWindow w, string id) => w.ToolbarForTest.Single(b => b.Id == id).Element.IsEnabled;
    private static void Key(MainWindow w, Key key, ModifierKeys mods = ModifierKeys.None)
    {
        MainWindow.KeyModifiersForTest = mods;
        w.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        MainWindow.KeyModifiersForTest = null;
    }
    private static string Address(MainWindow w, int side) => w.CrumbsOf(side).Crumbs[^1].Name;

    [Fact]
    public void Each_side_has_its_own_folder_address_and_history() => WithTwo((t, w) =>
    {
        Assert.Equal(new[] { t["left"], t["right"] }, w.ShownSides.Select(v => v.CurrentPath));
        Assert.True(w.SideHasFocusFrame(1));
        Assert.Equal("left  |  right", w.ActiveTabTitle);
        Assert.Equal(("left", "right"), (Address(w, 0), Address(w, 1)));

        Click(w, 0);
        Assert.True(w.SideHasFocusFrame(0));
        Assert.False(w.SideHasFocusFrame(1));
        Assert.Equal(t["left"], w.View!.CurrentPath);
        w.View.Navigate(t["left/sub"]);
        Listed(w, 0, "deep.txt");
        Assert.Equal(("sub", "right"), (Address(w, 0), Address(w, 1)));

        // Back on the right goes back there, and makes it the side in use
        w.BackOf(1).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Listed(w, 1, "a.txt");
        Assert.Equal(new[] { t["left/sub"], t["left"] }, w.ShownSides.Select(v => v.CurrentPath));
        Assert.True(w.SideHasFocusFrame(1));
        Assert.True(w.BackOf(0).IsEnabled);
        Assert.False(w.BackOf(1).IsEnabled);
    });

    [Fact]
    public void Copy_on_one_side_and_paste_on_the_other_with_the_usual_buttons() => WithTwo((t, w) =>
    {
        Click(w, 0);
        w.View!.SelectPaths(new[] { t["left/a.txt"] });
        Press(w, "copy");
        Click(w, 1);
        Sta.WaitUntil(() => Enabled(w, "paste"), "paste enabled");
        Press(w, "paste");
        Sta.WaitUntil(() => w.PasteTask.IsCompleted && File.Exists(t["right/a.txt"]), "pasted");
        Assert.True(File.Exists(t["left/a.txt"]));
        Listed(w, 1, "a.txt");

        // and moved back the other way, with the keyboard
        w.View!.SelectPaths(new[] { t["right/x.txt"] });
        Assert.True(w.HandleFileShortcut(System.Windows.Input.Key.X, true, false));
        Key(w, System.Windows.Input.Key.F6);
        Assert.True(w.SideHasFocusFrame(0));
        Sta.WaitUntil(() => Enabled(w, "paste"), "paste enabled on the left");
        Assert.True(w.HandleFileShortcut(System.Windows.Input.Key.V, true, false));
        Sta.WaitUntil(() => w.PasteTask.IsCompleted && File.Exists(t["left/x.txt"]) && !File.Exists(t["right/x.txt"]), "moved");
        Listed(w, 0, "x.txt");
        Sta.WaitUntil(() => w.ShownSides[1].Items.All(i => i.Name != "x.txt"), "gone from the right");
    });

    [Fact]
    public void Delete_and_rename_only_touch_the_side_with_the_focus() => WithTwo((t, w) =>
    {
        var deleted = new List<string>();
        w.DeleteFilesForTest = (paths, _, _) => { deleted.AddRange(paths); return true; };
        w.ShownSides[0].SelectPaths(new[] { t["left/a.txt"] });
        w.ShownSides[1].SelectPaths(new[] { t["right/x.txt"] });
        Sta.DoEvents(200);
        Assert.True(w.SideHasFocusFrame(1)); // selecting on the left by program doesn't take the focus
        w.HandleFileShortcut(System.Windows.Input.Key.Delete, false, false);
        Assert.Equal(new[] { t["right/x.txt"] }, deleted);
        Click(w, 0);
        w.HandleFileShortcut(System.Windows.Input.Key.Delete, false, false);
        Assert.Equal(new[] { t["right/x.txt"], t["left/a.txt"] }, deleted);
        FolderView.BehindDialogForTest = true;
        try
        {
            w.ShownSides[0].SelectPaths(new[] { t["left/b.txt"] });
            w.HandleFileShortcut(System.Windows.Input.Key.F2, false, false);
            Sta.WaitUntil(() => w.ShownSides[0].RenameBox is { IsVisible: true }, "name box");
            Assert.False(w.ShownSides[1].IsRenaming);
            w.ShownSides[0].CancelRename();
        }
        finally { FolderView.BehindDialogForTest = null; }
    });

    [Fact]
    public void Searching_one_side_leaves_the_other_alone() => WithTwo((t, w) =>
    {
        w.SearchOf(1).Text = "y";
        Click(w, 0); // before the filter's short wait is over
        Assert.Equal("y", w.ShownSides[1].Filter);
        Assert.Equal("", w.ShownSides[0].Filter);
        w.SearchOf(0).Text = "b";
        Sta.WaitUntil(() => w.ShownSides[0].Filter == "b", "filter on the left");
        Assert.Equal(("b", "y"), (w.SearchOf(0).Text, w.SearchOf(1).Text));
        w.ShownSides[1].Navigate(t["third"]); // its filter goes, the other stays
        Listed(w, 1, "z.txt");
        Assert.Equal(("b", ""), (w.SearchOf(0).Text, w.SearchOf(1).Text));
        Assert.True(w.SideHasFocusFrame(0));
    });

    [Fact]
    public void Typing_an_address_goes_there_on_its_own_side() => WithTwo((t, w) =>
    {
        Click(w, 0);
        w.EditAddress();
        Assert.True(w.AddressEditing);
        w.AddressBox.Text = t["third"];
        w.AddressBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, System.Windows.Input.Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });
        Listed(w, 0, "z.txt");
        Assert.Equal(t["right"], w.ShownSides[1].CurrentPath);
        // an address left half typed is dropped when the other side is used
        w.EditAddress();
        Click(w, 1);
        Assert.False(w.AddressEditing);
        Click(w, 0);
        Assert.False(w.AddressEditing);
    });

    [Fact]
    public void Back_to_one_side_keeps_the_one_in_use_and_remembers_the_other() => WithTwo((t, w) =>
    {
        Key(w, System.Windows.Input.Key.D, ModifierKeys.Control | ModifierKeys.Shift);
        Assert.Equal(t["right"], Assert.Single(w.ShownSides).CurrentPath);
        Assert.Equal("right", w.ActiveTabTitle);
        Assert.False(w.SideFrame(1).IsVisible);
        Assert.Equal("right", Address(w, 0));
        Press(w, "sides");
        Listed(w, 1, "a.txt");
        Assert.Equal(new[] { t["right"], t["left"] }, w.ShownSides.Select(v => v.CurrentPath));
        Key(w, System.Windows.Input.Key.F6);
        Key(w, System.Windows.Input.Key.D, ModifierKeys.Control | ModifierKeys.Shift);
        Assert.Equal(t["right"], Assert.Single(w.ShownSides).CurrentPath);
    });

    [Fact]
    public void Each_tab_has_one_or_two_sides_and_settings_none() => WithTwo((t, w) =>
    {
        w.OpenNewTab();
        Assert.Single(w.ShownSides);
        Assert.False(w.SideFrame(1).IsVisible);
        w.View!.Navigate(t["third"]);
        Listed(w, 0, "z.txt");
        w.ActivateTabForTest(0);
        Assert.Equal(new[] { t["left"], t["right"] }, w.ShownSides.Select(v => v.CurrentPath));
        Assert.True(w.SideHasFocusFrame(1)); // as it was left
        w.OpenSettings(null);
        Assert.Null(w.View);
        Assert.False(w.SideFrame(0).IsVisible);
        w.SettingsTab!.CloseWithoutAsking = true;
        w.SettingsTab.Close();
        w.ActivateTabForTest(0);
        Assert.True(w.SideFrame(1).IsVisible);
        w.CloseTabForTest(0);
        Assert.Equal(t["third"], Assert.Single(w.ShownSides).CurrentPath);
    });

    [Fact]
    public void Undo_and_refresh_work_while_settings_is_open() => WithTwo((t, w) =>
    {
        w.View!.SelectPaths(new[] { t["right/x.txt"] });
        Press(w, "copy");
        Click(w, 0);
        Sta.WaitUntil(() => Enabled(w, "paste"), "paste enabled");
        Press(w, "paste");
        Sta.WaitUntil(() => w.PasteTask.IsCompleted && File.Exists(t["left/x.txt"]), "pasted");
        w.OpenSettings(null);
        w.RefreshFoldersForTest(new[] { t["left"] }); // a transfer or an undo ends while Settings is shown
        w.SettingsTab!.CloseWithoutAsking = true;
        w.SettingsTab.Close();
    });

    [Fact]
    public void Both_folders_come_back_after_a_restart()
    {
        using var t = new TempDir();
        t.File("one/1.txt"); t.File("two/2.txt"); t.File("three/3.txt");
        Sta.Run(() =>
        {
            AppSettings.Folder = t.Dir("_settings");
            var w = new MainWindow(new AppSettings { PreviewVisible = false, OpenTabs = { t["one"], t["three"], t["one"] }, SecondFolders = { t["two"], null, t["gone"] }, SideSplit = .3, WindowWidth = 1300 }, null);
            Sta.ShowOffscreen(w);
            Listed(w, 1, "2.txt");
            Assert.Equal(new[] { t["one"], t["two"] }, w.ShownSides.Select(v => v.CurrentPath));
            Assert.InRange(w.SideFrame(0).ActualWidth / w.SideFrame(1).ActualWidth, .35, .5);
            w.ActivateTabForTest(2);
            Assert.Single(w.ShownSides); // the folder on its right is gone
            w.ActivateTabForTest(0);
            w.Close();
            var saved = AppSettings.Load();
            Assert.Equal(new[] { t["one"], t["three"], t["one"] }, saved.OpenTabs);
            Assert.Equal(new[] { t["two"], null, null }, saved.SecondFolders);
            Assert.InRange(saved.SideSplit, .28, .32);
        });
    }

    [Fact]
    public void Dropping_on_the_other_side_puts_the_files_there() => WithTwo((t, w) =>
    {
        w.DropFiles(w.ShownSides[0], new[] { t["right/x.txt"] }, w.ShownSides[0].CurrentPath, DragDropEffects.Move);
        Sta.DoEvents(50);
        Sta.WaitUntil(() => w.DropTask.IsCompleted && File.Exists(t["left/x.txt"]), "moved");
        Listed(w, 0, "x.txt");
        Sta.WaitUntil(() => w.ShownSides[0].SelectedItems.Any(i => i.Name == "x.txt"), "selected where it arrived");
        Sta.DoEvents(200);
        Assert.True(w.SideHasFocusFrame(1)); // the side it came from is still in use
    });

    [Fact]
    public void What_arrives_is_selected_even_when_the_folder_refreshes_at_that_moment() => WithTwo((t, w) =>
    {
        var view = w.View!;
        view.SelectPaths(new[] { t["right/x.txt"] });
        _ = view.Refresh(new[] { t["right/y.txt"] }); // after a paste or a drop
        var overtakes = view.Refresh();               // Windows reports the change
        Sta.WaitUntil(() => overtakes.IsCompleted, "the later listing");
        Assert.Equal(new[] { "y.txt" }, view.SelectedItems.Select(i => i.Name));
        view.SelectPaths(new[] { t["right/x.txt"] });
        var later = view.Refresh(); // asked for once, not for ever
        Sta.WaitUntil(() => later.IsCompleted, "another listing");
        Assert.Equal(new[] { "x.txt" }, view.SelectedItems.Select(i => i.Name));
    });

    [Fact]
    public void Every_column_is_in_view_unless_the_user_sized_the_name() => WithTwo((t, w) =>
    {
        w.Width = 1400;
        Sta.DoEvents(200);
        static double[] Widths(FolderView v) => ((GridView)v.List.View).Columns.Select(c => c.ActualWidth).ToArray();
        foreach (var v in w.ShownSides)
        {
            // on a small screen there isn't room for all: the name then stops at a width that can still be read
            double others = Widths(v).Skip(1).Sum(), room = v.List.ActualWidth;
            if (others + 150 + 32 <= room) Assert.True(others + Widths(v)[0] <= room, $"{Widths(v).Sum()} of {room}");
            else Assert.Equal(150, Widths(v)[0], 1.0);
        }
        var name = ((GridView)w.ShownSides[0].List.View).Columns[0];
        name.Width = 280;
        w.Width = 1000;
        Sta.DoEvents(200);
        Assert.Equal(280, name.Width);
        w.ToggleSides();
        Assert.Equal(300, Widths(w.View!)[0], 1.0); // the right one, never sized by the user
    });

    [Fact]
    public void Two_sides_fit_in_a_small_window() => WithTwo((t, w) =>
    {
        foreach (double width in new[] { 1300.0, 900, 640 })
        {
            w.Width = width;
            Sta.DoEvents(200);
            for (int side = 0; side < 2; side++)
            {
                var frame = w.SideFrame(side);
                var right = frame.TranslatePoint(new Point(frame.ActualWidth, 0), w).X;
                Assert.True(right <= w.ActualWidth + 1, $"side {side} ends at {right} of {width}");
                Assert.True(w.SearchOf(side).IsVisible);
            }
        }
    });
}
