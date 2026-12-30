using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Shortcuts: the same as before for everyone who changes nothing, and what the user chose for the others.</summary>
[Collection("UI")]
public class ShortcutTests
{
    private const ModifierKeys C = ModifierKeys.Control, S = ModifierKeys.Shift, A = ModifierKeys.Alt;

    /// <summary>What 0.1.17 and the tab work after it did, in the order the window asked (with a folder, in the file list, one side).</summary>
    private static string? Before(Key key, bool ctrl, bool shift, bool alt)
    {
        if (ctrl && key == Key.T) return shift ? "Reopen closed tab" : "New tab";
        if (ctrl && key == Key.W) return "Close tab";
        if (ctrl && key == Key.Tab || ctrl && !shift && key >= Key.D1 && key <= Key.D9) return "fixed";
        if (ctrl && shift && key switch { Key.D1 => "Extra large icons", Key.D2 => "Large icons", Key.D3 => "Medium icons", Key.D4 => "Small icons", Key.D6 => "Details", _ => null } is { } view) return view + " (this folder)";
        if ((ctrl && key == Key.L) || (alt && key == Key.D) || key == Key.F4 && !alt) return "Focus address bar";
        if ((ctrl && key == Key.F) || key == Key.F3 || (ctrl && key == Key.E)) return "Search this folder";
        if (alt && key == Key.Left || key == Key.BrowserBack) return "Back";
        if (alt && key == Key.Right || key == Key.BrowserForward) return "Forward";
        if (alt && key == Key.Up) return "Up one level";
        if (key == Key.F5) return "Refresh";
        if (ctrl && shift && key == Key.D) return "Two folders side by side";
        if (key == Key.F6 && !ctrl && !alt) return "Go to the other side";
        if (ctrl && shift && key == Key.P) return "Command palette";
        if (ctrl && key == Key.P) return "Show preview pane";
        if (ctrl && shift && key == Key.N) return "New folder";
        if (ctrl && !shift && key == Key.C) return "Copy";
        if (ctrl && key == Key.X) return "Cut";
        if (ctrl && key == Key.V) return "Paste";
        if (ctrl && key == Key.D) return "Compare files";
        if (key == Key.F2) return "Rename";
        if (key == Key.Delete) return shift ? "Delete permanently" : "Delete to Recycle Bin";
        if (key == Key.Space && !ctrl) return "Quick view";
        if (ctrl && shift && key == Key.C) return "Copy path";
        if (ctrl && key == Key.Z) return "Undo";
        if (ctrl && key == Key.H) return "Show hidden files";
        if (key == Key.Back) return "Up one level";
        if (alt && key == Key.Enter) return "Properties";
        return null;
    }

    [Fact]
    public void Every_key_does_what_it_did_as_long_as_nothing_is_chosen()
    {
        var different = new List<string>();
        int compared = 0;
        foreach (var key in Enum.GetValues<Key>().Distinct())
            for (int m = 0; m < 8; m++)
            {
                bool ctrl = (m & 1) != 0, shift = (m & 2) != 0, alt = (m & 4) != 0;
                var mods = (ctrl ? C : 0) | (shift ? S : 0) | (alt ? A : 0);
                var before = Before(key, ctrl, shift, alt);
                if (before == "fixed") before = null; // these are not in the table
                var now = ShortcutMap.Default.Find(key, mods);
                compared++;
                if (before == now) continue;
                if (ctrl && alt && now == null) continue;                                   // AltGr types a character: intended
                if (key == Key.F && mods == (C | S) && now == "Advanced search…") continue; // the menus always said so
                different.Add($"{mods} {key}: {before ?? "nothing"} -> {now ?? "nothing"}");
            }
        Assert.True(different.Count == 0, string.Join("\n", different));
        Assert.True(compared > 1300, compared.ToString());
    }

    [Fact]
    public void Defaults_are_sound()
    {
        var all = ShortcutMap.Commands.SelectMany(c => c.Defaults.Select(g => (c.Id, Gesture: g))).ToList();
        Assert.Equal(all.Count, all.Select(x => x.Gesture).Distinct().Count());
        foreach (var (id, g) in all)
        {
            Assert.Equal(g, Gesture.Parse(g.Saved));
            Assert.Null(g.NotAllowed());
            Assert.Equal(id, ShortcutMap.Default.Exact(g));
        }
        Assert.Equal(new[] { "Ctrl+Shift+N", "Del", "Alt+Left", "Alt+Enter", "Ctrl+Shift+1", "F2" },
            new[] { "New folder", "Delete to Recycle Bin", "Back", "Properties", "Extra large icons (this folder)", "Rename" }.Select(ShortcutMap.Default.Text));
        // saved in settings: never change or reuse one
        Assert.Contains("Focus address bar", ShortcutMap.Commands.Select(c => c.Id));
        Assert.Equal(57, ShortcutMap.Commands.Count);
    }

