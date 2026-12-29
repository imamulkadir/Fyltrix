using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Tabs and the sidebar without a mouse.</summary>
[Collection("UI")]
public class KeyboardAccessTests
{
    private static void WithWindow(Action<TempDir, MainWindow> check)
    {
        using var t = new TempDir();
        foreach (var n in new[] { "one", "two", "three" }) t.File(n + "/a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["one"], s => { s.Theme = ThemeMode.Dark; s.TrackRecent = false; s.RestoreTabs = false; s.Favourites = new() { t["one"], t["two"] }; });
            while (w.TabCountForTest > 1) w.CloseTabForTest(0);
            w.AddTabForTest(t["two"]);
            w.AddTabForTest(t["three"]);
            w.ActivateTabForTest(0);
            Sta.DoEvents(150);
            try { check(t, w); }
            finally { w.Settings.ConfirmCloseTabs = false; w.Close(); }
        });
    }

    private static ChromeRow Tab(MainWindow w, int i) => (ChromeRow)w.TabHeader(i);
    private static ChromeRow Row(MainWindow w, string name) => w.SidebarStops.First(r => MainWindow.RowName(r) == name);
    private static string Focused() => Keyboard.FocusedElement is ChromeRow r ? MainWindow.RowName(r) : Keyboard.FocusedElement?.GetType().Name ?? "nothing";

    /// <summary>The key arrives as in use: at the window first.</summary>
    private static bool Press(MainWindow w, Key key, ModifierKeys mods = ModifierKeys.None)
    {
        MainWindow.KeyModifiersForTest = mods;
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };
        ((UIElement?)Keyboard.FocusedElement ?? w).RaiseEvent(e);
        MainWindow.KeyModifiersForTest = null;
        return e.Handled;
    }

    [Fact]
    public void Ctrl_Tab_goes_through_the_tabs_in_both_directions() => WithWindow((t, w) =>
    {
        var seen = new List<string>();
        for (int i = 0; i < 4; i++) { Assert.True(Press(w, Key.Tab, ModifierKeys.Control)); seen.Add(Path.GetFileName(w.View!.CurrentPath)); }
        Assert.Equal(new[] { "two", "three", "one", "two" }, seen);
        Assert.True(Press(w, Key.Tab, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.Equal(t["one"], w.View!.CurrentPath);
    });

    [Fact]
    public void Arrows_move_along_the_tabs_and_Enter_opens_one() => WithWindow((t, w) =>
    {
        Assert.True(Tab(w, 0).Focus());
        Press(w, Key.Right); Press(w, Key.Right);
        Assert.Same(Tab(w, 2), Keyboard.FocusedElement);
        Press(w, Key.Right); // the last one
        Assert.Same(Tab(w, 2), Keyboard.FocusedElement);
        Assert.Equal(t["one"], w.View!.CurrentPath); // moving doesn't open
        Press(w, Key.Home);
        Assert.Same(Tab(w, 0), Keyboard.FocusedElement);
        Press(w, Key.End);
        Press(w, Key.Enter);
        Assert.Equal(t["three"], w.View!.CurrentPath);

        Tab(w, 0).Focus();
        Press(w, Key.Delete);
        Assert.Equal(new[] { "two", "three" }, w.TabTitles);
        Sta.WaitUntil(() => ReferenceEquals(Keyboard.FocusedElement, Tab(w, 0)), "the next tab has the keyboard");
        Assert.True(File.Exists(t["one/a.txt"]));
    });

    [Fact]
    public void The_sidebar_is_moved_through_opened_and_folded() => WithWindow((t, w) =>
    {
        Assert.True(Row(w, "[Favourites]").Focus());
        Press(w, Key.Down);
        Assert.Equal("one", Focused());
        Press(w, Key.Down);
        Assert.Equal("two", Focused());
        Press(w, Key.Left);
        Assert.Equal("[Favourites]", Focused());
        Press(w, Key.Left); // folds, and keeps the keyboard although the sidebar is drawn anew
        Assert.Contains("Favourites", w.Settings.CollapsedSections);
        Assert.Equal("[Favourites]", Focused());
        Assert.DoesNotContain(w.SidebarStops, r => MainWindow.RowName(r) == "two");
        Press(w, Key.Left); // already folded
        Assert.Contains("Favourites", w.Settings.CollapsedSections);
        Press(w, Key.Right);
        Assert.Empty(w.Settings.CollapsedSections);

        Row(w, "two").Focus();
        Press(w, Key.Enter);
        Assert.Equal(t["two"], w.View!.CurrentPath);
        Row(w, "one").Focus();
        int tabs = w.TabCountForTest;
        Press(w, Key.Enter, ModifierKeys.Control);
        Assert.Equal(tabs + 1, w.TabCountForTest);
    });

    [Fact]
    public void No_key_acts_on_the_selected_files_while_the_sidebar_or_a_tab_has_the_keyboard() => WithWindow((t, w) =>
    {
        int touched = 0;
        w.DeleteFilesForTest = (_, _, _) => { touched++; return true; };
        w.ConfirmPermanentDeleteForTest = _ => { touched++; return false; };
        w.View!.SelectPaths(new[] { t["one/a.txt"] });
        Sta.DoEvents(100);
        foreach (var row in new[] { Row(w, "two"), Row(w, "[Favourites]"), Tab(w, 1) })
        {
            row.Focus();
            Assert.Same(row, Keyboard.FocusedElement);
            foreach (var (key, mods) in new[] { (Key.Delete, ModifierKeys.Shift), (Key.X, ModifierKeys.Control), (Key.F2, ModifierKeys.None) })
                Press(w, key, mods);
            if (row.Tag != null) Press(w, Key.Delete);
        }
        Assert.Equal(0, touched);
        Assert.False(w.View.IsRenaming);
        Assert.Equal(new[] { "a.txt" }, w.View.SelectedItems.Select(i => i.Name));
        Row(w, "two").Focus();
        Press(w, Key.Escape); // back to the files, which stay selected
        Sta.WaitUntil(() => w.View.List.IsKeyboardFocusWithin, "the list has the keyboard");
        Assert.Single(w.View.SelectedItems);
        Assert.True(Press(w, Key.T, ModifierKeys.Control)); // tabs still open from anywhere
    });

    [Fact]
    public void A_screen_reader_can_name_and_press_them() => WithWindow((t, w) =>
    {
        var tab = UIElementAutomationPeer.CreatePeerForElement(Tab(w, 1));
        Assert.Equal(AutomationControlType.TabItem, tab.GetAutomationControlType());
        Assert.Contains("two", tab.GetName());
        Assert.True(tab.IsKeyboardFocusable());
        Assert.Contains("selected", UIElementAutomationPeer.CreatePeerForElement(Tab(w, 0)).GetItemStatus());
        ((IInvokeProvider)tab.GetPattern(PatternInterface.Invoke)).Invoke();
        Sta.WaitUntil(() => w.View!.CurrentPath == t["two"], "pressed");
        var section = UIElementAutomationPeer.CreatePeerForElement(Row(w, "[Favourites]"));
        Assert.Equal(("Favourites", "open"), (section.GetName(), section.GetItemStatus()));
        Assert.Equal(AutomationControlType.ListItem, UIElementAutomationPeer.CreatePeerForElement(Row(w, "two")).GetAutomationControlType());
    });

    [Fact]
    public void Tab_stops_once_at_the_tabs_and_once_at_the_sidebar() => WithWindow((t, w) =>
    {
        Tab(w, 0).Focus();
        var stops = new List<string>();
        for (int i = 0; i < 40; i++)
        {
            if (Keyboard.FocusedElement is not UIElement now) break;
            now.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            stops.Add(Keyboard.FocusedElement is ChromeRow r ? w.SidebarStops.Contains(r) ? "sidebar" : "tabs" : "other");
            if (stops[^1] == "tabs") break; // once around
        }
        Assert.Equal(1, stops.Count(s => s == "sidebar"));
        Assert.Equal("tabs", stops[^1]);
    });
}
