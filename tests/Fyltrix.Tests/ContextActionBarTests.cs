using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>
/// The Windows 11-style icon row at the top of context menus: order, contents per context, the same commands as the
/// shortcuts, Shift+click permanent delete through the existing confirmation, customization and keyboard access.
/// In-memory clipboard, temporary folders, off-screen windows; nothing is deleted outside the test folder.
/// </summary>
[Collection("UI")]
public class ContextActionBarTests
{
    private static string[] Names(ContextMenu m) => ContextActionBar.Buttons(m).Select(AutomationProperties.GetName).ToArray();
    private static string?[] Headers(ContextMenu m) => MainWindowUiTests.AllItems(m).Select(i => i.Header as string).ToArray();

    private static void WithClipboard(Action<MemoryFileClipboard> test)
    {
        var previous = MainWindow.ClipboardFactory;
        var clipboard = new MemoryFileClipboard();
        MainWindow.ClipboardFactory = () => clipboard;
        try { test(clipboard); }
        finally { MainWindow.ClipboardFactory = previous; }
    }

    private static DataObject CopyOf(params string[] paths)
    {
        var list = new StringCollection(); list.AddRange(paths);
        var data = new DataObject(); data.SetFileDropList(list);
        data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(5)));
        return data;
    }

    private static void NotifyClipboard(MainWindow w) =>
        SendMessage(new System.Windows.Interop.WindowInteropHelper(w).Handle, 0x031D, IntPtr.Zero, IntPtr.Zero);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    [Fact]
    public void Item_menus_start_with_five_icons_in_order_and_the_background_menu_with_Paste_only()
    {
        using var t = new TempDir();
        t.File("a.txt", "a"); t.File("b.txt", "b"); t.Dir("folder");
        Sta.Run(() => WithClipboard(clipboard =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var view = w.View!;
                List<FileItem> Items(params string[] names) => view.Items.Where(i => names.Contains(i.Name)).ToList();
                // Something on the clipboard: all five icons.
                clipboard.Data = CopyOf(t["a.txt"]); NotifyClipboard(w);
                foreach (var selection in new[] { Items("a.txt"), Items("a.txt", "b.txt"), Items("folder"), Items("a.txt", "folder") })
                {
                    var menu = w.BuildContextMenu(view, selection);
                    Assert.Equal(new[] { "Cut", "Copy", "Paste", "Rename", "Delete" }, Names(menu));
                    // one row, the menu's first entry, followed by a separator; the old vertical entries are gone
                    var bar = Assert.IsType<MenuItem>(menu.Items[0]);
                    Assert.Equal(Orientation.Horizontal, ((StackPanel)bar.Header).Orientation);
                    Assert.IsType<Separator>(menu.Items[1]);
                    var headers = Headers(menu);
                    foreach (var moved in new[] { "Cut", "Copy", "Paste into folder", "Rename", "Delete" }) Assert.DoesNotContain(moved, headers);
                    Assert.Contains("Delete permanently", headers);   // still listed for keyboard users and discoverability
                    Assert.Contains("Open", headers);
                    Assert.Contains("Properties", headers);
                    foreach (var b in ContextActionBar.Buttons(menu))
                    {
                        Assert.True(b.Focusable && b.IsTabStop);
                        Assert.False(string.IsNullOrWhiteSpace(b.ToolTip as string));
                        Assert.Equal(b.ToolTip, AutomationProperties.GetHelpText(b));
                    }
                }
                Assert.True(MainWindowUiTests.Action(w.BuildContextMenu(view, Items("a.txt")), "Paste").IsEnabled);
                var background = w.BuildContextMenu(view, new List<FileItem>());
                Assert.Equal(new[] { "Paste" }, Names(background));          // the background: Paste only
                Assert.True(MainWindowUiTests.Action(background, "Paste").IsEnabled);
                Assert.Contains("New folder", Headers(background));
                Assert.DoesNotContain("Paste", Headers(background));

                // Nothing to paste: no Paste icon at all (as in Windows 11), and no row on the background.
                clipboard.Data = null; NotifyClipboard(w);
                var single = w.BuildContextMenu(view, Items("a.txt"));
                Assert.Equal(new[] { "Cut", "Copy", "Rename", "Delete" }, Names(single));
                Assert.True(MainWindowUiTests.Action(single, "Cut").IsEnabled);
                Assert.Equal(new[] { "Cut", "Copy", "Rename", "Delete" }, Names(w.BuildContextMenu(view, Items("folder"))));
                var emptyBackground = w.BuildContextMenu(view, new List<FileItem>());
                Assert.Empty(ContextActionBar.Buttons(emptyBackground));
                Assert.Equal("New folder", (emptyBackground.Items[0] as MenuItem)?.Header as string); // no orphaned separator
            }
            finally { w.Close(); }
        }));
    }

    [Fact]
    public void Icons_run_the_existing_commands_and_paste_goes_into_a_selected_folder()
    {
        using var t = new TempDir();
        var src = t.Dir("src"); var dest = t.Dir("work");
        var file = t.File("src/doc.txt", "doc");
        t.Dir("work/inbox"); t.File("work/keep.txt", "k");
        Sta.Run(() => WithClipboard(clipboard =>
        {
            var w = MainWindowUiTests.OpenWindow(t, dest);
            try
            {
                var view = w.View!;
                List<FileItem> Items(params string[] names) => view.Items.Where(i => names.Contains(i.Name)).ToList();
                // Copy icon puts the selection on the clipboard (same as Ctrl+C). Right-clicking selects the item first.
                view.SelectPaths(new[] { t["work/keep.txt"] });
                MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, Items("keep.txt")), "Copy"));
                Assert.Equal(new[] { t["work/keep.txt"] }, (string[])clipboard.Data!.GetData(DataFormats.FileDrop));

                // Paste on a folder pastes into that folder, not into the folder shown.
                clipboard.Data = CopyOf(file); NotifyClipboard(w);
                var onFolder = w.BuildContextMenu(view, Items("inbox"));
                Assert.Contains("inbox", MainWindowUiTests.Action(onFolder, "Paste").ToolTip as string);
                MainWindowUiTests.Press(MainWindowUiTests.Action(onFolder, "Paste"));
                Sta.WaitUntil(() => w.PasteTask.IsCompleted, "paste into folder");
                Assert.True(File.Exists(t["work/inbox/doc.txt"]));
                Assert.False(File.Exists(t["work/doc.txt"]));

                // Paste on a file (and on the background) pastes into the folder shown.
                MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, Items("keep.txt")), "Paste"));
                Sta.WaitUntil(() => w.PasteTask.IsCompleted, "paste here");
                Assert.True(File.Exists(t["work/doc.txt"]));
                Assert.True(File.Exists(file)); // copied, never moved
            }
            finally { w.Close(); }
        }));
    }

    [Fact]
    public void Delete_icon_recycles_and_Shift_click_deletes_permanently_only_after_confirmation()
    {
        using var t = new TempDir();
        t.File("one.txt", "1"); t.File("two.txt", "2");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            var saved = ContextActionBar.Modifiers;
            var deletes = new List<(string[] Paths, bool Permanent)>();
            int confirmations = 0; bool answer = false;
            try
            {
                w.DeleteFilesForTest = (paths, permanent, _) => { deletes.Add((paths.ToArray(), permanent)); return true; };
                w.ConfirmPermanentDeleteForTest = _ => { confirmations++; return answer; };
                var view = w.View!;
                var sel = view.Items.Where(i => i.Name is "one.txt" or "two.txt").ToList();
                view.SelectPaths(sel.Select(i => i.FullPath));

                ContextActionBar.Modifiers = () => ModifierKeys.None;
                MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, view.SelectedItems), "Delete"));
                var normal = Assert.Single(deletes);
                Assert.False(normal.Permanent);                    // Recycle Bin
                Assert.Equal(2, normal.Paths.Length);
                Assert.Equal(0, confirmations);

                // Shift held at the click: the existing permanent-delete path, which asks first; declining deletes nothing.
                deletes.Clear();
                ContextActionBar.Modifiers = () => ModifierKeys.Shift;
                view.SelectPaths(sel.Select(i => i.FullPath));
                MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, view.SelectedItems), "Delete"));
                Assert.Equal(1, confirmations);
                Assert.Empty(deletes);
                answer = true;
                MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, view.SelectedItems), "Delete"));
                Assert.Equal(2, confirmations);
                Assert.True(Assert.Single(deletes).Permanent);
            }
            finally { ContextActionBar.Modifiers = saved; w.DeleteFilesForTest = null; w.ConfirmPermanentDeleteForTest = null; w.Close(); }
        });
    }

    [Fact]
    public void Hidden_actions_are_left_out_and_menus_without_them_have_no_row()
    {
        using var t = new TempDir();
        t.File("a.txt", "a");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var view = w.View!;
                var sel = view.Items.Where(i => i.Name == "a.txt").ToList();
                w.Settings.HiddenMenuActions.Add("delete");
                Assert.Equal(new[] { "Cut", "Copy", "Rename" }, Names(w.BuildContextMenu(view, sel))); // (nothing to paste)
                w.Settings.HiddenMenuActions.AddRange(new[] { "cut", "copy", "paste", "rename" });
                var menu = w.BuildContextMenu(view, sel);
                Assert.Empty(ContextActionBar.Buttons(menu));
                Assert.IsNotType<Separator>(menu.Items[0]); // no orphaned separator
                Assert.Equal("Open", (menu.Items[0] as MenuItem)?.Header as string);
            }
            finally { w.Settings.HiddenMenuActions.RemoveAll(id => id is "delete" or "cut" or "copy" or "paste" or "rename"); w.Close(); }
        });
    }

    [Fact]
    public void Icons_are_keyboard_and_screen_reader_buttons_and_invoking_one_closes_the_menu_first()
    {
        using var t = new TempDir();
        t.File("a.txt", "a");
        Sta.Run(() => WithClipboard(clipboard =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            ContextMenu? menu = null;
            try
            {
                var view = w.View!;
                view.SelectPaths(new[] { t["a.txt"] });
                menu = w.BuildContextMenu(view, view.SelectedItems);
                menu.PlacementTarget = view;
                menu.IsOpen = true;
                Sta.DoEvents(150);
                var buttons = ContextActionBar.Buttons(menu);
                // Each icon is a real button for UI Automation (name, help text, Invoke), reachable with Tab.
                Assert.All(buttons, b =>
                {
                    var peer = new ButtonAutomationPeer(b);
                    Assert.False(string.IsNullOrEmpty(peer.GetName()));
                    Assert.Equal(b.IsEnabled, peer.IsKeyboardFocusable()); // a disabled icon (Paste with nothing to paste) is skipped
                    Assert.Equal(b.IsEnabled, peer.IsEnabled());
                    Assert.Equal(AutomationControlType.Button, peer.GetAutomationControlType());
                });
                Assert.Equal(ContextActionBar.AutomationName, AutomationProperties.GetName((MenuItem)menu.Items[0]));
                // Enter/Space on a focused button = Invoke: the menu closes, then the command runs (Copy).
                ((IInvokeProvider)new ButtonAutomationPeer(buttons[1]).GetPattern(PatternInterface.Invoke)!).Invoke();
                Sta.DoEvents(100);
                Assert.False(menu.IsOpen);
                Assert.Equal(new[] { t["a.txt"] }, (string[])clipboard.Data!.GetData(DataFormats.FileDrop));
            }
            finally { if (menu != null) menu.IsOpen = false; w.Close(); }
        }));
    }
}