    [Fact]
    public void A_choice_replaces_the_default_and_takes_keys_from_another_command()
    {
        var map = new ShortcutMap(new Dictionary<string, string> { ["Show hidden files"] = "Ctrl+R", ["Compare folders…"] = "Ctrl+D", ["Go to the other side"] = "", ["Tags…"] = "Ctrl+Shift+X" });
        Assert.Equal("Show hidden files", map.Find(Key.R, C));
        Assert.Null(map.Find(Key.H, C));
        Assert.Equal("Compare folders…", map.Find(Key.D, C));
        Assert.Null(map.Text("Compare files"));
        Assert.Null(map.Find(Key.F6, 0));
        Assert.Equal("Tags…", map.Find(Key.X, C | S)); // no longer a cut
        Assert.Equal("Cut", map.Find(Key.X, C));
        Assert.Null(map.Find(Key.R, C | S)); // a chosen shortcut is exact

        // damaged, forbidden, of another version, or twice the same: the default, never a crash
        map = new ShortcutMap(new Dictionary<string, string> { ["Show hidden files"] = "Ctrl+", ["Compare files"] = "5", ["Show preview pane"] = "Ctrl+Alt+X", ["Command palette"] = "Q", ["Of the future"] = "Ctrl+J", ["Tags…"] = "Ctrl+J", ["Folder sizes…"] = "Ctrl+J" });
        Assert.Equal(new[] { "Ctrl+H", "Ctrl+D", "Ctrl+P", "Ctrl+Shift+P" }, new[] { "Show hidden files", "Compare files", "Show preview pane", "Command palette" }.Select(map.Text));
        Assert.Equal("Tags…", map.Find(Key.J, C));
        Assert.Null(map.Text("Folder sizes…"));
    }

    /// <summary>The owner's decision: the usual Windows shortcuts stay as they are, also when the settings file says otherwise.</summary>
    [Fact]
    public void Windows_shortcuts_can_not_be_changed_or_taken()
    {
        var expected = new Dictionary<string, string>
        {
            ["Ctrl+C"] = "Copy", ["Ctrl+X"] = "Cut", ["Ctrl+V"] = "Paste", ["Ctrl+Z"] = "Undo", ["F2"] = "Rename", ["Delete"] = "Delete to Recycle Bin", ["Shift+Delete"] = "Delete permanently",
            ["Ctrl+Shift+N"] = "New folder", ["Ctrl+Shift+C"] = "Copy path", ["Alt+Return"] = "Properties", ["Alt+Left"] = "Back", ["Alt+Right"] = "Forward", ["Alt+Up"] = "Up one level", ["Back"] = "Up one level",
            ["F5"] = "Refresh", ["Ctrl+L"] = "Focus address bar", ["Alt+D"] = "Focus address bar", ["F4"] = "Focus address bar", ["Ctrl+F"] = "Search this folder", ["Ctrl+E"] = "Search this folder", ["F3"] = "Search this folder",
            ["Ctrl+T"] = "New tab", ["Ctrl+W"] = "Close tab", ["Ctrl+Shift+D1"] = "Extra large icons (this folder)", ["Ctrl+Shift+D2"] = "Large icons (this folder)", ["Ctrl+Shift+D3"] = "Medium icons (this folder)",
            ["Ctrl+Shift+D4"] = "Small icons (this folder)", ["Ctrl+Shift+D6"] = "Details (this folder)",
        };
        Assert.Equal(expected.Count, ShortcutMap.Commands.Where(c => c.IsWindows).Sum(c => c.Defaults.Length));
        foreach (var (keys, id) in expected)
        {
            var g = Gesture.Parse(keys)!.Value;
            Assert.True(ShortcutMap.IsOfWindows(g), keys);
            var map = new ShortcutMap(new Dictionary<string, string> { ["Tags…"] = keys, [id] = "F9" }); // written into the file by hand
            Assert.Equal(id, map.Find(g.Key, g.Mods));
            Assert.Null(map.Find(Key.F9, 0));
            Assert.Null(map.Text("Tags…"));
        }
    }

