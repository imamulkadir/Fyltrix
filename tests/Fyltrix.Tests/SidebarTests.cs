using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.Core.Tools;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The sidebar in full and collapsed to a rail of icons.</summary>
[Collection("UI")]
public class SidebarTests
{
    private const long GB = 1L << 30;
    private static FileItem Drive(string root, string name, long total, long free) =>
        new(root, true, -1, DateTime.MinValue, false, name) { IsDrive = true, DriveTotal = total, DriveFree = free, TypeName = "Local Disk" };

    private static MainWindow Open(TempDir t, string folder, Action<AppSettings>? configure = null)
    {
        var w = MainWindowUiTests.OpenWindow(t, folder, s => { s.Favourites = new() { t["Work"], t["Plans"] }; configure?.Invoke(s); });
        w.DriveQueryForTest = () => new() { Drive(@"P:\", "Data (P:)", 1000 * GB, 400 * GB), Drive(@"Q:\", "Backup (Q:)", 500 * GB, 20 * GB) };
        var query = w.RefreshSidebarDrivesForTest();
        Sta.WaitUntil(() => query.IsCompleted, "drives");
        return w;
    }

    private static TempDir Data(int files = 3)
    {
        var t = new TempDir(); t.Dir("Work"); t.Dir("Plans");
        for (int i = 0; i < files; i++) t.File($"Work/f{i:000}.txt");
        t.File("Plans/p.txt");
        return t;
    }

    private static void Settle(MainWindow w) => Sta.WaitUntil(() => !w.SidebarMoving, "sidebar at rest", 5000);
    private static Border Row(MainWindow w, string name) => w.SidebarRowElements.First(r => MainWindow.SidebarRowName(r) == name);
    private static string Hex(Brush b) => ((SolidColorBrush)b).Color.ToString();
    private static void Click(Border row, MouseButton button = MouseButton.Left)
    {
        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = button == MouseButton.Left ? UIElement.MouseLeftButtonUpEvent : UIElement.MouseUpEvent };
        row.RaiseEvent(down);
    }

    [Fact]
    public void Collapsed_sidebar_is_a_48_pixel_rail_with_the_same_places_and_gives_its_space_to_the_files()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => false;
                w.UpdateLayout();
                Assert.Equal(240, w.SidebarColumnWidth);
                double list = w.View!.ActualWidth;
                // the button shares the first title's line, at its right end
                Point At(FrameworkElement e) => e.TranslatePoint(new Point(e.ActualWidth, e.ActualHeight / 2), w);
                var heading = VisualTree.FindDescendants<TextBlock>(w).First(b => b.Text == "Quick access");
                Assert.InRange(At(w.SidebarToggle).Y - At(heading).Y, -3, 3);
                Assert.InRange(At(w.SidebarToggle).X, 230, 250);
                Assert.Equal(26, w.SidebarToggle.ActualHeight);
                var names = w.SidebarRowElements.Select(MainWindow.SidebarRowName).ToList();
                Assert.Equal(new[] { "Quick access", "Favourites", "Recent", "This PC" }, w.SidebarSections);
                Assert.Equal("Collapse sidebar", w.SidebarToggle.ToolTip);
                Sta.Render(w, "sidebar-expanded");

                w.SidebarToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                w.UpdateLayout();
                Assert.Equal(48, w.SidebarColumnWidth);
                Assert.Equal(list + 192, w.View.ActualWidth, 1);
                Assert.True(At(w.SidebarToggle).Y < At(w.SidebarRowElements[0]).Y); // above the first icon
                Assert.InRange(At(w.SidebarToggle).X, 40, 55);
                Assert.Equal("Expand sidebar", w.SidebarToggle.ToolTip);
                Assert.Equal(names, w.SidebarRowElements.Select(MainWindow.SidebarRowName)); // same data, same order
                Assert.Empty(w.SidebarSections);
                Assert.Null(w.SidebarDriveUsage("Data (P:)"));
                Assert.All(w.SidebarRowElements, row =>
                {
                    Assert.Empty(VisualTree.FindDescendants<ProgressBar>(row));
                    Assert.Single(VisualTree.FindDescendants<TextBlock>(row)); // the icon only
                    Assert.Equal(PlacementMode.Right, ToolTipService.GetPlacement(row));
                    Assert.False(string.IsNullOrEmpty(row.ToolTip as string));
                });
                Assert.Equal("Work", Row(w, "Work").ToolTip);
                var drive = (string)Row(w, "Data (P:)").ToolTip;
                Assert.Contains("Data (P:)", drive); Assert.Contains("Free: ", drive); Assert.Contains("Total: ", drive);
                Assert.False(w.SidebarSplitterEnabled);
                Sta.Render(w, "sidebar-rail");
                Sta.Render(w, "sidebar-rail-150", 1.5);

                w.ToggleSidebar();
                w.UpdateLayout();
                Assert.Equal(240, w.SidebarColumnWidth);
                Assert.Equal(list, w.View.ActualWidth, 1);
                Assert.NotNull(w.SidebarDriveUsage("Data (P:)"));
                Assert.True(w.SidebarSplitterEnabled);
            }
            finally { w.Close(); }
        });
    }

    private static string[] Drives(MainWindow w) => w.SidebarRows("This PC").Select(r => r.Text).Skip(1).ToArray();

    /// <summary>As in Windows: This PC opens with a click, its arrow shows and hides the drives below it.</summary>
    [Fact]
    public void This_PC_can_be_opened_and_its_arrow_folds_the_drives()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                Assert.NotEmpty(Drives(w)); int all = Drives(w).Length;
                void Arrow() { w.FoldArrowForTest.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); Sta.DoEvents(50); }
                Arrow(); Assert.Empty(Drives(w)); Assert.Equal(t["Work"], w.View!.CurrentPath);   // only folded, nothing opened
                Assert.Contains("This PC", w.SidebarRows("This PC").Select(r => r.Text)); Assert.Contains("This PC", w.Settings.CollapsedSections);
                Arrow(); Assert.Equal(all, Drives(w).Length);
                var row = (ChromeRow)Row(w, "This PC");
                w.RowKey(row, Key.Right, ModifierKeys.None); Assert.Equal(all, Drives(w).Length);                     // open already
                w.RowKey(row, Key.Left, ModifierKeys.None); Assert.Empty(Drives(w));
                w.RowKey((ChromeRow)Row(w, "This PC"), Key.Right, ModifierKeys.None); Assert.Equal(all, Drives(w).Length);
                Click(Row(w, "This PC")); Assert.Equal(FolderView.ThisPC, w.View!.CurrentPath); Assert.Equal("This PC", w.SelectedSidebarRow); Assert.Equal(all, Drives(w).Length);
                w.ToggleSection("This PC"); w.ToggleSidebar(); Sta.DoEvents(400); Assert.Single(w.SidebarRowElements, r => MainWindow.SidebarRowName(r) == "This PC"); // also as an icon
            }
            finally { w.Close(); }
        });
    }

    /// <summary>All looks: name, free space, a warning when it is nearly full, room in a narrow sidebar, and new figures without a new row.</summary>
    [Fact]
    public void Drives_can_be_shown_in_six_looks()
    {
        using var t = Data(); const long GB = 1L << 30;
        FileItem Drive(string letter, long free) => new($"{letter}:\\", true, -1, DateTime.MinValue, false, $"Disk ({letter}:)") { IsDrive = true, DriveFree = free * GB, DriveTotal = 400 * GB };
        Sta.Run(() =>
        {
            foreach (var theme in new[] { Core.ThemeMode.Dark, Core.ThemeMode.Light })
            {
                Theme.Change(Application.Current, theme, ThemeColour.Blue, Density.Compact);
                var w = Open(t, t["Work"], s => { s.Theme = theme; s.ShowQuickAccess = false; });
                try
                {
                    Assert.Equal(DriveLook.FineLine, w.Settings.DriveLook);
                    foreach (var (look, name) in DriveLooks.All)
                    {
                        w.Settings.DriveLook = look; w.ShowDrivesForTest([Drive("P", 90), Drive("Q", 300), Drive("R", 12)]); w.RebuildSidebarForTest(); w.UpdateLayout(); Sta.DoEvents(60);
                        foreach (var letter in "PQR")
                        {
                            var made = w.DriveRowForTest($"Disk ({letter}:)")!; var row = Row(w, $"Disk ({letter}:)");
                            Assert.Contains(letter switch { 'P' => "90", 'Q' => "300", _ => "12" }, made.Usage.Text); Assert.StartsWith("Disk", VisualTree.FindDescendants<TextBlock>(row).First(x => x.Text.StartsWith("Disk")).Text);
                            if (look != DriveLook.FilledRow) Assert.Equal(letter == 'R', Hex(made.Usage.Foreground) == Hex(Theme.Brush("Danger")));
                            else Assert.Equal(letter == 'R', made.Usage.FontWeight == FontWeights.SemiBold);                          // there the filling is red
                            foreach (var text in VisualTree.FindDescendants<TextBlock>(row)) { var at = text.TransformToAncestor(row).TransformBounds(new Rect(text.RenderSize)); Assert.True(at.Left >= -.5 && at.Right <= row.ActualWidth + .5 && at.Bottom <= row.ActualHeight + .5, $"{look}: '{text.Text}' {at} in {row.RenderSize}"); }
                        }
                        var kept = Row(w, "Disk (P:)"); w.ShowDrivesForTest([Drive("P", 5), Drive("Q", 300), Drive("R", 12)]);
                        Assert.Same(kept, Row(w, "Disk (P:)")); Assert.StartsWith("5", w.DriveRowForTest("Disk (P:)")!.Usage.Text); if (look != DriveLook.FilledRow) Assert.Equal(Hex(Theme.Brush("Danger")), Hex(w.DriveRowForTest("Disk (P:)")!.Usage.Foreground));
                        w.ShowDrivesForTest([Drive("P", 90), Drive("Q", 300), Drive("R", 12)]); Sta.DoEvents(40);
                        Sta.Render(w.SidebarPanelForTest, $"drives-{theme}-{name.Replace(' ', '-')}", 2);
                    }
                }
                finally { w.Close(); }
            }
            Theme.Change(Application.Current, Core.ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
        });
    }

    /// <summary>The menu is about the row, not about the folder shown: the row is marked until the menu closes, and nothing is opened.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_row_is_marked_while_its_menu_is_open(bool collapsed)
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"], s => s.SidebarCollapsed = collapsed);
            try
            {
                string accent = Hex(Theme.Brush("Accent"));
                List<string> Marked() => w.SidebarRowElements.Where(r => Hex(r.BorderBrush) == accent).Select(MainWindow.SidebarRowName).ToList();
                double Height() { w.UpdateLayout(); return Row(w, "Plans").ActualHeight; } // the rows may just have been made
                double height = Height(); Assert.True(height > 10);
                foreach (var name in new[] { "Plans", "Desktop", "This PC" })
                {
                    Row(w, name).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = UIElement.MouseRightButtonUpEvent });
                    Sta.DoEvents(80); var menu = w.RowMenuForTest!; Assert.True(menu.IsOpen);
                    Assert.Equal(new[] { name }, Marked());
                    if (name == "Plans") Sta.Render(w, "sidebar-menu-row" + (collapsed ? "-rail" : ""));
                    w.RebuildSidebarForTest(); Assert.Equal(new[] { name }, Marked());   // rows made anew meanwhile
                    menu.IsOpen = false; Sta.DoEvents(150); Assert.Empty(Marked());
                }
                w.RowKey((ChromeRow)Row(w, "Plans"), Key.Apps, ModifierKeys.None); Sta.DoEvents(80); Assert.Equal(new[] { "Plans" }, Marked());
                w.RowMenuForTest!.IsOpen = false; Sta.DoEvents(150); Assert.Empty(Marked());
                Assert.Equal(t["Work"], w.View!.CurrentPath); Assert.Equal("Work", w.SelectedSidebarRow); Assert.Equal(height, Height());
            }
            finally { w.Close(); }
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rows_navigate_open_tabs_have_the_same_menu_and_mark_the_open_folder(bool collapsed)
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"], s => s.SidebarCollapsed = collapsed);
            try
            {
                // Work is a favourite and also under Recent: only the favourite is marked
                Assert.Equal("Work", w.SelectedSidebarRow);
                Assert.Equal(Hex(Theme.Brush("Sel")), Hex(Row(w, "Work").Background));
                Assert.Single(w.SidebarRowElements, r => Hex(r.Background) == Hex(Theme.Brush("Sel")));
                Click(Row(w, "Plans"));
                Assert.Equal(t["Plans"], w.View!.CurrentPath);
                Assert.Equal("Plans", w.SelectedSidebarRow);
                Assert.Single(w.SidebarRowElements, r => Hex(r.Background) == Hex(Theme.Brush("Sel")));
                int tabs = w.TabCountForTest;
                Click(Row(w, "Work"), MouseButton.Middle);
                Assert.Equal(tabs + 1, w.TabCountForTest);
                Assert.Equal("Work", w.SelectedSidebarRow); // follows the active tab
                w.CloseTabForTest(w.TabCountForTest - 1);
                Assert.Equal("Plans", w.SelectedSidebarRow);

                var menu = w.SidebarMenuForTest("Plans").Items.OfType<MenuItem>().Select(CommandId.Of).ToList();
                Assert.Superset(new HashSet<string?> { "open", "open-new-tab", "open-explorer", "favourite-up", "favourite-down", "favourite-remove", "favourites-clear" }, menu.ToHashSet());
                Assert.True(Row(w, "Plans").AllowDrop);
                Assert.False(Row(w, "This PC").AllowDrop);

                w.View.StartSearch("f0"); // results are not a place
                Assert.Null(w.SelectedSidebarRow);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Toggling_keeps_folder_selection_scroll_position_and_tab_and_is_remembered()
    {
        using var t = Data(400);
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => false;
                var view = w.View!;
                int tab = w.TabCountForTest;
                foreach (int size in new[] { 0, 96 })
                {
                    w.SetView(size);
                    Sta.DoEvents(200);
                    view.SelectPaths(new[] { t["Work/f200.txt"], t["Work/f203.txt"] });
                    Sta.DoEvents(200);
                    var scroller = VisualTree.FindDescendant<ScrollViewer>(view.List)!;
                    double offset = scroller.VerticalOffset;
                    int first = view.TilePanel?.FirstInView ?? -1;
                    Assert.True(offset > 0);
                    foreach (bool collapsed in new[] { true, false })
                    {
                        w.ToggleSidebar();
                        Sta.DoEvents(100);
                        Assert.Equal(collapsed, w.Settings.SidebarCollapsed);
                        Assert.Same(view, w.View);
                        Assert.Equal(t["Work"], view.CurrentPath);
                        Assert.Equal(new[] { "f200.txt", "f203.txt" }, view.SelectedItems.Select(i => i.Name).Order());
                        if (size == 0) Assert.Equal(offset, scroller.VerticalOffset);
                        else
                        {
                            // tiles re-flow: the item that was first is still in the first row
                            var panel = view.TilePanel!;
                            Assert.InRange(first, panel.FirstInView, panel.FirstInView + panel.Columns - 1);
                            first = panel.FirstInView;
                        }
                    }
                }
                Assert.Equal(tab, w.TabCountForTest);
                w.ToggleSidebar();
                Assert.True(AppSettings.Load().SidebarCollapsed);
            }
            finally { w.Close(); }
            var saved = AppSettings.Load();
            Assert.True(saved.SidebarCollapsed);
            Assert.Equal(240, saved.SidebarWidth); // the open width, not the rail's
            var again = new MainWindow(saved, t["Work"]);
            Sta.ShowOffscreen(again);
            try
            {
                again.UpdateLayout();
                Assert.Equal(48, again.SidebarColumnWidth);
                again.AnimationsEnabled = () => false;
                again.ToggleSidebar(); again.UpdateLayout();
                Assert.Equal(240, again.SidebarColumnWidth);
            }
            finally { again.Close(); }
        });
    }

    [Fact]
    public void Movement_is_animated_can_be_reversed_midway_and_respects_reduced_motion()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => true;
                w.ToggleSidebar();
                Assert.True(w.SidebarMoving);
                Settle(w); w.UpdateLayout();
                Assert.Equal(48, w.SidebarColumnWidth);
                w.ToggleSidebar(); // open and, before it has arrived, collapse and open again
                Sta.DoEvents(40);
                w.ToggleSidebar();
                Sta.DoEvents(40);
                w.ToggleSidebar();
                Settle(w); w.UpdateLayout();
                Assert.False(w.Settings.SidebarCollapsed);
                Assert.Equal(240, w.SidebarColumnWidth);
                Assert.Equal(240, w.Settings.SidebarWidth); // a width on the way is never saved
                Assert.Equal(180, Metrics.Now.SidebarMoveTime.TimeSpan.TotalMilliseconds);

                w.AnimationsEnabled = () => false;
                w.ToggleSidebar();
                Assert.False(w.SidebarMoving);
                w.UpdateLayout();
                Assert.Equal(48, w.SidebarColumnWidth);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Rail_follows_drives_tags_and_folded_sections()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"], s => { s.SidebarCollapsed = true; s.CollapsedSections = new() { "Quick access" }; });
            try
            {
                Assert.DoesNotContain(w.SidebarRowElements, r => MainWindow.SidebarRowName(r) == "Documents"); // folded stays folded
                // fresh figures reach the tooltip without a rebuild
                int rebuilds = w.DriveSidebarRebuilds;
                w.DriveQueryForTest = () => new() { Drive(@"P:\", "Data (P:)", 1000 * GB, 111 * GB), Drive(@"Q:\", "Backup (Q:)", 500 * GB, 20 * GB) };
                var query = w.RefreshSidebarDrivesForTest();
                Sta.WaitUntil(() => query.IsCompleted, "drives");
                Assert.Equal(rebuilds, w.DriveSidebarRebuilds);
                Assert.Contains("111 GB", (string)Row(w, "Data (P:)").ToolTip);

                TagStore.Shared.SetTags(new[] { t["Work/f000.txt"] }, new[] { "urgent" }, Array.Empty<string>());
                TagStore.Shared.SetLabel(new[] { t["Work/f001.txt"] }, ColorLabel.Red);
                Sta.WaitUntil(() => w.SidebarRowElements.Any(r => MainWindow.SidebarRowName(r) == "#urgent"), "tag row");
                Assert.Equal("Red", Row(w, "Red").ToolTip);
                Click(Row(w, "#urgent"));
                Assert.True(w.View!.IsSearchResults);
                Assert.Equal(new[] { "f000.txt" }, w.View.Items.Select(i => i.Name));
            }
            finally
            {
                TagStore.Shared.SetTags(new[] { t["Work/f000.txt"] }, Array.Empty<string>(), new[] { "urgent" });
                TagStore.Shared.SetLabel(new[] { t["Work/f001.txt"] }, ColorLabel.None);
                w.Close();
            }
        });
    }

    [Fact]
    public void Sidebar_can_be_toggled_from_the_command_palette_and_as_a_toolbar_button()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"], s => s.ToolbarExtras = new() { "Collapse sidebar" });
            try
            {
                w.AnimationsEnabled = () => false;
                w.PaletteEntries("").Single(e => e.Title == "Collapse sidebar").Run();
                Assert.True(w.Settings.SidebarCollapsed);
                Assert.Contains(w.PaletteEntries(""), e => e.Title == "Expand sidebar");
                w.ToolbarExtrasForTest.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.False(w.Settings.SidebarCollapsed);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Name_column_starts_at_300_and_changes_only_when_the_user_drags_it()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => false;
                var list = w.View!.List;
                var columns = ((GridView)list.View).Columns;
                double Name() { Sta.DoEvents(100); w.UpdateLayout(); return columns[0].ActualWidth; }
                Assert.Equal(300, Name());
                w.ToggleSidebar();
                Assert.Equal(300, Name());
                w.Width = 700;
                Assert.Equal(300, Name());
                columns[0].Width = 420; // dragged by the user
                w.Width = 1300;
                Assert.Equal(420, Name());
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void A_narrow_window_makes_the_preview_smaller_but_keeps_the_width_the_user_chose()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => false;
                w.Settings.PreviewWidth = 500;
                w.SetPreviewVisibleForTest(true);
                Sta.DoEvents(100);
                Assert.Equal(500, w.PreviewForTest.ActualWidth, 4.0);
                w.Width = 700;
                Sta.DoEvents(200);
                var content = (FrameworkElement)w.Content;
                var settings = (Button)w.ToolbarForTest.Single(b => b.Id == "settings").Element;
                foreach (var e in new FrameworkElement[] { w.PreviewForTest, settings })
                    Assert.True(e.TranslatePoint(new Point(e.ActualWidth, 0), content).X <= content.ActualWidth, $"{e.GetType().Name} is outside the window");
                w.Width = 100; w.Height = 100; // no smaller than what can be used
                Sta.DoEvents(200);
                Assert.Equal((540, 360), (w.ActualWidth, w.ActualHeight));
                Assert.True(settings.TranslatePoint(new Point(settings.ActualWidth, 0), content).X <= content.ActualWidth, "Settings is outside the smallest window");
                w.SetPreviewVisibleForTest(false);
                Assert.Equal(500, w.Settings.PreviewWidth);

                // both scroll bars: WPF's white corner lines are gone
                var list = w.View!.List;
                w.Height = 450; ((GridView)list.View).Columns[0].Width = 900;
                for (int i = 0; i < 60; i++) File.WriteAllText(Path.Combine(t["Work"], $"{i}.txt"), "");
                Sta.WaitUntil(() => w.View.Items.Count >= 60, "files listed");
                Sta.DoEvents(200);
                var scroller = VisualTree.FindDescendants<ScrollViewer>(list).First();
                Assert.Equal((Visibility.Visible, Visibility.Visible), (scroller.ComputedHorizontalScrollBarVisibility, scroller.ComputedVerticalScrollBarVisibility));
                Assert.DoesNotContain(VisualTree.FindDescendants<System.Windows.Shapes.Rectangle>(list), r => ReferenceEquals(r.Fill, Brushes.White));
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Toggle_moves_to_the_first_title_shown()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"], s => s.ShowQuickAccess = false);
            try
            {
                Assert.Equal("Favourites", w.SidebarSections[0]);
                Assert.True(w.SidebarToggle.IsVisible);
                w.ToggleSection("Favourites"); // folded: the title and the button stay
                w.UpdateLayout();
                Assert.True(w.SidebarToggle.IsVisible);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Icons_can_be_theme_coloured_multicoloured_or_Windows_own()
    {
        using var t = Data();
        Sta.Run(() =>
        {
            var w = Open(t, t["Work"]);
            try
            {
                w.AnimationsEnabled = () => false;
                List<string> Colours() => w.SidebarRows("Quick access").Select(r => Hex(r.Brush)).ToList();
                Assert.Equal(SidebarIconStyle.ThemeColour, w.Settings.SidebarIcons);
                Assert.Equal(Hex(Theme.Brush("Accent")), Assert.Single(Colours().Distinct())); // all of them, also Home

                // chosen in Settings, applied on Save
                var dialog = new SettingsPage(w, w.Settings, templates: new List<Core.Templates.FileTemplate>(), host: w.SettingsHostFor());
                dialog.SidebarIconChoice.SelectedIndex = 1;
                Assert.True(dialog.TrySave()); dialog.Close();
                w.ApplySettings(relist: false, refilter: false);
                Assert.Equal(SidebarIconStyle.Multicolour, AppSettings.Load().SidebarIcons);
                Assert.Equal(Colours().Count, Colours().Distinct().Count()); // every place its own colour
                Assert.Equal(Hex(Theme.Brush("IconGold")), Hex(w.SidebarRows("Favourites")[0].Brush)); // also on the open folder's row
                Sta.Render(w, "sidebar-multicolour");
                w.ToggleSidebar(); Sta.Render(w, "sidebar-multicolour-rail"); w.ToggleSidebar();

                w.Settings.SidebarIcons = SidebarIconStyle.Windows;
                w.RebuildSidebarForTest();
                Assert.NotEmpty(w.SidebarRows("Quick access")); // line icons until Windows has answered; nothing waits
                Sta.WaitUntil(() => w.WindowsIconsForTest.IsCompleted, "Windows icons", 20000);
                Sta.DoEvents(200);
                Assert.All(w.SidebarRowElements.Where(r => MainWindow.SidebarRowName(r) is "Documents" or "Work" or "This PC"),
                    r => Assert.Single(VisualTree.FindDescendants<Image>(r)));
                Assert.Null(SidebarIcons.TryGetWindows("http://10.0.0.1/Films", out var none) ? none : null);
                if (Environment.OSVersion.Version.Build >= 22000 && Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallationType", null) as string == "Client" && SidebarIcons.TryGetWindows(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), out var home) && home is System.Windows.Media.Imaging.BitmapSource house
                    && SidebarIcons.TryGetWindows(t["Work"], out var plain) && plain is System.Windows.Media.Imaging.BitmapSource folder)
                {
                    static string Pixels(System.Windows.Media.Imaging.BitmapSource b) { var p = new byte[b.PixelWidth * b.PixelHeight * 4]; new System.Windows.Media.Imaging.FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0).CopyPixels(p, b.PixelWidth * 4, 0); return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(p)); }
                    Assert.NotEqual(Pixels(folder), Pixels(house)); // Home has the house, not the icon of any folder
                }
                Sta.Render(w, "sidebar-windows-icons");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Icon_colours_are_readable_on_the_sidebar_and_on_the_marked_row_in_both_themes()
    {
        static double Light(Color c)
        {
            double F(byte v) { double x = v / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
            return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B);
        }
        static double Contrast(string a, string b)
        {
            double x = Light(Theme.Brush(a).Color), y = Light(Theme.Brush(b).Color);
            return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
        }
        Sta.Run(() =>
        {
            try
            {
                foreach (var mode in new[] { Core.ThemeMode.Dark, Core.ThemeMode.Light })
                {
                    Theme.Use(mode);
                    foreach (var colour in Theme.Colors.Keys.Where(k => k.StartsWith("Icon")))
                        foreach (var back in new[] { "Bg0", "Bg1", "Sel" })
                            Assert.True(Contrast(colour, back) >= 3, $"{mode}: {colour} on {back} is {Contrast(colour, back):0.0}");
                }
            }
            finally { Theme.Use(Core.ThemeMode.Dark); }
        });
    }
}
