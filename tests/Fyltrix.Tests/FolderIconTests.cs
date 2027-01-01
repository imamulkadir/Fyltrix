using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Fyltrix' own folder icons: chosen by name or picked, in the file list and for favourites, in every style.</summary>
[Collection("UI")]
public sealed class FolderIconTests
{
    [Theory]
    [InlineData("Music", "music")] [InlineData("MUSIC", "music")] [InlineData("Music 2024", "music")] [InlineData("Holiday pictures", "pictures")] [InlineData("2026-07_photos_raw", "pictures")]
    [InlineData("Work", "work")] [InlineData("Invoices (paid)", "money")] [InlineData("src", "projects")] [InlineData("Workshop", "plain")] [InlineData("New folder", "plain")] [InlineData("2027", "plain")] [InlineData("", "plain")]
    public void The_name_says_what_a_folder_is_for(string name, string kind) => Assert.Equal(kind, FolderIcons.ByName(name).Id);

    [Fact]
    public void Every_icon_can_be_drawn_in_every_style()
    {
        Assert.Equal(FolderIcons.Kinds.Count, FolderIcons.Kinds.Select(k => k.Id).Append("plain").Distinct().Count() - 1);
        Assert.Equal(Enum.GetValues<FolderIconStyle>().Order(), FolderIcons.Styles.Select(s => s.Style).Order());
        Sta.Run(() =>
        {
            // the symbols are in the icon font of this Windows, not an empty box
            var fonts = Theme.IconFont.Split(',').SelectMany(f => new FontFamily(f.Trim()).GetTypefaces()).Select(f => f.TryGetGlyphTypeface(out var g) ? g : null).OfType<GlyphTypeface>().ToList();
            Assert.All(FolderIcons.Kinds, k => Assert.Contains(fonts, f => f.CharacterToGlyphMap.ContainsKey(k.Glyph[0])));
            foreach (var light in new[] { false, true })
            {
                var sheet = new StackPanel { Background = new SolidColorBrush(light ? Colors.White : (Color)ColorConverter.ConvertFromString("#1F222A")) };
                foreach (var (style, _) in FolderIcons.Styles.Where(s => s.Style != FolderIconStyle.Windows))
                    foreach (var size in new[] { 17.0, 48 })
                    {
                        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
                        foreach (var kind in FolderIcons.Kinds.Prepend(FolderIcons.Plain))
                        {
                            var icon = FolderIcons.Draw(style, kind, light);
                            Assert.Same(icon, FolderIcons.Draw(style, kind, light)); Assert.True(icon.IsFrozen);
                            Assert.Equal((24, 24), (icon.Width, icon.Height)); // nothing sticks out, all take the same room
                            var image = FolderIcons.Image(icon, size); image.Margin = new Thickness(0, 0, 52 - size, 0); row.Children.Add(image);
                        }
                        sheet.Children.Add(row);
                    }
                sheet.Measure(new Size(1040, 900)); sheet.Arrange(new Rect(sheet.DesiredSize)); sheet.UpdateLayout();
                Sta.Render(sheet, "folder-icons-" + (light ? "light" : "dark"), 2);
            }
        });
    }

