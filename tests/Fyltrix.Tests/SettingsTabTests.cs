using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Settings as a tab: beside folders, never mistaken for one, and nothing gets lost or overwritten.</summary>
[Collection("UI")]
public class SettingsTabTests
{
    private static void WithWindow(Action<TempDir, MainWindow> check, Action<AppSettings>? configure = null)
    {
        using var t = new TempDir();
        t.File("a.txt"); t.File("Work/b.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => { s.Theme = ThemeMode.Dark; configure?.Invoke(s); });
            while (w.TabCountForTest > 1) w.CloseTabForTest(0); // the Desktop tab a start with a folder also has
            try { check(t, w); }
            finally
            {
                if (w.SettingsTab is { } page) page.CloseWithoutAsking = true;
                w.Settings.ConfirmCloseTabs = false;
                w.Close();
                Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
            }
        });
    }

    private static CheckBox Box(SettingsPage page, string text)
    {
        static IEnumerable<DependencyObject> All(DependencyObject o) => LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>().SelectMany(c => All(c).Prepend(c));
        return All(page).OfType<CheckBox>().First(c => (c.Content as TextBlock)?.Text.StartsWith(text) == true);
    }

    private static Visibility ButtonShown(MainWindow w, string id) => w.ToolbarForTest.Single(b => b.Id == id).Element.IsVisible ? Visibility.Visible : Visibility.Collapsed;

    [Fact]
    public void Settings_replaces_the_folder_parts_keeps_the_sidebar_and_leads_back() => WithWindow((t, w) =>
    {
        w.SetPreviewVisibleForTest(true);
        Sta.DoEvents(100);
        double preview = w.PreviewForTest.ActualWidth;
        var page = w.OpenSettings(null);
        Sta.DoEvents(200);
        Assert.True(page.IsVisible);
        Assert.Null(w.View); // nothing can act on a folder that isn't shown
        Assert.False(w.PreviewForTest.IsVisible);
        Assert.Equal(Visibility.Collapsed, ButtonShown(w, "new"));
        Assert.True(w.SidebarRowElements[0].IsVisible);
        Assert.Null(w.SelectedSidebarRow);
        Assert.True(page.SearchBox.IsVisible);
        Assert.True(page.ActualWidth > w.ActualWidth - 300, $"{page.ActualWidth} of {w.ActualWidth}"); // all but the sidebar: the preview's room too
        Sta.Render(w, "settings-tab");

        w.ActivateTabForTest(0);
        Sta.DoEvents(200);
        Assert.Equal(t.Path, w.View!.CurrentPath);
        Assert.Equal(Visibility.Visible, ButtonShown(w, "new"));
        Assert.Equal(preview, w.PreviewForTest.ActualWidth, 1.0);
        Assert.False(page.IsVisible);
        Assert.Equal(2, w.TabCountForTest);

        // a place in the sidebar opens in the folder tab, not in Settings
        w.OpenSettings(null);
        w.Settings.Favourites.Add(t["Work"]);
        w.RebuildSidebarForTest();
        var row = w.SidebarRowElements.First(r => MainWindow.SidebarRowName(r) == "Work");
        row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
        Assert.Equal(t["Work"], w.View!.CurrentPath);
        Assert.Equal(2, w.TabCountForTest);
    });

    [Fact]
    public void Settings_is_never_saved_as_a_folder_and_closing_it_returns_to_the_folder() => WithWindow((t, w) =>
    {
        w.AddTabForTest(t["Work"]);
        w.ActivateTabForTest(0);
        var page = w.OpenSettings("Sidebar");
        Assert.True(page.Close());
        Assert.Equal(t.Path, w.View!.CurrentPath); // the tab it was opened from, not its neighbour
        w.OpenSettings(null);
        w.SaveSettingsForTest();
        var saved = AppSettings.Load();
        Assert.Equal(new[] { t.Path, t["Work"] }, saved.OpenTabs);
        Assert.Equal(0, saved.ActiveTab);

        // the last folder tabs can go: closing Settings then opens a folder again
        w.CloseTabForTest(0); w.CloseTabForTest(0);
        Assert.Equal(1, w.TabCountForTest);
        Assert.Null(w.View);
        w.SettingsTab!.Close();                                          // its own Close: the window goes on with a folder
        Assert.Equal(1, w.TabCountForTest);
        Assert.NotNull(w.View);
    });

    [Fact]
    public void Changes_made_elsewhere_are_followed_and_never_overwritten() => WithWindow((t, w) =>
    {
        var page = w.OpenSettings(null);
        var hidden = Box(page, "Show hidden files");
        var icons = Box(page, "Show folder icons in tabs");
        Assert.False(hidden.IsChecked);
        icons.IsChecked = false; // a change of the user's, not applied
        Sta.DoEvents(150);

        w.ActivateTabForTest(0);
        w.Settings.ShowHidden = true;       // as Ctrl+H does
        w.Settings.HtmlScripts = true;      // as "Scripts on" in a preview does
        w.OpenSettings(null);
        Assert.True(hidden.IsChecked);
        Assert.Equal(new[] { "Show folder icons in tabs: on \u2192 off" }, page.UnsavedChanges);
        Assert.Empty(page.AppliedChanges);

        // without coming back to the tab in between, too
        w.Settings.ShowHidden = false;
        Assert.True(page.TrySave());
        var saved = AppSettings.Load();
        Assert.Equal((false, true, false), (saved.ShowHidden, saved.HtmlScripts, saved.ShowTabIcons));
        Assert.False(hidden.IsChecked);
        Assert.Empty(page.UnsavedChanges);
    });

    [Fact]
    public void Closing_the_window_asks_about_unsaved_settings() => WithWindow((t, w) =>
    {
        w.Settings.ConfirmCloseTabs = false;
        var page = w.OpenSettings(null);
        page.ColourChoice.SelectedIndex = 1;
        Sta.DoEvents(150);
        w.ActivateTabForTest(0); // also when another tab is shown
        int asked = 0;
        bool? answer = null;
        page.AskAboutChanges = _ => { asked++; return answer; };
        w.Close();
        Assert.True(w.IsLoaded);
        Assert.True(page.IsOpen);
        answer = false;
        w.Close();
        Assert.Equal(2, asked);
        Assert.False(page.IsOpen);
        Assert.Equal(ThemeColour.Blue, AppSettings.Load().Colour);
    });

    [Fact]
    public void Search_finds_settings_in_every_category() => WithWindow((t, w) =>
    {
        var page = w.OpenSettings(null);
        Sta.DoEvents(100);
        List<string> Shown() => page.Tabs.Items.OfType<TabItem>().Where(i => i.Visibility == Visibility.Visible).Select(i => (string)i.Header).ToList();
        page.SearchBox.Text = "ffmpeg";
        Assert.Equal(new[] { "Advanced" }, Shown());
        Assert.Equal("Advanced", ((TabItem)page.Tabs.SelectedItem).Header);
        Assert.Equal(Visibility.Collapsed, Box(page, "Open archives").Visibility);
        page.SearchBox.Text = "extensions";
        Assert.Contains("Appearance", Shown());
        Assert.Equal(Visibility.Visible, Box(page, "Show file extensions").Visibility);
        Assert.Equal(Visibility.Collapsed, Box(page, "Show hidden files").Visibility);
        Sta.DoEvents(100);
        Sta.Render(w, "settings-tab-search");
        page.SearchBox.Text = "sidebar"; // a category's own name keeps all of it
        Assert.Equal(Visibility.Visible, Box(page, "Quick access").Visibility);
        page.SearchBox.Text = "no such thing";
        Assert.Contains("no such thing", page.NoMatchText);
        page.SearchBox.Text = "";
        Assert.Equal(11, Shown().Count);
        Assert.Null(page.NoMatchText);
        Assert.Equal(Visibility.Visible, Box(page, "Show hidden files").Visibility);
        Assert.Empty(page.UnsavedChanges); // searching changes nothing
    });

    [Fact]
    public void The_start_folder_can_be_seen_and_typed() => WithWindow((t, w) =>
    {
        var page = w.OpenSettings("Navigation");
        Sta.DoEvents(150);
        var typed = (TextBox)page.StartupFolderBox.Template.FindName("PART_EditableTextBox", page.StartupFolderBox);
        Assert.True(typed.IsVisible);
        Assert.Equal("Desktop", typed.Text);
        typed.Text = "nowhere";
        Assert.False(page.TrySave());
        Assert.Contains("nowhere", page.Texts.First());
        page.SelectTab("Search"); // looking around keeps the message
        Sta.DoEvents(50);
        Assert.Contains("nowhere", page.Texts.First());
        typed.Text = t["Work"];
        Assert.Equal("", page.Texts.First());
        Assert.True(page.TrySave());
        Assert.Equal(t["Work"], AppSettings.Load().StartupFolder);
    });

    [Fact]
    public void No_menu_action_is_cut_off_in_the_list() => WithWindow((t, w) =>
    {
        var page = w.OpenSettings("Context menu");
        Sta.DoEvents(150);
        foreach (var box in page.MenuActionChecks.Values)
        {
            var text = VisualTree.FindDescendants<TextBlock>(box).First();
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(24 + text.DesiredSize.Width <= box.Width, $"{text.Text} needs {24 + text.DesiredSize.Width}");
        }
    });

    [Fact]
    public void Reset_shows_a_category_s_defaults_and_keeps_them_only_when_applied() => WithWindow((t, w) =>
    {
        var page = w.OpenSettings("Advanced");
        page.ResetPage("Advanced");
        Assert.Contains("Extraction limit (GB): 3 \u2192 " + new AppSettings().ArchiveMaxTotalGB, page.UnsavedChanges);
        Assert.Equal(3, AppSettings.Load().ArchiveMaxTotalGB);
        Assert.DoesNotContain(page.UnsavedChanges, c => c.StartsWith("Show hidden")); // another category
        Assert.True(page.TrySave());
        Assert.Equal(new AppSettings().ArchiveMaxTotalGB, AppSettings.Load().ArchiveMaxTotalGB);
        Assert.True(AppSettings.Load().ShowHidden);
    }, s => { s.ArchiveMaxTotalGB = 3; s.ShowHidden = true; s.Save(); });

    [Theory]
    [InlineData(540, 360)]
    [InlineData(1100, 700)]
    [InlineData(1900, 1000)]
    public void Everything_in_the_tab_fits_the_window(double width, double height) => WithWindow((t, w) =>
    {
        w.Width = width; w.Height = height;
        var page = w.OpenSettings(null);
        Sta.DoEvents(200);
        var content = (FrameworkElement)w.Content;
        foreach (var e in VisualTree.FindDescendants<Button>(page).Where(b => b.Content is "Save" or "Apply" or "Close").Cast<FrameworkElement>().Append(page.SearchBox).Concat(page.Tabs.Items.OfType<TabItem>().Take(width < 1000 ? 1 : 9)))
        {
            var end = e.TranslatePoint(new Point(e.ActualWidth, e.ActualHeight), content);
            Assert.True(end.X <= content.ActualWidth && end.Y <= content.ActualHeight, $"{e} ends at {end}");
        }
        foreach (var list in VisualTree.FindDescendants<ComboBox>(page).Where(c => c.IsVisible))
            Assert.True(list.TranslatePoint(new Point(list.ActualWidth, 0), page).X <= page.ActualWidth, $"a list {list.ActualWidth} wide is cut off");
        // room for the settings themselves, and the category names can be reached
        Assert.True(VisualTree.FindDescendants<ScrollViewer>(page).Max(s => s.ActualHeight) > 60, "no room for the settings");
        page.SelectTab("Updates");
        Sta.DoEvents(100);
        var last = page.Tabs.Items.OfType<TabItem>().Last();
        last.BringIntoView();
        Sta.DoEvents(100);
        Assert.InRange(last.TranslatePoint(new Point(last.ActualWidth, 0), content).X, 0, content.ActualWidth);
        page.SelectTab("Appearance");
        page.Tabs.Items.OfType<TabItem>().First().BringIntoView();
        Sta.DoEvents(100);
        Sta.Render(w, $"settings-tab-{width}");
    });

    // ------------------------------------------------------------------ every setting of the last release

    /// <summary>All settings of 0.1.14, with their types. Never shorten this: an update refuses to start with a settings file that
    /// has a setting it doesn't know, and going back to an older version needs them too.</summary>
    private static readonly string[] SettingsOf0114 =
    {
        "UpdateMode UpdateMode",
        "List<string> Favourites",
        "List<string> OpenTabs",
        "int ActiveTab",
        "double WindowLeft",
        "double WindowTop",
        "double WindowWidth",
        "double WindowHeight",
        "bool WindowMaximized",
        "bool PreviewVisible",
        "double SidebarWidth",
        "double PreviewWidth",
        "bool ShowHidden",
        "int ViewTileSize",
        "Dictionary<string, int> FolderViews",
        "bool HtmlScripts",
        "List<string> GroupByDateFolders",
        "string FfmpegPath",
        "List<CustomAction> CustomActions",
        "List<IdeEntry> Ides",
        "List<string> HiddenNewTypes",
        "bool AutomationEnabled",
        "SearchScope SearchScope",
        "List<string> RecentFolders",
        "ThemeMode Theme",
        "bool ShowExtensions",
        "bool ShowTabIcons",
        "PreviewStartup PreviewAtStartup",
        "bool RestoreTabs",
        "string StartupFolder",
        "NewTabTarget NewTabOpens",
        "bool ConfirmCloseTabs",
        "bool ShowQuickAccess",
        "bool ShowFavourites",
        "bool ShowRecent",
        "List<string> HiddenQuickAccess",
        "List<string> CollapsedSections",
        "bool RememberSidebarState",
        "bool TrackRecent",
        "bool RememberFolderViews",
        "string DefaultSort",
        "bool DefaultSortAscending",
        "List<string> HiddenMenuActions",
        "List<string> HiddenToolbarButtons",
        "bool ShowFileOperationLabels",
        "bool ShowSecondaryToolbarLabels",
        "List<string> ToolbarExtras",
        "bool FilterWhileTyping",
        "Tools.ItemTypeFilter SearchFinds",
        "bool OpenArchivesAsFolders",
        "double ArchiveMaxTotalGB",
        "double ArchiveMaxRatio",
        "int ArchivePreviewMaxMB",
    };

    private static string TypeName(Type t) => t.IsGenericType ? t.Name.Split('`')[0] + "<" + string.Join(", ", t.GetGenericArguments().Select(TypeName)) + ">"
        : t == typeof(bool) ? "bool" : t == typeof(int) ? "int" : t == typeof(double) ? "double" : t == typeof(string) ? "string" : t == typeof(long) ? "long" : t.Name;

    [Fact]
    public void Every_setting_of_the_last_release_still_exists_and_survives_the_Settings_page() => WithWindow((t, w) =>
    {
        foreach (var setting in SettingsOf0114)
        {
            var (type, name) = (setting[..setting.LastIndexOf(' ')], setting[(setting.LastIndexOf(' ') + 1)..]);
            var p = typeof(AppSettings).GetProperty(name);
            Assert.True(p != null, name + " is gone");
            Assert.EndsWith(TypeName(p!.PropertyType), type);
        }
        // a different value in every simple setting and in the lists
        var s = w.Settings;
        foreach (var p in typeof(AppSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite && p.CanRead && !p.Name.StartsWith("Window")))
        {
            var v = p.GetValue(s);
            if (v is bool b) p.SetValue(s, !b);
            else if (v is Enum e && e is not (ThemeMode or ThemeColour or Density)) p.SetValue(s, Enum.GetValues(p.PropertyType).Cast<object>().First(x => !x.Equals(e)));
            else if (v is List<string> list) p.SetValue(s, list.Append("kept-" + p.Name).ToList());
        }
        s.AutomationEnabled = false;
        s.ViewTileSize = 96; s.DefaultSort = "Size"; s.ArchiveMaxTotalGB = 7; s.ArchiveMaxRatio = 77; s.ArchivePreviewMaxMB = 17; s.StartupFolder = t["Work"];
        s.HiddenQuickAccess = new() { "Music" }; s.HiddenMenuActions = new() { "properties" }; s.HiddenToolbarButtons = new() { "cut" }; s.ToolbarExtras = new() { "New tab" };
        Assert.True(s.Save());
        var file = Path.Combine(AppSettings.Folder, "settings.json");
        var before = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(file))!;

        var page = w.OpenSettings(null);
        Assert.Empty(page.UnsavedChanges);
        Assert.True(page.TrySave()); // nothing changed: nothing may change
        var after = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(file))!;
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        var different = before.Keys.Where(k => k != "Ides" && before[k].GetRawText() != after[k].GetRawText()).ToList(); // Ides also lists the programs found on this PC
        Assert.True(different.Count == 0, string.Join(", ", different.Select(k => $"{k}: {before[k]} -> {after[k]}")));
        AppSettings.LoadForUpdateTrial(); // what a new version does first
    });
}
