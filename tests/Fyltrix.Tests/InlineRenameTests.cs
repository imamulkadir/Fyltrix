using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Renaming in the list ends as in File Explorer, whatever the user does next; only Esc never renames. Events are raised in
/// the window: nothing is clicked or typed on the desktop.</summary>
[Collection("UI")]
public class InlineRenameTests
{
    private static void WithWindow(Action<TempDir, MainWindow> check, int tiles = 0)
    {
        using var t = new TempDir();
        t.File("data/a.txt", "a"); t.File("data/b.txt", "b"); t.File("data/c.txt", "c"); t.Dir("data/sub"); t.File("other/x.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["data"], s => { s.ViewTileSize = tiles; s.TrackRecent = false; });
            // the test window is never the active one, so Windows takes the keyboard from it at any moment; only one test is about that
            FolderView.BehindDialogForTest = true;
            try { check(t, w); }
            finally { FolderView.BehindDialogForTest = null; w.View?.CancelRename(); w.Settings.ConfirmCloseTabs = false; w.Close(); }
        });
    }

    /// <summary>F2 on a file, and a new name typed.</summary>
    private static TextBox Edit(MainWindow w, TempDir t, string name, string typed)
    {
        var view = w.View!;
        view.SelectPaths(new[] { t["data/" + name] });
        w.HandleFileShortcut(Key.F2, false, false);
        Sta.WaitUntil(() => view.RenameBox is { IsVisible: true }, "name box");
        view.RenameBox!.Text = typed;
        return view.RenameBox;
    }

    private static void Press(UIElement on, Key key) =>
        on.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

    /// <summary>Mouse down, as the window sees it first.</summary>
    private static void Click(UIElement on) =>
        on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });

    /// <summary>The same in the list: true if the window let the click through to it.</summary>
    private static bool ClickInList(MainWindow w, UIElement on)
    {
        bool reached = false;
        MouseButtonEventHandler see = (_, _) => reached = true;
        w.View!.PreviewMouseDown += see;
        try { Click(on); } finally { w.View.PreviewMouseDown -= see; }
        return reached;
    }

    private static void LoseFocus(TextBox box, IInputElement? to) =>
        box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, to) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });

    private static ListViewItem Row(MainWindow w, string name) =>
        (ListViewItem)w.View!.List.ItemContainerGenerator.ContainerFromItem(w.View.Items.Single(i => i.Name == name));

    private static void Listed(MainWindow w, params string[] names) =>
        Sta.WaitUntil(() => names.All(n => w.View!.Items.Any(i => i.Name == n)) && !w.View!.Items.Any(i => i.IsEditing), "list with " + string.Join(", ", names));

    [Theory]
    [InlineData(0)]
    [InlineData(96)]
    public void Enter_renames_and_Escape_never_does(int tiles) => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "renamed.txt");
        Press(box, Key.Enter);
        Press(box, Key.Enter);        // a second key, or losing the keyboard just after, does nothing more
        LoseFocus(box, null);
        Listed(w, "renamed.txt");
        Assert.Equal("a", File.ReadAllText(t["data/renamed.txt"]));
        Sta.WaitUntil(() => w.View!.SelectedItems.Select(i => i.Name).SequenceEqual(new[] { "renamed.txt" }), "renamed file selected");

        box = Edit(w, t, "b.txt", "never.txt");
        Press(box, Key.Escape);
        LoseFocus(box, null);
        Click(w.SidebarToggle);
        Sta.DoEvents(150);
        Assert.False(w.View!.IsRenaming);
        Assert.True(File.Exists(t["data/b.txt"]));
        Assert.False(File.Exists(t["data/never.txt"]));

        w.ToolbarForTest.Single(b => b.Id == "undo").Element.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); // exactly one step was recorded
        Assert.True(File.Exists(t["data/a.txt"]));
        Assert.False(w.UndoStack.CanUndo);
    }, tiles);

    [Fact]
    public void A_click_on_blank_space_or_anywhere_in_the_window_renames() => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "one.txt");
        Assert.True(ClickInList(w, box)); // inside the box: goes on
        Assert.True(w.View!.IsRenaming);

        Click(w.View.List);      // blank space
        Assert.True(File.Exists(t["data/one.txt"]));
        Listed(w, "one.txt");

        Edit(w, t, "one.txt", "two.txt");
        Click(w.SidebarRowElements[0]);
        Assert.True(File.Exists(t["data/two.txt"]));
        Listed(w, "two.txt");

        Edit(w, t, "two.txt", "three.txt");
        Click(w.ToolbarForTest.Single(b => b.Id == "tools").Element);
        Assert.True(File.Exists(t["data/three.txt"]));
    });

    [Fact]
    public void A_click_on_another_file_or_folder_renames_and_then_selects_it() => WithWindow((t, w) =>
    {
        foreach (var (from, to, clicked) in new[] { ("a.txt", "renamed.txt", "c.txt"), ("b.txt", "again.txt", "sub") })
        {
            Edit(w, t, from, to);
            var row = Row(w, clicked);
            Assert.True(ClickInList(w, row));
            w.View!.List.SelectedItem = row.DataContext; // what the row does with a real click
            Listed(w, to, clicked);
            Sta.DoEvents(700);                           // the list was read again, also by the folder watcher
            Assert.True(File.Exists(t["data/" + to]));
            Assert.Equal(clicked, Assert.Single(w.View.SelectedItems).Name);
        }
    });

    [Fact]
    public void A_command_right_after_the_click_acts_on_the_renamed_file() => WithWindow((t, w) =>
    {
        Edit(w, t, "a.txt", "renamed.txt");
        Click(w.ToolbarForTest.Single(b => b.Id == "copy").Element);
        // before the list has been read again
        Assert.Equal(t["data/renamed.txt"], Assert.Single(w.View!.SelectedItems).FullPath);
    });

    [Fact]
    public void Switching_tabs_renames_first_and_a_refused_name_waits_in_its_tab() => WithWindow((t, w) =>
    {
        w.AddTabForTest(t["other"]);
        int data = w.TabCountForTest - 2, other = w.TabCountForTest - 1;
        w.ActivateTabForTest(data);
        Edit(w, t, "a.txt", "renamed.txt");
        w.ActivateTabForTest(other);
        Assert.True(File.Exists(t["data/renamed.txt"]));

        w.ActivateTabForTest(data);
        Listed(w, "renamed.txt");
        Edit(w, t, "b.txt", "c.txt"); // taken
        w.ActivateTabForTest(other);
        Assert.Equal(t["other"], w.View!.CurrentPath);
        Assert.Contains("already exists", w.OperationStatusForTest);
        w.ActivateTabForTest(data);
        Assert.True(w.View!.IsRenaming);
        Assert.Equal("c.txt", w.View.RenameBox!.Text);
        Assert.Equal("b", File.ReadAllText(t["data/b.txt"]));
        w.View.RenameBox.Text = "free.txt";
        w.ActivateTabForTest(other);
        Assert.True(File.Exists(t["data/free.txt"]));
    });

    /// <summary>The right mouse button on something, down and up, as Windows sends them.</summary>
    private static void RightClick(UIElement on)
    {
        foreach (var e in new[] { Mouse.PreviewMouseDownEvent, Mouse.MouseDownEvent, Mouse.PreviewMouseUpEvent, Mouse.MouseUpEvent })
            on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = e });
        Sta.DoEvents(80);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(96)]
    public void A_right_click_in_the_name_is_about_the_text_and_elsewhere_about_the_file(int tiles) => WithWindow((t, w) =>
    {
        var opened = new List<object?>();
        bool watching = true;                                            // class handlers can't be taken away again
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((s, _) => { if (watching) opened.Add(((ContextMenu)s).PlacementTarget); }));
        try
        {
            var view = w.View!;
            var box = Edit(w, t, "a.txt", "renamed.txt");
            box.Select(2, 3);
            var inside = VisualTree.FindDescendants<FrameworkElement>(box).Last(); // where the letters are
            RightClick(inside);
            Assert.DoesNotContain(view.List, opened);                    // no Open, Delete, ... over the name
            Assert.True(view.IsRenaming);
            Assert.Equal(("renamed.txt", 2, 3), (box.Text, box.SelectionStart, box.SelectionLength));
            Assert.Equal("a.txt", Assert.Single(view.SelectedItems).Name);

            var asked = (ContextMenuEventArgs)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ContextMenuEventArgs));
            asked.RoutedEvent = FrameworkElement.ContextMenuOpeningEvent; // what WPF raises next
            box.RaiseEvent(asked);
            Sta.DoEvents(80);
            Assert.True(asked.Handled);
            Assert.Same(box, Assert.Single(opened));
            Assert.True(view.IsRenaming);
            Press(box, Key.Escape);
            Sta.DoEvents(80);

            opened.Clear();
            RightClick(Row(w, "b.txt"));                                 // not in a name: the file's menu, as before
            Assert.Same(view.List, Assert.Single(opened));
        }
        finally { watching = false; }
    }, tiles);

    [Theory]
    [InlineData(0)]
    [InlineData(96)]
    public void The_pointer_over_the_name_is_the_one_for_text(int tiles) => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "renamed.txt");
        box.SelectAll();
        var ask = new QueryCursorEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.QueryCursorEvent };
        VisualTree.FindDescendants<FrameworkElement>(box).Last().RaiseEvent(ask);
        Assert.Same(Cursors.IBeam, ask.Cursor);
    }, tiles);

    [Fact]
    public void Undo_in_the_name_never_brings_back_another_files_name() => WithWindow((t, w) =>
    {
        foreach (var name in new[] { "a.txt", "b.txt", "a.txt" })
        {
            var view = w.View!;
            view.SelectPaths(new[] { t["data/" + name] });
            w.HandleFileShortcut(Key.F2, false, false);
            Sta.WaitUntil(() => view.RenameBox is { IsVisible: true }, "name box");
            Sta.DoEvents(50);
            var box = view.RenameBox!;
            Assert.False(box.CanUndo);
            box.SelectedText = "typed";
            Assert.Equal("typed.txt", box.Text);
            Assert.True(box.Undo());
            Assert.Equal(name, box.Text);
            Assert.Equal(name, view.Items.Single(i => i.IsEditing).EditName);
            Press(box, Key.Escape);
            Sta.DoEvents(50);
        }
    });

    [Fact]
    public void Another_program_renames_but_a_dialog_or_the_boxs_own_menu_does_not() => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "renamed.txt");
        LoseFocus(box, new ContextMenu());           // right click in the box: Cut, Copy, Paste
        LoseFocus(box, new MenuItem());
        Sta.DoEvents(100);
        Assert.True(w.View!.IsRenaming);

        // behind a message of Fyltrix's own
        LoseFocus(box, null);
        w.LeaveRenames();
        Sta.DoEvents(100);
        Assert.True(w.View.IsRenaming);
        Assert.True(File.Exists(t["data/a.txt"]));

        FolderView.BehindDialogForTest = false;      // another program: both events come
        Keyboard.ClearFocus();
        w.LeaveRenames();
        Sta.WaitUntil(() => File.Exists(t["data/renamed.txt"]), "renamed");
        Listed(w, "renamed.txt");
        FolderView.BehindDialogForTest = true;

        // a refused name asks nothing while the user is in the other program; it is kept and marked
        box = Edit(w, t, "b.txt", "c.txt");
        FolderView.BehindDialogForTest = false;
        Keyboard.ClearFocus();
        w.LeaveRenames();
        Sta.DoEvents(150);
        Assert.True(w.View.IsRenaming);
        Assert.Equal("c.txt", box.Text);
        Assert.Equal(Theme.Brush("Danger").Color, ((SolidColorBrush)box.BorderBrush).Color);
        Assert.Contains("already exists", (string)box.ToolTip);
        box.Text = "c2.txt";
        Assert.Null(box.ToolTip); // corrected: no longer marked
    });

    [Theory]
    [InlineData("bad?.txt", "can't contain")]
    [InlineData("ends with dot.", "can't end")]
    [InlineData("C.TXT", "already exists")]
    public void A_refused_name_is_explained_and_stays_to_be_corrected(string name, string reason) => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", name);
        Press(box, Key.Enter);
        Assert.Contains(reason, Sta.TakeMessage());
        Assert.True(w.View!.IsRenaming);
        Assert.Equal(name, w.View.RenameBox!.Text);
        Assert.Equal("a", File.ReadAllText(t["data/a.txt"]));
        Assert.Equal("c", File.ReadAllText(t["data/c.txt"]));

        // a click elsewhere explains it again, and does nothing else
        Assert.False(ClickInList(w, Row(w, "b.txt")));
        Assert.Contains(reason, Sta.TakeMessage());
        Assert.Equal("a.txt", Assert.Single(w.View.SelectedItems).Name);
        Assert.False(w.UndoStack.CanUndo);

        w.View.RenameBox.Text = "good.txt";
        Press(w.View.RenameBox, Key.Enter);
        Assert.True(File.Exists(t["data/good.txt"]));
    });

    [Fact]
    public void A_file_in_use_keeps_its_name_and_the_typed_one() => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "renamed.txt");
        using (File.Open(t["data/a.txt"], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Press(box, Key.Enter);
            Assert.NotEmpty(Sta.TakeMessage());
            Assert.True(w.View!.IsRenaming);
            Assert.True(File.Exists(t["data/a.txt"]));
        }
        Press(w.View!.RenameBox!, Key.Enter); // free again
        Assert.Equal("a", File.ReadAllText(t["data/renamed.txt"]));
    });

    [Fact]
    public void Sorting_or_refreshing_goes_on_with_the_same_file() => WithWindow((t, w) =>
    {
        var view = w.View!;
        Edit(w, t, "b.txt", "half typed");
        view.SortBy(SortColumn.Name, ascending: false);
        Sta.WaitUntil(() => view.RenameBox is { IsVisible: true }, "box after sorting");
        Assert.Equal(("b.txt", "half typed"), (view.Items.Single(i => i.IsEditing).Name, view.RenameBox!.Text));

        File.WriteAllText(t["data/0 new.txt"], "");
        var refresh = view.Refresh();
        Sta.WaitUntil(() => refresh.IsCompleted && view.RenameBox is { IsVisible: true } && view.Items.Any(i => i.Name == "0 new.txt"), "box after refresh");
        Assert.Equal("half typed", view.RenameBox!.Text);
        view.RenameBox.Text = "done.txt";
        Press(view.RenameBox, Key.Enter);
        Assert.Equal("b", File.ReadAllText(t["data/done.txt"]));

        Listed(w, "done.txt");
        Edit(w, t, "c.txt", "lost.txt");
        File.Delete(t["data/c.txt"]);
        refresh = view.Refresh();
        Sta.WaitUntil(() => refresh.IsCompleted, "refresh");
        Assert.False(view.IsRenaming);
        Assert.Contains("no longer here", w.OperationStatusForTest);
    });

    [Fact]
    public void Leaving_the_folder_or_closing_the_tab_renames_first() => WithWindow((t, w) =>
    {
        Edit(w, t, "a.txt", "one.txt");
        w.View!.Navigate(t["other"]);
        Assert.True(File.Exists(t["data/one.txt"]));
        w.View.Navigate(t["data"]);
        Listed(w, "one.txt");

        Edit(w, t, "b.txt", "one.txt");                 // taken: stays here
        w.View.Navigate(t["other"]);
        Assert.Contains("already exists", Sta.TakeMessage());
        Assert.Equal(t["data"], w.View.CurrentPath);
        w.View.RenameBox!.Text = "two.txt";
        w.AddTabForTest(t["other"]);
        Assert.True(File.Exists(t["data/two.txt"]));
        w.ActivateTabForTest(w.TabCountForTest - 2);
        Listed(w, "two.txt");
        Edit(w, t, "c.txt", "three.txt");
        w.CloseTabForTest(w.TabCountForTest - 2);
        Assert.True(File.Exists(t["data/three.txt"]));
    });

    [Fact]
    public void Folders_extensions_case_and_empty_names_work_as_before() => WithWindow((t, w) =>
    {
        var box = Edit(w, t, "a.txt", "a.txt");
        Assert.Equal((0, 1), (box.SelectionStart, box.SelectionLength)); // the name without its extension
        Click(w.View!.List);
        Assert.False(w.View.IsRenaming);
        Assert.False(w.UndoStack.CanUndo);               // unchanged: nothing to undo
        Edit(w, t, "a.txt", "   ");
        Click(w.View.List);
        Assert.True(File.Exists(t["data/a.txt"]));
        Edit(w, t, "a.txt", "A.txt");
        Click(w.View.List);
        Assert.Contains("A.txt", Directory.GetFiles(t["data"]).Select(Path.GetFileName));
        box = Edit(w, t, "sub", "Sub folder.v2");
        Press(box, Key.Enter);
        Assert.True(Directory.Exists(t["data/Sub folder.v2"]));
    });
}
