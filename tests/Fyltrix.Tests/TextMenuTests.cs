using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>The right-click menu of the address bar and the other text boxes. Commands that would use the real clipboard are caught.</summary>
[Collection("UI")]
public class TextMenuTests
{
    private static MenuItem Item(ContextMenu m, string text) => m.Items.OfType<MenuItem>().Single(i => (string)i.Header == text);
    private static bool[] Enabled(ContextMenu m) => m.Items.OfType<MenuItem>().Select(i => i.IsEnabled).ToArray();
    private static void Close(ContextMenu m) { m.IsOpen = false; Sta.DoEvents(150); }

    /// <summary>Catches the clipboard commands of the box; <paramref name="canPaste"/> stands for text on the clipboard.</summary>
    private static List<string> Catch(TextBox box, Func<bool> canPaste)
    {
        var done = new List<string>();
        CommandManager.AddPreviewCanExecuteHandler(box, (_, e) => { if (e.Command == ApplicationCommands.Paste) { e.CanExecute = canPaste(); e.Handled = true; } });
        CommandManager.AddPreviewExecutedHandler(box, (_, e) =>
        {
            if (e.Command != ApplicationCommands.Cut && e.Command != ApplicationCommands.Copy && e.Command != ApplicationCommands.Paste) return;
            done.Add(((RoutedUICommand)e.Command).Name + ":" + box.SelectedText);
            e.Handled = true;
        });
        return done;
    }