    [Theory]
    [InlineData(Key.K, ModifierKeys.None, false)]
    [InlineData(Key.K, ModifierKeys.Shift, false)]
    [InlineData(Key.K, ModifierKeys.Control, true)]
    [InlineData(Key.K, ModifierKeys.Control | ModifierKeys.Alt, false)]
    [InlineData(Key.K, ModifierKeys.Windows, false)]
    [InlineData(Key.F4, ModifierKeys.Alt, false)]
    [InlineData(Key.Space, ModifierKeys.Alt, false)]
    [InlineData(Key.F9, ModifierKeys.None, true)]
    [InlineData(Key.F10, ModifierKeys.Shift, false)]
    [InlineData(Key.D3, ModifierKeys.Control, false)]
    [InlineData(Key.D3, ModifierKeys.Alt, true)]
    [InlineData(Key.A, ModifierKeys.Control, false)]
    [InlineData(Key.Down, ModifierKeys.Control | ModifierKeys.Shift, false)]
    [InlineData(Key.Next, ModifierKeys.Alt, true)]
    [InlineData(Key.Escape, ModifierKeys.None, false)]
    [InlineData(Key.Enter, ModifierKeys.Control, false)]
    [InlineData(Key.Tab, ModifierKeys.Control, false)]
    public void Keys_that_others_need_can_not_be_chosen(Key key, ModifierKeys mods, bool allowed) => Assert.Equal(allowed, new Gesture(key, mods).NotAllowed() == null);

    // ------------------------------------------------------------------ in the window

