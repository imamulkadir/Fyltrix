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
                var toggle = w.SidebarToggle.TranslatePoint(new Point(), w);
                var names = w.SidebarRowElements.Select(MainWindow.SidebarRowName).ToList();
                Assert.Equal(new[] { "Quick access", "Favourites", "Recent", "This PC" }, w.SidebarSections);
                Assert.Equal("Collapse sidebar", w.SidebarToggle.ToolTip);
                Sta.Render(w, "sidebar-expanded");

                w.SidebarToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                w.UpdateLayout();
                Assert.Equal(48, w.SidebarColumnWidth);
                Assert.Equal(list + 192, w.View.ActualWidth, 1);
                Assert.Equal(toggle, w.SidebarToggle.TranslatePoint(new Point(), w)); // the button doesn't move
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
    public void Name_column_uses_the_free_width_leaves_background_and_keeps_a_width_the_user_chose()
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
                double Free() { w.UpdateLayout(); return list.ActualWidth - columns.Sum(c => c.ActualWidth); }
                double open = columns[0].ActualWidth;
                Assert.InRange(Free(), 60, 90); // background for the folder menu and for dragging a selection
                w.ToggleSidebar();
                Assert.InRange(Free(), 60, 90);
                Assert.Equal(open + 192, columns[0].ActualWidth, 2);
                w.Width = 700; // narrow: names stay readable
                Sta.DoEvents(100);
                w.UpdateLayout();
                Assert.True(columns[0].ActualWidth >= 220);
                columns[0].Width = 300; // dragged by the user
                w.Width = 1300;
                Sta.DoEvents(100);
                w.UpdateLayout();
                Assert.Equal(300, columns[0].ActualWidth);
            }
            finally { w.Close(); }
        });
    }
}