    private static void WithAddress(Action<MainWindow, TextBox> check)
    {
        using var t = new TempDir();
        t.File("data/a.txt"); t.Dir("other");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["data"]);
            try
            {
                w.EditAddress();
                Sta.WaitUntil(() => w.AddressBox.IsKeyboardFocused, "address box");
                Sta.DoEvents(50);
                check(w, w.AddressBox);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Commands_are_available_exactly_when_they_can_do_something() => WithAddress((w, box) =>
    {
        bool clipboard = true;
        Catch(box, () => clipboard);
        bool[] Shown(Action prepare)
        {
            prepare();
            CommandManager.InvalidateRequerySuggested();
            var m = TextMenu.Open(box, byKeyboard: false);
            Sta.DoEvents(80);
            Assert.True(m.IsOpen);
            Assert.True(w.AddressEditing); // it used to end here, and everything was grey
            Assert.True(box.IsVisible);
            var state = Enabled(m);
            Close(m);
            return state;
        }
        void NothingToUndo() { box.IsUndoEnabled = false; box.IsUndoEnabled = true; }
        // Undo, Cut, Copy, Paste, Delete, Select all
        Assert.Equal(new[] { false, true, true, true, true, true }, Shown(() => { NothingToUndo(); box.Select(0, 3); }));
        Assert.Equal(new[] { false, false, false, true, false, true }, Shown(() => box.Select(2, 0)));
        Assert.Equal(new[] { false, true, true, false, true, true }, Shown(() => { clipboard = false; box.SelectAll(); }));
        Assert.Equal(new[] { false, false, false, true, false, true }, Shown(() => { clipboard = true; box.Text = ""; NothingToUndo(); }));
        Assert.True(Shown(() => box.SelectedText = "typed")[0]);
        box.IsReadOnly = true;
        box.Text = "text";
        var readOnly = Shown(box.SelectAll);                             // Cut, Copy, Paste (answered by this test), Select all
        Assert.Equal((4, false, true, true), (readOnly.Length, readOnly[0], readOnly[1], readOnly[3]));
        box.IsReadOnly = false;
    });

    [Fact]
    public void Selection_and_caret_survive_the_menu_and_the_commands_work_on_them() => WithAddress((w, box) =>
    {
        var done = Catch(box, () => true);
        box.Text = "one two three";
        box.Select(4, 3);
        var m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(80);
        Close(m);
        Assert.True(box.IsKeyboardFocused);
        Assert.Equal((4, 3), (box.SelectionStart, box.SelectionLength));

        foreach (var (text, expected) in new[] { ("Copy", "Copy:two"), ("Cut", "Cut:two"), ("Paste", "Paste:two") })
        {
            m = TextMenu.Open(box, byKeyboard: true);
            Sta.DoEvents(80);
            Sta.WaitUntil(() => Item(m, text).IsEnabled, text);
            ((RoutedCommand)Item(m, text).Command).Execute(null, Item(m, text).CommandTarget);
            Close(m);
            Assert.Equal(expected, done.Last());
        }
        m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(80);
        ((RoutedCommand)Item(m, "Select all").Command).Execute(null, Item(m, "Select all").CommandTarget);
        Close(m);
        Assert.Equal(box.Text, box.SelectedText);
        Assert.True(w.AddressEditing);

        // a second right-click while the menu is open
        box.Select(3, 0);
        m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(80);
        m.IsOpen = false;
        m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(300);
        Assert.True(w.AddressEditing);
        Close(m);
        Assert.Equal((3, 0), (box.CaretIndex, box.SelectionLength));
    });

    [Fact]
    public void Delete_takes_the_selected_text_and_Undo_brings_it_back() => Sta.Run(() =>
    {
        var box = new TextBox { Text = "one two three" };
        var window = new Window { Width = 400, Height = 200, Content = box };
        Sta.ShowOffscreen(window);
        try
        {
            void Do(string text)
            {
                var m = TextMenu.Build(box);
                Assert.True(Item(m, text).IsEnabled, text);
                ((RoutedCommand)Item(m, text).Command).Execute(null, box);
            }
            Catch(box, () => false); // nothing asks the real clipboard
            Assert.False(Item(TextMenu.Build(box), "Delete").IsEnabled); // it would take the next letter
            box.Select(4, 4);
            Do("Delete");
            Assert.Equal("one three", box.Text);
            Do("Undo");
            Assert.Equal("one two three", box.Text);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Going_elsewhere_from_the_menu_ends_the_edit_as_before() => WithAddress((w, box) =>
    {
        var m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(80);
        Close(m);
        Assert.True(w.AddressEditing);
        w.View!.List.Focus();
        Sta.WaitUntil(() => !w.AddressEditing, "edit ended");

        w.EditAddress();
        Sta.WaitUntil(() => box.IsKeyboardFocused, "address box");
        m = TextMenu.Open(box, byKeyboard: false);
        Sta.DoEvents(80);
        m.IsOpen = false;
        w.View.List.Focus();
        Sta.WaitUntil(() => !w.AddressEditing, "edit ended from the menu");
    });

    [Fact]
    public void Every_text_box_opens_this_menu_unless_it_has_its_own() => Sta.Run(() =>
    {
        var plain = new TextBox { Text = "abc" };
        var own = new TextBox { Text = "abc", ContextMenu = new ContextMenu() };
        var window = new Window { Width = 400, Height = 200, Content = new StackPanel { Children = { plain, own } } };
        Sta.ShowOffscreen(window);
        try
        {
            Assert.True(Opening(plain)); // handled: WPF's own menu doesn't come
            Sta.DoEvents(80);
            var menu = TextMenu.Of(plain, Keyboard.FocusedElement);
            if (menu != null) Close(menu);
            Assert.False(Opening(own));
        }
        finally { window.Close(); }
    });

    private static bool Opening(TextBox box)
    {
        var e = (ContextMenuEventArgs)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ContextMenuEventArgs));
        e.RoutedEvent = FrameworkElement.ContextMenuOpeningEvent;
        box.RaiseEvent(e);
        return e.Handled;
    }

    [Theory]
    [InlineData(ThemeMode.Dark)]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.System)]
    public void The_menu_has_the_colours_of_the_theme_and_is_readable(ThemeMode mode)
    {
        Sta.Run(() =>
        {
            Theme.Change(Application.Current, mode, ThemeColour.Blue, Density.Default);
            Window? window = null;
            try
            {
                var box = new TextBox { Text = "some text" };
                window = new Window { Width = 400, Height = 200, Content = box };
                Sta.ShowOffscreen(window);
                Catch(box, () => false);
                box.Select(0, 4);
                var m = TextMenu.Open(box, byKeyboard: true);
                Sta.DoEvents(120);
                var frame = VisualTree.FindDescendant<Border>(m)!;
                Assert.Equal(Theme.Brush("Bg2").Color, ((SolidColorBrush)frame.Background).Color);
                Assert.Equal(Theme.Brush("Line").Color, ((SolidColorBrush)frame.BorderBrush).Color);
                Assert.True(frame.CornerRadius.TopLeft > 0);
                foreach (var i in m.Items.OfType<MenuItem>())
                {
                    Assert.True(Contrast(((SolidColorBrush)i.Foreground).Color, Theme.Brush("Bg2").Color) >= 7, "readable");
                    var body = VisualTree.FindDescendant<Border>(i)!;
                    Assert.Equal(i.IsEnabled ? 1 : 0.4, i.Opacity * body.Opacity, 2);
                }
                Assert.True(Item(m, "Copy").IsEnabled);
                Assert.False(Item(m, "Paste").IsEnabled);
                Sta.Render(m, "textmenu-" + mode);
                Sta.Render(m, "textmenu-150-" + mode, 1.5);
                Close(m);
            }
            finally { window?.Close(); Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Default); }
        });
    }

    private static double Contrast(Color a, Color b)
    {
        static double L(Color c)
        {
            static double F(byte v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
        }
        double x = L(a), y = L(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
