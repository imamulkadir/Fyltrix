using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The toolbar stays in one row; what has no room is in the … menu with its icon and name.</summary>
[Collection("UI")]
public sealed class ToolbarRowTests
{
    private static Button Of(MainWindow w, string id) => (Button)w.ToolbarForTest.Single(b => b.Id == id).Element;
    private static string Text(Button b) => ((StackPanel)b.Content).Children.OfType<TextBlock>().Skip(1).First().Text;
    private static void Width(MainWindow w, double width) { w.MinWidth = 0; w.Width = width; Sta.DoEvents(80); w.UpdateLayout(); }

    private static void OneRow(MainWindow w)
    {
        var row = w.ToolbarRowForTest; double x = 0;
        Assert.Equal(row.Children.Cast<UIElement>().Max(c => c.DesiredSize.Height), row.ActualHeight, 1);
        var shown = row.Children.OfType<FrameworkElement>().Where(c => row.Shows(c) && c.IsVisible).OrderBy(c => c.TranslatePoint(new Point(), row).X).ToList();
        foreach (var c in shown) { double at = c.TranslatePoint(new Point(), row).X; Assert.True(at >= x - 1, "they overlap"); x = at + c.ActualWidth; }
        Assert.True(x <= row.ActualWidth + 1, $"{x} of {row.ActualWidth}");
        Assert.IsNotType<Border>(shown[^1]); Assert.IsNotType<Border>(shown[0]); // no line at an end
        for (int i = 1; i < shown.Count; i++) Assert.False(shown[i] is Border && shown[i - 1] is Border, "two lines");
        foreach (var b in row.Left) { Assert.False(row.Shows(b)); Assert.False(b.Focusable); }
    }

    [Fact]
    public void It_never_wraps_and_the_rest_is_in_the_menu_with_icons_and_names()
    {
        using var t = new TempDir(); t.File("a.txt"); t.File("b.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, x => x.HiddenToolbarButtons = []); w.Settings.ConfirmCloseTabs = false; w.SetPreviewVisibleForTest(false);
            try
            {
                var row = w.ToolbarRowForTest; var more = w.FolderMenuButton!; int before = 0; Width(w, 1040); double height = row.ActualHeight;
                foreach (var width in new[] { 1000, 900, 800, 700, 620 })
                {
                    Width(w, width); OneRow(w); Assert.Equal(height, row.ActualHeight, 1); Assert.True(row.Shows(more)); Assert.True(row.Left.Count >= before, "less room, fewer buttons"); before = row.Left.Count;
                    var last = row.Children.OfType<FrameworkElement>().Where(row.Shows).OrderBy(c => c.TranslatePoint(new Point(), row).X).Last(); if (row.Left.Count > 0) Assert.Same(more, last);
                }
                Assert.True(before >= 6, $"{before} left out"); Sta.Render(w, "toolbar-narrow");

                w.View!.List.SelectedItem = w.View.Items.First(i => i.Name == "a.txt"); Sta.WaitUntil(() => Of(w, "copy").IsEnabled, "copy");
                var menu = w.BuildMoreMenu(); var first = menu.Items.OfType<MenuItem>().Take(row.Left.Count).ToList();
                Assert.Equal(row.Left.Where(b => b != Of(w, "favourite")).Select(Text), first.Where(m => (string)m.Header != "Add this folder to Favourites").Select(m => (string)m.Header));
                Assert.All(first, m => Assert.NotNull(m.Icon)); Assert.Equal(row.Left.Select(b => b.IsEnabled), first.Select(m => m.IsEnabled));
                Assert.IsType<Separator>(menu.Items[row.Left.Count]); Assert.Contains("Refresh", MainWindowUiTests.AllItems(menu).Select(m => m.Header as string)); // then the folder's own, as before
                foreach (var name in new[] { "Sort", "View" }) if (first.FirstOrDefault(m => (string)m.Header == name) is { } sub) Assert.True(sub.HasItems);
                Assert.Contains(first, m => (string)m.Header == "View"); Assert.Contains("Details", first.Single(m => (string)m.Header == "View").Items.OfType<MenuItem>().Select(m => m.Header as string));

                // an entry does what its button does
                MainWindowUiTests.Click(first.Single(m => (string)m.Header == "Add this folder to Favourites")); Assert.True(w.IsFavourite(t.Path));
                
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void With_room_everything_is_there_and_a_hidden_menu_button_comes_only_when_it_is_needed()
    {
        using var t = new TempDir(); t.File("a.txt"); using var s = new WebServerFixture(); s.Add("a.mkv", "x");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, x => { x.HiddenToolbarButtons = [.. x.HiddenToolbarButtons, "more"]; x.SidebarCollapsed = true; }); w.Settings.ConfirmCloseTabs = false;
            try
            {
                var row = w.ToolbarRowForTest; var more = w.FolderMenuButton!; Width(w, 1040); if (row.Left.Count == 0) { OneRow(w); Assert.Equal(Visibility.Collapsed, more.Visibility); }
                Width(w, 560); Sta.WaitUntil(() => more.IsVisible, "needed"); OneRow(w); Assert.True(row.Left.Count > 0); var menu = w.BuildMoreMenu(); Assert.Equal(row.Left.Count, menu.Items.Count); // only those: the user has hidden the rest

                // Download keeps its place in a web folder
                w.View!.Navigate(s.Root); Sta.WaitUntil(() => w.View.Items.Count == 1 && Of(w, "download").IsVisible, "web folder"); Sta.DoEvents(80); OneRow(w); Assert.True(row.Shows(Of(w, "download"))); Assert.True(row.Shows(more));
            }
            finally { w.Close(); }
        });
    }
}