    private static void With(Action<TempDir, MainWindow> check, Action<AppSettings>? configure = null)
    {
        using var t = new TempDir();
        foreach (var n in new[] { "Songs", "Work", "Plans", "Videos", "Downloads", "Invoices" }) t.Dir("in/" + n);
        t.File("in/notes.txt"); t.File("in/Plans/inside/Deep/x.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["in"], s => { s.Theme = ThemeMode.Dark; s.Favourites = new() { t["in/Songs"], t["in/Plans"] }; configure?.Invoke(s); });
            try { Shown(w, "Plans"); check(t, w); }
            finally { w.Close(); }
        });
    }

    private static ImageSource? Shown(MainWindow w, string name)
    {
        ThumbnailImage? row = null;
        Sta.WaitUntil(() => (row = VisualTree.FindDescendants<ThumbnailImage>(w.View!.List).FirstOrDefault(i => i.Item?.Name == name && i.ShownIcon != null)) != null, name + " in the list");
        return row!.ShownIcon;
    }
    private static ImageSource? Favourite(MainWindow w, string name) =>
        VisualTree.FindDescendant<Image>(w.SidebarRowElements.First(r => MainWindow.SidebarRowName(r) == name))?.Source;
    private static ImageSource Icon(string kind, FolderIconStyle style = FolderIconStyle.Flat) =>
        FolderIcons.Draw(style, kind == "plain" ? FolderIcons.Plain : FolderIcons.Kinds.Single(k => k.Id == kind), Theme.IsLight);
    private static MenuItem Entry(MainWindow w, string folder, string icon)
    {
        var menu = w.BuildContextMenu(w.View!, w.View!.Items.Where(i => i.Name == folder).ToList());
        return MainWindowUiTests.Item(menu, icon);
    }

    [Fact]
    public void Folders_have_their_icon_in_the_list_the_thumbnails_and_the_favourites() => With((t, w) =>
    {
        Assert.Equal(FolderIconStyle.Flat, w.Settings.FolderIcons);
        Assert.Same(Icon("music"), Shown(w, "Songs")); Assert.Same(Icon("money"), Shown(w, "Invoices")); Assert.Same(Icon("plain"), Shown(w, "Plans"));
        Assert.Same(w.View!.Items.Single(i => i.Name == "notes.txt").Icon, Shown(w, "notes.txt"));             // files as before
        Assert.Same(Icon("music"), Favourite(w, "Songs")); Assert.Same(Icon("plain"), Favourite(w, "Plans"));
        w.ToggleSidebar(); Assert.Same(Icon("music"), Favourite(w, "Songs")); w.ToggleSidebar();
        w.SetView(96); Sta.DoEvents(200); Assert.Same(Icon("music"), Shown(w, "Songs")); Sta.Render(w, "folder-icons-tiles");
        w.SetView(0); Sta.DoEvents(100);
        w.View.Navigate(FolderView.ThisPC); Sta.WaitUntil(() => w.View.Items.Any(i => i.IsDrive), "drives");
        Assert.Null(FolderIcons.For(w.View.Items[0].FullPath)); Assert.Null(FolderIcons.For(""));             // drives keep theirs
    });

    [Fact]
    public void Each_style_is_shown_at_once_when_chosen_in_Settings() => With((t, w) =>
    {
        foreach (var (style, name) in FolderIcons.Styles)
        {
            var page = w.OpenSettings(null); page.FolderIconChoice.Choose(style); Sta.DoEvents(100);
            Assert.True(page.TrySave()); page.CloseWithoutAsking = true; page.Close(); w.ApplySettings(relist: false, refilter: false); Sta.DoEvents(150);
            Assert.Equal(style, AppSettings.Load().FolderIcons);
            if (style == FolderIconStyle.Windows)
            {
                Assert.Same(w.View!.Items.Single(i => i.Name == "Songs").Icon, Shown(w, "Songs")); Assert.Null(Favourite(w, "Songs")); // Windows' folder, and the star
                Assert.Equal(LocationIcons.Favourite, w.SidebarRows("Favourites")[0].Glyph);
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(w.View!, w.View!.Items.Where(i => i.Name == "Songs").ToList())), i => i.Header as string == "Folder icon");
            }
            else { Assert.Same(Icon("music", style), Shown(w, "Songs")); Assert.Same(Icon("music", style), Favourite(w, "Songs")); }
            Sta.Render(w, "folder-icons-" + name.Replace(' ', '-'), 1.5);
        }
    });

    [Fact]
    public void Another_icon_can_be_picked_and_stays_with_the_folder() => With((t, w) =>
    {
        MainWindowUiTests.Click(Entry(w, "Plans", "Travel")); Sta.DoEvents(50);
        Assert.Same(Icon("travel"), Shown(w, "Plans")); Assert.Same(Icon("travel"), Favourite(w, "Plans")); Assert.Equal("travel", AppSettings.Load().FolderIconPicks[t["in/Plans"]]);
        MainWindowUiTests.Click(MainWindowUiTests.Item(w.SidebarMenuForTest("Songs"), "Plain folder")); Sta.DoEvents(50);
        Assert.Same(Icon("plain"), Shown(w, "Songs"));                                                          // also against its name
        w.PickFolderIcon([t["in/Plans/inside/Deep"]], "books");

        var item = w.View!.Items.Single(i => i.Name == "Plans");
        Assert.Null(w.CommitRename(w.View, item, "Plans 2")); Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "Plans 2"), "renamed");
        Assert.Same(Icon("travel"), Shown(w, "Plans 2"));
        Assert.Equal(new[] { t["in/Plans 2"], t["in/Plans 2/inside/Deep"], t["in/Songs"] }, AppSettings.Load().FolderIconPicks.Keys.Order());
        w.RunCommand("Undo"); Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "Plans"), "undone"); Assert.Same(Icon("travel"), Shown(w, "Plans"));

        MainWindowUiTests.Click(Entry(w, "Plans", "Chosen by name")); MainWindowUiTests.Click(Entry(w, "Songs", "Chosen by name")); Sta.DoEvents(50);
        Assert.Same(Icon("plain"), Shown(w, "Plans")); Assert.Same(Icon("music"), Shown(w, "Songs")); Assert.Single(AppSettings.Load().FolderIconPicks);
    });
}