    private static void WithWindow(Action<TempDir, MainWindow> check, Action<AppSettings>? configure = null)
    {
        using var t = new TempDir();
        t.File("a.txt"); t.File("b.txt"); t.File("sub/c.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => { s.Theme = ThemeMode.Dark; s.RestoreTabs = false; configure?.Invoke(s); });
            while (w.TabCountForTest > 1) w.CloseTabForTest(0);
            try { check(t, w); }
            finally
            {
                MainWindow.KeyModifiersForTest = null;
                if (w.SettingsTab is { } page) page.CloseWithoutAsking = true;
                w.Settings.ConfirmCloseTabs = false;
                w.Close();
            }
        });
    }

    private static bool Press(MainWindow w, Key key, ModifierKeys mods, UIElement? on = null)
    {
        MainWindow.KeyModifiersForTest = mods;
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };
        (on ?? w).RaiseEvent(e);
        MainWindow.KeyModifiersForTest = null;
        return e.Handled;
    }

    [Fact]
    public void Every_command_of_the_table_runs_or_is_in_the_palette() => WithWindow((t, w) =>
    {
        w.View!.SelectPaths(new[] { t["a.txt"] });
        Sta.DoEvents(100);
        var palette = w.PaletteEntries("").Select(e => e.Id).ToHashSet();
        // depend on what is selected or installed
        var sometimes = new[] { "Compare files", "Convert…", "PDF tools…", "Extract to…", "Reset this folder's view", "Go to the other side", "Reopen closed tab", "Undo", "Paste", "Open Git Bash here", "Move tab to new window", "Move tab left", "Move tab right", "Back", "Forward" };
        var missing = ShortcutMap.Commands.Select(c => c.Id).Except(palette).Except(sometimes).Except(new[] { "Command palette", "Delete permanently" }).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
        // and the palette shows the same keys
        Assert.Equal("F2", w.PaletteEntries("").Single(e => e.Id == "Rename").Gesture);
    });

    [Fact]
    public void Chosen_keys_work_and_are_shown_everywhere() => WithWindow((t, w) =>
    {
        Assert.True(Press(w, Key.P, C));
        Assert.True(w.Settings.PreviewVisible);
        Press(w, Key.P, C);

        w.Settings.Shortcuts = new() { ["Show preview pane"] = "F9", ["Compare files"] = "Ctrl+Shift+K", ["Two folders side by side"] = "" };
        w.ApplySettings();
        Assert.False(Press(w, Key.P, C));
        Assert.False(w.Settings.PreviewVisible);
        Assert.True(Press(w, Key.F9, 0));
        Assert.True(w.Settings.PreviewVisible);
        Press(w, Key.F9, 0);
        Press(w, Key.D, C | S);
        Assert.Single(w.ShownSides);

        string Tip(string id) => (string)w.ToolbarForTest.Single(b => b.Id == id).Element.ToolTip;
        Assert.Equal("Show/hide the preview pane (F9)", Tip("preview"));
        Assert.Equal("Copy (Ctrl+C)", Tip("copy"));
        Assert.Equal("Two folders side by side. F6 goes to the other side.", Tip("sides"));
        Assert.Equal("Delete to Recycle Bin (Del). Shift+Del deletes permanently.", Tip("delete"));
        w.View!.SelectPaths(new[] { t["a.txt"], t["b.txt"] });
        Sta.WaitUntil(() => w.PaletteEntries("").Any(e => e.Id == "Compare files"), "two files to compare");
        Assert.Equal("Ctrl+Shift+K", w.PaletteEntries("").Single(e => e.Id == "Compare files").Gesture);
        var menu = w.BuildContextMenu(w.View!, w.View.SelectedItems);
        Assert.Equal("Ctrl+Shift+K", MainWindowUiTests.AllItems(menu).Single(i => Equals(i.Header, "Compare these two")).InputGestureText);
        w.Settings.Shortcuts = new();
        w.ApplySettings();
        menu = w.BuildContextMenu(w.View!, w.View.SelectedItems);
        Assert.Equal("Ctrl+D", MainWindowUiTests.AllItems(menu).Single(i => Equals(i.Header, "Compare these two")).InputGestureText);
        Assert.Equal("Show/hide the preview pane (Ctrl+P)", Tip("preview"));
    });

    [Fact]
    public void Typing_in_a_box_keeps_its_keys() => WithWindow((t, w) =>
    {
        w.View!.SelectPaths(new[] { t["a.txt"] });
        var deleted = 0;
        w.DeleteFilesForTest = (_, _, _) => { deleted++; return true; };
        w.EditAddress(); // an address box with the keyboard, or as good as: the window is never the active one here
        var box = w.AddressBox;
        Keyboard.Focus(box);
        if (!ReferenceEquals(Keyboard.FocusedElement, box)) return;
        foreach (var (key, mods) in new[] { (Key.Delete, ModifierKeys.None), (Key.Back, ModifierKeys.None), (Key.Space, ModifierKeys.None), (Key.C, C), (Key.V, C), (Key.X, C), (Key.Z, C), (Key.Q, C | A), (Key.D7, C | A), (Key.L, C | A) })
            Assert.False(Press(w, key, mods, box), $"{mods} {key}");
        Assert.Equal(0, deleted);
        Assert.Equal(t.Path, w.View.CurrentPath);
        Assert.True(Press(w, Key.T, C, box)); // but tabs can still be opened
        Assert.Equal(2, w.TabCountForTest);
    });

    // ------------------------------------------------------------------ in Settings

    private static SettingsPage Open(MainWindow w) { var p = w.OpenSettings("Shortcuts"); Sta.DoEvents(150); return p; }
    private static void Click(SettingsPage p, string id, string caption) =>
        p.KeyQuestion(id).Children.OfType<Button>().Single(b => (string)b.Content == caption).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static string Says(SettingsPage p, string id) => p.KeyQuestion(id).Children.OfType<TextBlock>().Single().Text;

    [Fact]
    public void A_shortcut_is_changed_applied_and_reset() => WithWindow((t, w) =>
    {
        const string id = "Show hidden files";
        var p = Open(w);
        Assert.Equal("Ctrl+H", p.KeysShown(id));
        Assert.False(p.CanResetKeys(id));
        p.AskForTest(id);
        Assert.True(p.ReadsKeys);
        Assert.Equal("Press the new keys…", p.KeysShown(id));
        Assert.True(Press(w, Key.W, C, p)); // for the shortcut, not for the tab
        Assert.NotNull(w.SettingsTab);
        Assert.Contains("Windows shortcut", Says(p, id)); // and it can't be had
        Press(w, Key.D, C, p);
        Assert.Contains("Compare files", Says(p, id));
        Click(p, id, "Cancel");
        Assert.Equal("Ctrl+H", p.KeysShown(id));

        p.AskForTest(id);
        Press(w, Key.R, C, p);
        Assert.False(p.ReadsKeys);
        Assert.Equal("Ctrl+R", p.KeysShown(id));
        Assert.Contains("Shortcut: Show or hide hidden files: Ctrl+H \u2192 Ctrl+R", p.UnsavedChanges);
        Assert.Equal(id, w.Shortcuts.Find(Key.H, C)); // not before it is applied
        Assert.True(p.TrySave());
        Assert.Equal(id, w.Shortcuts.Find(Key.R, C));
        Assert.Null(w.Shortcuts.Find(Key.H, C));
        Assert.Equal("Ctrl+R", AppSettings.Load().Shortcuts[id]);

        Assert.True(p.CanResetKeys(id));
        p.ResetKeysForTest(id);
        Assert.True(p.TrySave());
        Assert.Empty(AppSettings.Load().Shortcuts);
        Assert.Equal(id, w.Shortcuts.Find(Key.H, C));
    });

    [Fact]
    public void Keys_can_be_taken_from_another_command_and_go_back() => WithWindow((t, w) =>
    {
        var p = Open(w);
        p.AskForTest("Folder sizes…");
        p.PressForTest(Key.D, C);
        Assert.Contains("Compare files", Says(p, "Folder sizes…"));
        Click(p, "Folder sizes…", "Use it here");
        Assert.Equal(("Ctrl+D", "–"), (p.KeysShown("Folder sizes…"), p.KeysShown("Compare files")));
        // the one that lost its keys gets them back by its own reset, and the other one lets go
        Assert.True(p.CanResetKeys("Compare files"));
        p.ResetKeysForTest("Compare files");
        Assert.Equal(("–", "Ctrl+D"), (p.KeysShown("Folder sizes…"), p.KeysShown("Compare files")));
        Assert.Empty(p.UnsavedChanges);

        p.AskForTest("Compare files");
        Click(p, "Compare files", "No shortcut");
        Assert.Equal("–", p.KeysShown("Compare files"));
        p.AskForTest("Settings…");
        p.PressForTest(Key.Escape, C);
        Assert.Contains("needed in lists", Says(p, "Settings…"));
        p.PressForTest(Key.Y, C);
        Assert.Contains("also works while you type", Says(p, "Settings…"));
        Assert.True(p.ReadsKeys);
        p.PressForTest(Key.F8, 0);
        Assert.Equal("F8", p.KeysShown("Settings…"));
        p.ResetPage("Shortcuts");
        Assert.Empty(p.UnsavedChanges);
        Assert.Equal(("Ctrl+D", "–"), (p.KeysShown("Compare files"), p.KeysShown("Settings…")));
    });

    [Fact]
    public void A_shortcut_changed_in_another_window_shows_here() => WithWindow((t, w) =>
    {
        w.Settings.Save();
        w.FollowOtherCopies();
        var p = Open(w);
        p.AskForTest("Quick view");
        p.PressForTest(Key.R, C);
        var other = AppSettings.Load();
        other.Shortcuts["Tags…"] = "Ctrl+U";
        other.Save();
        Sta.WaitUntil(() => w.Shortcuts.Text("Tags…") == "Ctrl+U", "the other window's choice");
        Assert.Equal(("Ctrl+U", "Ctrl+R"), (p.KeysShown("Tags…"), p.KeysShown("Quick view")));
        Assert.Single(p.UnsavedChanges);
        Assert.True(p.TrySave());
        Assert.Equal(new[] { "Quick view", "Tags…" }, AppSettings.Load().Shortcuts.Keys.Order());
    });

    [Fact]
    public void The_page_renders() => WithWindow((t, w) =>
    {
        var p = Open(w);
        p.AskForTest("Quick view");
        p.PressForTest(Key.D, C);
        Sta.DoEvents(100);
        Sta.Render(w, "settings-shortcuts");
        w.Width = 700;
        Sta.DoEvents(150);
        Assert.True(p.KeyQuestion("Quick view").Children.OfType<TextBlock>().Single().TranslatePoint(new Point(0, 0), p).X >= 0);
        Sta.Render(w, "settings-shortcuts-700");
        w.Width = 1300;
        p.Tabs.Items.OfType<TabItem>().Select(i => i.Content).OfType<ScrollViewer>().Single(v => v.IsVisible).ScrollToEnd();
        Sta.DoEvents(150);
        Sta.Render(w, "settings-shortcuts-end");
    });
}
