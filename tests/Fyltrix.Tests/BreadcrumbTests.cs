using System.IO.Compression;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The breadcrumb address bar: parts, ▸ folder menus, "…" overflow, typing a path (Ctrl+L, Alt+D, F4, a click on
/// empty space), Enter/Escape, tabs and history. Menus are built and chosen without opening popups on the desktop; keys are
/// raised on the window with test modifiers (no input is sent to the desktop).</summary>
[Collection("UI")]
public sealed class BreadcrumbTests
{
    private static string? NoDrive(string _) => null;

    [Fact]
    public void Paths_become_parts_without_touching_the_disk()
    {
        Assert.Equal(new[] { ("This PC", FolderView.ThisPC) }, MainWindow.CrumbsFor(FolderView.ThisPC, NoDrive).Select(c => (c.Name, c.Path)));
        Assert.Equal(new[] { ("This PC", FolderView.ThisPC), ("Local Disk (C:)", @"C:\") },
            MainWindow.CrumbsFor(@"C:\", r => r == @"C:\" ? "Local Disk (C:)" : null).Select(c => (c.Name, c.Path)));
        Assert.Equal(new[] { ("This PC", FolderView.ThisPC), ("D:", @"D:\"), ("Users", @"D:\Users"), ("Imamul", @"D:\Users\Imamul"), ("Dokumente ✓ 文件", @"D:\Users\Imamul\Dokumente ✓ 文件") },
            MainWindow.CrumbsFor(@"D:\Users\Imamul\Dokumente ✓ 文件", NoDrive).Select(c => (c.Name, c.Path)));
        // a network share starts at the share
        Assert.Equal(new[] { (@"\\server\share", @"\\server\share"), ("folder", @"\\server\share\folder"), ("sub", @"\\server\share\folder\sub") },
            MainWindow.CrumbsFor(@"\\server\share\folder\sub", NoDrive).Select(c => (c.Name, c.Path)));
        // inside an archive: no ▸ for the archive and the folders in it
        var zip = MainWindow.CrumbsFor(@"D:\x\pack.zip\Project\src", NoDrive, @"D:\x\pack.zip");
        Assert.Equal(new[] { true, true, true, false, false, false }, zip.Select(c => c.CanList));
    }

    private static void WithWindow(Action<TempDir, MainWindow> test, Action<TempDir>? data = null, double width = 1300)
    {
        using var t = new TempDir();
        t.File("Alpha/Beta/Gamma/file.txt", "x"); t.Dir("Alpha/Beta 2"); t.Dir("Alpha/Beta 10"); t.Dir("Alpha/Beta/Gamma/Deeper");
        data?.Invoke(t);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["Alpha/Beta/Gamma"], s => s.WindowWidth = width);
            try { Sta.DoEvents(50); test(t, w); }
            finally { MainWindow.KeyModifiersForTest = null; w.Close(); }
        });
    }
    private static int IndexOf(BreadcrumbBar bar, string name) => bar.Crumbs.Select((c, i) => (c, i)).Single(x => x.c.Name == name).i;
    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    private static void Key(MainWindow w, Key key, ModifierKeys mods = ModifierKeys.None)
    {
        MainWindow.KeyModifiersForTest = mods;
        try
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };
            w.RaiseEvent(e);
        }
        finally { MainWindow.KeyModifiersForTest = null; }
    }
    /// <summary>A click anywhere else ends typing a path, also where nothing takes the keyboard. Inside the box it only moves the caret.</summary>
    [Fact]
    public void A_click_outside_the_address_ends_typing_it() => WithWindow((t, w) =>
    {
        void Click(UIElement on) { on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent }); Sta.DoEvents(60); }
        var here = w.View!.CurrentPath; var inside = VisualTree.FindDescendant<ScrollViewer>(w.AddressBox)!;
        var outside = new (string Name, UIElement On)[]
        {
            ("toolbar button", (UIElement)w.ToolbarForTest.First(b => b.Id == "view").Element), ("toolbar", w.ToolbarRowForTest), ("preview", w.PreviewForTest), ("sidebar", w.SidebarPanelForTest), ("files", w.View.List), ("a tab", w.TabHeader(0)),
        };
        foreach (var (name, on) in outside)
        {
            w.EditAddress(); Assert.True(w.AddressBox.IsKeyboardFocused); w.AddressBox.Text = "half-typed";
            Click(inside); Assert.True(w.AddressEditing, "inside"); Assert.Equal("half-typed", w.AddressBox.Text);
            Click(on); Assert.False(w.AddressEditing, name); Assert.False(w.AddressBox.IsKeyboardFocusWithin, name); Assert.Equal(Visibility.Visible, w.AddressCrumbs.Visibility);
            Assert.True(w.View.List.IsKeyboardFocusWithin, name + ": the files have the keyboard"); Assert.Equal(here, w.View.CurrentPath);
        }
        w.EditAddress(); w.LeaveTextBoxes(null); Sta.DoEvents(60); Assert.False(w.AddressEditing);      // the title row

        // the search box lets go as well, and keeps what was typed
        var search = w.SearchOf(0); search.Focus(); search.Text = "Deep"; Click(search); Assert.True(search.IsKeyboardFocusWithin);
        Click(w.ToolbarRowForTest); Assert.False(search.IsKeyboardFocusWithin); Assert.Equal("Deep", search.Text); search.Text = "";

        // a page in the preview takes the keyboard without WPF: nothing has it then. In another program the typing waits.
        try
        {
            foreach (var front in new[] { false, true }) { w.EditAddress(); MainWindow.InFrontForTest = front; Keyboard.ClearFocus(); Sta.DoEvents(60); Assert.Equal(!front, w.AddressEditing); }
        }
        finally { MainWindow.InFrontForTest = null; }
    });

    /// <summary>A path being typed (and a search) is shown in whole letters at every size of rows and text.</summary>
    [Fact]
    public void Typed_text_is_never_cut_off()
    {
        var cut = new List<string>();
        try
        {
            WithWindow((_, w) =>
            {
                foreach (var size in Enum.GetValues<Density>())
                    foreach (var text in Enum.GetValues<TextSize>())
                    {
                        Theme.Change(Application.Current, Core.ThemeMode.Dark, ThemeColour.Blue, size, text);
                        w.EditAddress(); w.AddressBox.Text = @"D:\Ägypten (gjpqy)"; w.SearchOf(0).Text = "Ägypten (gjpqy)"; w.UpdateLayout(); Sta.DoEvents(40);
                        foreach (var (name, box) in new[] { ("address", w.AddressBox), ("search", w.SearchOf(0)) })
                        {
                            double room = VisualTree.FindDescendant<ScrollViewer>(box)!.ViewportHeight, needs = box.GetRectFromCharacterIndex(1).Height;
                            if (room < needs) cut.Add($"{name}, {size}, {text}: {room:0.#} of {needs:0.#}");
                        }
                        foreach (var t in VisualTree.FindDescendants<TextBlock>(w).Where(x => x.IsVisible && x.Text.Length > 0 && x.TextWrapping == TextWrapping.NoWrap && x.RenderTransform.Value.IsIdentity))
                        {
                            var copy = new TextBlock { Text = t.Text, FontSize = t.FontSize, FontFamily = t.FontFamily, FontWeight = t.FontWeight }; TextOptions.SetTextFormattingMode(copy, TextOptions.GetTextFormattingMode(t)); copy.Measure(new Size(9999, 9999));
                            var clip = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t);
                            if (t.ActualHeight > 0 && (clip?.Bounds.Height ?? t.ActualHeight) < copy.DesiredSize.Height - 1) cut.Add($"'{t.Text}', {size}, {text}: {clip?.Bounds.Height ?? t.ActualHeight:0.#} of {copy.DesiredSize.Height:0.#}");
                        }
                        Sta.Render(w, $"typed-{size}-{text}");
                    }
            });
        }
        finally { Sta.Run(() => Theme.Change(Application.Current, Core.ThemeMode.Dark, ThemeColour.Blue, Density.Compact)); }
        Assert.True(cut.Count == 0, string.Join("\n", cut.Distinct()));
    }

    private static void AddressKey(MainWindow w, Key key)
    {
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, key) { RoutedEvent = UIElement.KeyDownEvent };
        w.AddressBox.RaiseEvent(e);
    }
    private static List<FolderEntry> Entries(ContextMenu menu) => ((IEnumerable<FolderEntry>)menu.ItemsSource).ToList();

    [Fact]
    public void Each_part_goes_to_its_folder_and_history_stays_correct() => WithWindow((t, w) =>
    {
        var bar = w.AddressCrumbs; var view = w.View!;
        Assert.Equal(new[] { "Alpha", "Beta", "Gamma" }, bar.Crumbs.TakeLast(3).Select(c => c.Name));
        Assert.Equal("This PC", bar.Crumbs[0].Name);
        Sta.Render(w, "breadcrumbs"); Sta.Render(w, "breadcrumbs-150", 1.5); // high-DPI rendering

        Click(bar.SegmentButton(IndexOf(bar, "Alpha")));
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha"], "went to Alpha");
        Sta.WaitUntil(() => bar.Crumbs[^1].Name == "Alpha", "breadcrumbs follow");
        view.GoBack();
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha/Beta/Gamma"], "Back returns");
        view.GoForward();
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha"], "Forward again");

        // other ways of navigating update the parts too: Up, double-click/Navigate, This PC
        view.Navigate(t["Alpha/Beta/Gamma/Deeper"]);
        Sta.WaitUntil(() => bar.Crumbs[^1].Name == "Deeper", "after Navigate");
        view.GoUp();
        Sta.WaitUntil(() => bar.Crumbs[^1].Name == "Gamma", "after Up");
        view.Navigate(FolderView.ThisPC);
        Sta.WaitUntil(() => bar.Crumbs.Count == 1 && bar.Crumbs[0].Name == "This PC", "This PC");
    });

    [Fact]
    public void The_arrow_lists_immediate_subfolders_in_natural_order_and_goes_there() => WithWindow((t, w) =>
    {
        var bar = w.AddressCrumbs; var view = w.View!;
        File.SetAttributes(t.Dir("Alpha/.hidden"), FileAttributes.Directory | FileAttributes.Hidden);
        var menu = bar.ChildrenMenuForTest(IndexOf(bar, "Alpha"));
        Sta.WaitUntil(() => Entries(menu).All(e => e.IsChoice), "folders listed");
        Assert.Equal(new[] { "Beta", "Beta 2", "Beta 10" }, Entries(menu).Select(e => e.Name)); // one level, no hidden, 2 before 10
        Assert.True(Entries(menu).Single(e => e.Name == "Beta").Current); // the folder on the path is marked
        BreadcrumbBar.ChooseForTest(menu, Entries(menu).Single(e => e.Name == "Beta 10"));
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha/Beta 10"], "went to a sibling");
        view.GoBack();
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha/Beta/Gamma"], "Back returns");

        // a folder without subfolders, and This PC (the drives the sidebar knows)
        var last = bar.ChildrenMenuForTest(bar.Crumbs.Count - 1);
        Sta.WaitUntil(() => Entries(last).Any(e => e.IsChoice || e.Name == "No folders"), "last part listed");
        Assert.Equal(new[] { "Deeper" }, Entries(last).Select(e => e.Name));
        var pc = bar.ChildrenMenuForTest(0);
        Assert.NotEmpty(Entries(pc));
    });

    [Fact]
    public void Large_and_inaccessible_folders_list_without_blocking()
    {
        WithWindow((t, w) =>
        {
            var bar = w.AddressCrumbs;
            w.View!.Navigate(t["Big"]);
            Sta.WaitUntil(() => bar.Crumbs[^1].Name == "Big", "Big shown");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var menu = bar.ChildrenMenuForTest(bar.Crumbs.Count - 1);
            Assert.True(sw.ElapsedMilliseconds < 200, $"opening took {sw.ElapsedMilliseconds} ms"); // listed in the background
            Assert.Equal("Loading…", Entries(menu).Single().Name);
            Sta.WaitUntil(() => Entries(menu).Count == 3000, "3000 folders", 20000);
            Assert.Equal("d0001", Entries(menu)[0].Name); Assert.Equal("d3000", Entries(menu)[^1].Name);

            // a folder that can't be read: said in the menu, nothing thrown
            var locked = new DirectoryInfo(t.Dir("Locked")); var acl = locked.GetAccessControl();
            var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
            acl.AddAccessRule(deny); locked.SetAccessControl(acl);
            try
            {
                w.View.Navigate(t["Big"]); // (still) — list the locked folder through the real lister directly
                var result = MainWindow.ListFolders(t["Locked"], false, CancellationToken.None);
                Sta.WaitUntil(() => result.IsCompleted, "locked listing");
                Assert.True(result.IsFaulted || result.Result.Count == 0);
            }
            finally { acl.RemoveAccessRule(deny); locked.SetAccessControl(acl); }
        }, data: t => { for (int i = 1; i <= 3000; i++) Directory.CreateDirectory(t[$"Big/d{i:D4}"]); });
    }

    [Fact]
    public void A_stale_listing_is_dropped_when_another_arrow_is_opened()
    {
        WithWindow((t, w) =>
        {
            var bar = w.AddressCrumbs; var gate = new TaskCompletionSource();
            int calls = 0;
            w.ListFoldersForTest = async (path, token) =>
            {
                if (Interlocked.Increment(ref calls) == 1) { await gate.Task.WaitAsync(token); }
                return [new FolderEntry("from " + Path.GetFileName(path), path + "\\x")];
            };
            var first = bar.ChildrenMenuForTest(IndexOf(bar, "Alpha"));
            var second = bar.ChildrenMenuForTest(IndexOf(bar, "Beta"));
            Sta.WaitUntil(() => Entries(second).Any(e => e.Name == "from Beta"), "second listing");
            gate.SetResult(); Sta.DoEvents(200);
            Assert.Equal("Loading…", Entries(first).Single().Name); // the cancelled first listing never fills its menu
        });
    }

    [Fact]
    public void Long_paths_collapse_into_an_overflow_menu_keeping_the_root_and_current_folder()
    {
        var parts = Enumerable.Range(1, 9).Select(i => $"A rather long folder name number {i}").ToArray();
        WithWindow((t, w) =>
        {
            var bar = w.AddressCrumbs; var view = w.View!;
            var deep = t[string.Join("/", parts)];
            view.Navigate(deep);
            Sta.WaitUntil(() => bar.Crumbs[^1].Path == deep, "deep path"); Sta.DoEvents(100);
            Sta.Render(w, "breadcrumbs-overflow");
            Assert.True(bar.OverflowShown);
            Assert.True(bar.IsArranged(bar.Crumbs.Count - 1)); // current folder
            Assert.True(bar.IsArranged(1));                     // the drive
            Assert.True(bar.OverflowButton.IsEnabled && bar.OverflowButton.ActualWidth > 0);
            Assert.True(bar.ActualWidth <= w.ActualWidth);
            var hidden = bar.HiddenCrumbs;
            Assert.NotEmpty(hidden);
            Assert.All(Enumerable.Range(0, bar.Crumbs.Count).Where(i => !bar.IsArranged(i)), i => Assert.False(bar.SegmentButton(i).IsVisible && bar.SegmentButton(i).ActualWidth > 0 && bar.SegmentButton(i).IsEnabled));
            var menu = bar.OverflowMenuForTest();
            var entries = Entries(menu);
            Assert.Equal(hidden.Reverse().Select(c => c.Path), entries.Select(e => e.Path)); // nearest parent first
            var target = entries.First(e => e.Path != FolderView.ThisPC);
            BreadcrumbBar.ChooseForTest(menu, target);
            Sta.WaitUntil(() => view.CurrentPath == target.Path, "went to a hidden parent");

            // very narrow: the current folder still shows; the drive is reachable through "…"
            view.GoBack(); w.Width = 700;
            Sta.WaitUntil(() => view.CurrentPath == deep, "back to the deep folder"); Sta.DoEvents(200);
            Assert.True(bar.IsArranged(bar.Crumbs.Count - 1) && bar.SegmentButton(bar.Crumbs.Count - 1).ActualWidth > 20);
            Assert.Contains(Entries(bar.OverflowMenuForTest()), e => e.Path == bar.Crumbs[1].Path || bar.IsArranged(1));
            Sta.Render(w, "breadcrumbs-narrow");

            // widening the window brings parts back (the layout follows the width, no stale collapse)
            int narrowHidden = bar.HiddenCrumbs.Count;
            w.Width = 1300; Sta.DoEvents(200);
            Sta.WaitUntil(() => bar.HiddenCrumbs.Count < narrowHidden, "more parts when wider");
        }, data: t => Directory.CreateDirectory(t[string.Join("/", parts)]), width: 1000);
    }

    [Fact]
    public void Ctrl_L_Alt_D_F4_and_a_click_on_empty_space_type_the_path_Escape_cancels() => WithWindow((t, w) =>
    {
        var view = w.View!; var here = view.CurrentPath;
        foreach (var (key, mods) in new[] { (System.Windows.Input.Key.L, ModifierKeys.Control), (System.Windows.Input.Key.D, ModifierKeys.Alt), (System.Windows.Input.Key.F4, ModifierKeys.None) })
        {
            Key(w, key, mods);
            Assert.True(w.AddressEditing, key.ToString());
            Assert.Equal(Visibility.Visible, w.AddressBox.Visibility); Assert.Equal(Visibility.Collapsed, w.AddressCrumbs.Visibility);
            Assert.Equal(here, w.AddressBox.Text);
            w.AddressBox.Text = "half-typed";
            AddressKey(w, System.Windows.Input.Key.Escape);
            Assert.False(w.AddressEditing); Assert.Equal(here, view.CurrentPath);
            Assert.Equal(Visibility.Visible, w.AddressCrumbs.Visibility); Assert.Equal(here, w.AddressBox.Text); // restored
        }
        // empty space in the bar (not a part) switches to typing
        var bar = w.AddressCrumbs;
        bar.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        Assert.True(w.AddressEditing);
        AddressKey(w, System.Windows.Input.Key.Escape);
        // a click on a part navigates instead
        var segment = bar.SegmentButton(IndexOf(bar, "Beta"));
        segment.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        Assert.False(w.AddressEditing);
    });

    [Fact]
    public void Enter_goes_to_a_typed_path_including_environment_variables_and_invalid_paths_keep_the_text() => WithWindow((t, w) =>
    {
        var view = w.View!;
        w.EditAddress(); w.AddressBox.Text = t["Alpha"];
        AddressKey(w, System.Windows.Input.Key.Enter);
        Sta.WaitUntil(() => view.CurrentPath == t["Alpha"], "typed path");
        Assert.False(w.AddressEditing); Assert.Equal("Alpha", w.AddressCrumbs.Crumbs[^1].Name);
        view.GoBack(); Sta.WaitUntil(() => view.CurrentPath == t["Alpha/Beta/Gamma"], "history kept");

        Environment.SetEnvironmentVariable("FYLTRIX_BREADCRUMB_TEST", t["Alpha/Beta 2"]);
        try
        {
            w.EditAddress(); w.AddressBox.Text = "%FYLTRIX_BREADCRUMB_TEST%";
            AddressKey(w, System.Windows.Input.Key.Enter);
            Sta.WaitUntil(() => view.CurrentPath == t["Alpha/Beta 2"], "environment variable");
        }
        finally { Environment.SetEnvironmentVariable("FYLTRIX_BREADCRUMB_TEST", null); }

        w.EditAddress(); w.AddressBox.Text = t["Nope/Missing"];
        AddressKey(w, System.Windows.Input.Key.Enter);
        Assert.True(w.AddressEditing); Assert.Equal(t["Nope/Missing"], w.AddressBox.Text); // kept for correcting
        Assert.Contains("Can't find", w.OperationStatusForTest);
        Assert.Equal(t["Alpha/Beta 2"], view.CurrentPath);
        AddressKey(w, System.Windows.Input.Key.Escape);
    });

    [Fact]
    public void Tabs_show_their_own_path_and_an_edit_never_navigates_another_tab() => WithWindow((t, w) =>
    {
        var first = w.View!;
        w.OpenNewTab(); var second = w.View!;
        second.Navigate(t["Alpha/Beta 2"]);
        Sta.WaitUntil(() => w.AddressCrumbs.Crumbs[^1].Name == "Beta 2", "second tab's path");

        w.EditAddress(); w.AddressBox.Text = t["Alpha"];
        w.ActivateTabForTest(w.TabCountForTest - 2); // back to the first tab (the new one was added after it) while typing
        Assert.Same(first, w.View);
        Assert.False(w.AddressEditing);
        Assert.Equal("Gamma", w.AddressCrumbs.Crumbs[^1].Name);
        AddressKey(w, System.Windows.Input.Key.Enter); // a late Enter does nothing
        Sta.DoEvents(100);
        Assert.Equal(t["Alpha/Beta/Gamma"], first.CurrentPath); Assert.Equal(t["Alpha/Beta 2"], second.CurrentPath);
    });

    [Fact]
    public void Search_results_and_archives_keep_compatible_parts()
    {
        WithWindow((t, w) =>
        {
            var view = w.View!; var bar = w.AddressCrumbs;
            view.ShowResults("tagged", new[] { t["Alpha/Beta/Gamma/file.txt"] });
            Sta.WaitUntil(() => view.IsSearchResults && bar.TrailingText.Contains("Search results"), "results label");
            Click(bar.SegmentButton(IndexOf(bar, "Beta")));
            Sta.WaitUntil(() => !view.IsSearchResults && view.CurrentPath == t["Alpha/Beta"], "out of the results");

            view.Navigate(t["pack.zip/Project/src"]);
            Sta.WaitUntil(() => view.IsArchive && bar.Crumbs[^1].Name == "src", "inside the archive");
            Assert.False(bar.Crumbs[^1].CanList); Assert.False(bar.Crumbs.Single(c => c.Name == "pack.zip").CanList);
            Assert.True(bar.Crumbs.Single(c => c.Name == Path.GetFileName(t.Path)).CanList);
            Click(bar.SegmentButton(IndexOf(bar, "Project")));
            Sta.WaitUntil(() => view.IsArchive && view.ArchiveInner == "Project", "archive parent folder");
            Click(bar.SegmentButton(IndexOf(bar, Path.GetFileName(t.Path))));
            Sta.WaitUntil(() => !view.IsArchive && view.CurrentPath == t.Path, "out of the archive");
        }, data: t =>
        {
            t.File("zipsrc/Project/src/main.cs", "class P {}");
            ZipFile.CreateFromDirectory(t["zipsrc/Project"], t["pack.zip"], CompressionLevel.Optimal, includeBaseDirectory: true);
        });
    }

    [Fact]
    public void Parts_are_keyboard_reachable_and_named_for_screen_readers() => WithWindow((t, w) =>
    {
        var bar = w.AddressCrumbs; int i = IndexOf(bar, "Beta");
        var segment = bar.SegmentButton(i); var chevron = bar.ChevronButton(i);
        Assert.True(segment.Focusable && segment.IsEnabled && KeyboardNavigation.GetIsTabStop(segment));
        Assert.Equal("Beta", System.Windows.Automation.AutomationProperties.GetName(segment));
        Assert.Equal("Folders in Beta", System.Windows.Automation.AutomationProperties.GetName(chevron));
        Assert.Equal("Address", System.Windows.Automation.AutomationProperties.GetName(bar));
        Assert.Equal("Address", System.Windows.Automation.AutomationProperties.GetName(w.AddressBox));
    });
}
