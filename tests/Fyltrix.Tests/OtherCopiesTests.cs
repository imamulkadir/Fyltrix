using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.Core.Tools;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Several running copies of Fyltrix share settings.json and tags.json: none may undo what another one saved.</summary>
[Collection("UI")]
public class OtherCopiesTests
{
    private static void WithFolder(Action<TempDir> test)
    {
        using var t = new TempDir();
        var previous = AppSettings.Folder;
        AppSettings.Folder = t.Dir("_settings");
        try { test(t); }
        finally { AppSettings.Folder = previous; }
    }

    private static string Merge(string before, string ours, string theirs) =>
        SettingsMerge.Merge(JsonNode.Parse(before), JsonNode.Parse(ours), JsonNode.Parse(theirs))!.ToJsonString().Replace("\"", "'");

    [Theory]
    [InlineData("['a']", "['a','x']", "['a','y']", "['a','x','y']")]                 // both added
    [InlineData("['a','b','c']", "['a','c']", "['a','b','c','y']", "['a','c','y']")] // one removed, one added
    [InlineData("['a','b','c']", "['b','c']", "['a','b']", "['b']")]                 // both removed
    [InlineData("['a','b','c']", "['c','a','b']", "['a','b','c','y']", "['c','y','a','b']")] // we moved, they added behind c
    [InlineData("['a','b']", "['a','b','x']", "['b','a']", "['b','x','a']")]         // they moved, we added behind b
    [InlineData("['a','b']", "['x','a','b']", "['y','a','b']", "['x','y','a','b']")] // both visited a folder
    [InlineData("['a','a']", "['a','a','x']", "['a','a','y']", "['a','a','x','y']")] // the same twice
    [InlineData("[]", "['x']", "['x']", "['x']")]
    public void Lists_keep_what_each_copy_did(string before, string ours, string theirs, string expected)
    {
        static string J(string s) => s.Replace("'", "\"");
        Assert.Equal(expected, Merge(J(before), J(ours), J(theirs)));
    }

    [Fact]
    public void Entries_are_put_together_by_name_and_a_change_beats_a_removal()
    {
        static string J(string s) => s.Replace("'", "\"");
        // the same entry changed in different places
        Assert.Equal("[{'Name':'A','P':2,'Q':2}]", Merge(J("[{'Name':'A','P':1,'Q':1}]"), J("[{'Name':'A','P':2,'Q':1}]"), J("[{'Name':'A','P':1,'Q':2}]")));
        // changed here, removed there; and the other way round
        Assert.Equal("[{'Name':'A','P':2}]", Merge(J("[{'Name':'A','P':1},{'Name':'B'}]"), J("[{'Name':'A','P':2}]"), J("[{'Name':'B'}]")));
        Assert.Equal("{'C:\\\\a':48}", Merge(J("{'C:\\\\a':0,'D:':0}"), J("{'D:':0}"), J("{'c:\\\\A':48}")).Replace("c:\\\\A", "C:\\\\a"));
        // the same value changed in both: the one saved last
        Assert.Equal("{'T':1,'U':5}", Merge(J("{'T':0,'U':0}"), J("{'T':1,'U':0}"), J("{'T':2,'U':5}")));
    }

    [Fact]
    public void Closing_one_copy_keeps_everything_changed_in_another() => WithFolder(_ =>
    {
        new AppSettings { Favourites = { @"C:\Old" } }.Save();
        var (first, second) = (AppSettings.Load(), AppSettings.Load());
        first.Theme = ThemeMode.Light;
        first.TextSize = TextSize.Large;
        first.Favourites.Add(@"C:\New");
        first.SetFolderView(@"C:\Pics", 160);
        first.SetGroupedByDate(@"C:\Pics", true);
        first.CustomActions.Add(new CustomAction { Name = "Mine", Program = "a.exe" });
        first.SavedSearches.Add(new SearchCriteria { Title = "Big" });
        first.PreviewVisible = !first.PreviewVisible;
        Assert.True(first.Save());
        bool preview = first.PreviewVisible;

        second.Favourites.Add(@"C:\Other");
        second.SetFolderView(@"C:\Docs", 48);
        second.OpenTabs = new() { @"C:\Docs" };
        second.WindowLeft = 5;
        Assert.True(second.Save(closing: true));

        var next = AppSettings.Load();
        Assert.Equal(ThemeMode.Light, next.Theme);
        Assert.Equal(TextSize.Large, next.TextSize);
        Assert.Equal(new[] { @"C:\Old", @"C:\New", @"C:\Other" }.Order(), next.Favourites.Order());
        Assert.Equal(160, next.ViewFor(@"C:\Pics"));
        Assert.Equal(48, next.ViewFor(@"C:\Docs"));
        Assert.True(next.IsGroupedByDate(@"C:\Pics"));
        Assert.Equal("Mine", Assert.Single(next.CustomActions).Name);
        Assert.Equal("Big", Assert.Single(next.SavedSearches).Title);
        Assert.Equal(preview, next.PreviewVisible);
        Assert.Equal(@"C:\Docs", Assert.Single(next.OpenTabs));
        Assert.Equal(5, next.WindowLeft);
    });

    [Fact]
    public void The_copy_closed_last_leaves_its_tabs_and_window_also_when_they_never_changed() => WithFolder(_ =>
    {
        new AppSettings { OpenTabs = { @"C:\A" }, WindowWidth = 1000 }.Save();
        var (first, second) = (AppSettings.Load(), AppSettings.Load());
        first.OpenTabs = new() { @"C:\B", @"C:\C" };
        first.ActiveTab = 1;
        first.WindowWidth = 1200;
        first.Save(closing: true);
        second.Save(); // not closing: the window's own things wait
        Assert.Equal(2, AppSettings.Load().OpenTabs.Count);
        second.Save(closing: true);
        var next = AppSettings.Load();
        Assert.Equal(new[] { @"C:\A" }, next.OpenTabs);
        Assert.Equal(0, next.ActiveTab);
        Assert.Equal(1000, next.WindowWidth);
    });

    [Fact]
    public void Removing_stays_removed_and_the_later_change_wins() => WithFolder(_ =>
    {
        new AppSettings { Favourites = { @"C:\A", @"C:\B" }, RecentFolders = Enumerable.Range(0, 15).Select(i => $@"C:\r{i}").ToList() }.Save();
        var (first, second) = (AppSettings.Load(), AppSettings.Load());
        first.Favourites.Remove(@"C:\A");
        first.Colour = ThemeColour.Green;
        first.AddRecent(@"C:\one");
        first.Save();
        second.Colour = ThemeColour.Amber;
        second.AddRecent(@"C:\two");
        second.Save();
        first.Save(); // nothing new here: it must not bring its colour back
        var next = AppSettings.Load();
        Assert.Equal(new[] { @"C:\B" }, next.Favourites);
        Assert.Equal(ThemeColour.Amber, next.Colour);
        Assert.Equal(15, next.RecentFolders.Count);
        Assert.Contains(@"C:\one", next.RecentFolders);
        Assert.Contains(@"C:\two", next.RecentFolders);
    });

    [Fact]
    public void Many_copies_saving_at_the_same_moment_lose_nothing() => WithFolder(t =>
    {
        new AppSettings().Save();
        var problems = new System.Collections.Concurrent.ConcurrentQueue<string>();
        void Run(int copy)
        {
            var (settings, tags) = (AppSettings.Load(), new TagStore());
            for (int i = 0; i < 20; i++)
            {
                settings.Favourites.Add($@"C:\{copy}-{i}");
                if (!settings.Save()) problems.Enqueue(settings.SaveProblem!);
                tags.SetLabel(new[] { t[$"{copy}-{i}.txt"] }, ColorLabel.Red);
            }
        }
        var threads = Enumerable.Range(0, 4).Select(copy => new Thread(() => Run(copy))).ToList();
        threads.ForEach(x => x.Start());
        threads.ForEach(x => x.Join());
        Assert.Empty(problems);
        Assert.Equal(80, AppSettings.Load().Favourites.Distinct().Count());
        Assert.Equal(80, new TagStore().PathsWithLabel(ColorLabel.Red).Count);
        Assert.Equal(new[] { "settings.json", "tags.json" }, Directory.GetFiles(AppSettings.Folder).Select(Path.GetFileName).Order()); // no locks or temporary files left
    });

    [Fact]
    public void A_file_damaged_while_running_is_kept_before_it_is_replaced() => WithFolder(_ =>
    {
        new AppSettings { StartupFolder = @"C:\Work" }.Save();
        var settings = AppSettings.Load();
        File.WriteAllText(Path.Combine(AppSettings.Folder, "settings.json"), "{ half");
        Assert.False(settings.TakeOver());
        Assert.True(settings.Save());
        Assert.Equal("{ half", File.ReadAllText(Assert.Single(Directory.GetFiles(AppSettings.Folder, "settings.unreadable-*.json"))));
        Assert.Equal(@"C:\Work", AppSettings.Load().StartupFolder);
    });

    [Fact]
    public void Tags_of_several_copies_add_up() => WithFolder(t =>
    {
        string a = t.File("a.txt"), b = t.File("b.txt"), moved = t["moved.txt"];
        var (first, second) = (new TagStore(), new TagStore());
        first.AllTags(); second.AllTags(); // both have read the file
        first.SetTags(new[] { a }, new[] { "invoice" }, Array.Empty<string>());
        first.SetLabel(new[] { a }, ColorLabel.Red);
        second.SetLabel(new[] { b }, ColorLabel.Blue);
        second.Move(a, moved); // tagged in the other copy only
        var next = new TagStore();
        Assert.Equal(new[] { "invoice" }, next.Get(moved)!.Tags);
        Assert.Equal(ColorLabel.Red, next.Get(moved)!.Label);
        Assert.Equal(ColorLabel.Blue, next.Get(b)!.Label);

        int told = 0;
        first.Changed += (_, _) => told++;
        first.Refresh();
        first.Refresh(); // nothing new the second time
        Assert.Equal(1, told);
        Assert.Null(first.Get(a));
        Assert.NotNull(first.Get(b));
    });

    /// <summary>A window that follows, and the settings of another copy.</summary>
    private static void WithWindow(Action<TempDir, MainWindow, AppSettings> check)
    {
        using var t = new TempDir();
        t.File("a.txt"); t.File("b.txt"); t.Dir("Work");
        var previous = AppSettings.Folder;
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => { s.Theme = ThemeMode.Dark; s.RestoreTabs = false; });
            try
            {
                w.Settings.Save();
                w.FollowOtherCopies();
                Sta.DoEvents(400);
                check(t, w, AppSettings.Load());
            }
            finally
            {
                if (w.SettingsTab is { } page) page.CloseWithoutAsking = true;
                w.Settings.ConfirmCloseTabs = false;
                w.Close();
                Theme.Change(System.Windows.Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
                AppSettings.Folder = previous;
            }
        });
    }

    [Fact]
    public void An_open_window_shows_what_another_copy_saves_but_keeps_its_own_tabs_and_size() => WithWindow((t, w, other) =>
    {
        var tabs = w.TabViews.Select(v => v.CurrentPath).ToList();
        var (width, rail, preview) = (w.Width, w.Settings.SidebarCollapsed, w.Settings.PreviewVisible);
        other.Theme = ThemeMode.Light;
        other.ShowExtensions = false;
        other.Favourites.Add(t["Work"]);
        other.SetFolderView(AppSettings.ViewKey(t.Path), 96);
        other.OpenTabs = new() { t["Work"] };
        other.WindowWidth = 900;
        other.SidebarCollapsed = !rail;
        other.PreviewVisible = !preview;
        other.Save(closing: true);
        Sta.WaitUntil(() => w.Settings.Theme == ThemeMode.Light, "the other copy's theme");
        Assert.True(Theme.IsLight);
        Assert.Contains(t["Work"], w.Settings.Favourites);
        Assert.Contains(w.SidebarRowElements, r => System.Windows.Automation.AutomationProperties.GetName(r) == "Work");
        Assert.Equal(96, MainWindow.ShownView(w.View!));
        Assert.True(FileItem.HideExtensions);
        Assert.Equal(tabs, w.TabViews.Select(v => v.CurrentPath));
        Assert.Equal((width, rail, preview), (w.Width, w.Settings.SidebarCollapsed, w.Settings.PreviewVisible));

        new TagStore().SetLabel(new[] { t["a.txt"] }, ColorLabel.Green);
        Sta.WaitUntil(() => TagStore.Shared.PathsWithLabel(ColorLabel.Green).Count == 1, "the other copy's label");
    });

    [Fact]
    public void Choices_not_applied_yet_stay_over_what_another_copy_applies() => WithWindow((t, w, other) =>
    {
        var page = w.OpenSettings(null);
        Sta.DoEvents(200);
        page.ThemeChoice.SelectedItem = page.ThemeChoice.Items.OfType<ListBoxItem>().First(i => Equals(i.Tag, ThemeMode.Light));
        Sta.WaitUntil(() => Theme.IsLight, "preview");
        other.Theme = ThemeMode.System;
        other.Colour = ThemeColour.Green;
        other.ShowHidden = true;
        other.ToolbarExtras = new() { "Close tab" };
        other.Ides.Add(new IdeEntry { Id = "custom-1", Name = "Theirs", Program = "notepad.exe", IsCustom = true });
        other.Save();
        Sta.WaitUntil(() => w.Settings.Colour == ThemeColour.Green, "the other copy's colour");
        Assert.True(Theme.IsLight); // still the preview
        Assert.Contains("Light", Assert.Single(page.UnsavedChanges));
        Assert.Contains(page.IdeItems, i => i.Name == "Theirs");

        Assert.True(page.TrySave()); // writes the whole page: only the theme is a change
        var saved = AppSettings.Load();
        Assert.Equal((ThemeMode.Light, ThemeColour.Green, true), (saved.Theme, saved.Colour, saved.ShowHidden));
        Assert.Equal(new[] { "Close tab" }, saved.ToolbarExtras);
        Assert.Contains(saved.Ides, i => i.Name == "Theirs");
    });

    [Fact]
    public void Discarding_goes_back_to_what_the_other_copy_applied() => WithWindow((t, w, other) =>
    {
        var page = w.OpenSettings(null);
        Sta.DoEvents(200);
        page.ColourChoice.SelectedItem = page.ColourChoice.Items.OfType<ListBoxItem>().First(i => Equals(i.Tag, ThemeColour.Amber));
        Sta.WaitUntil(() => w.Settings.Colour == ThemeColour.Amber, "preview");
        other.Colour = ThemeColour.Green;
        other.Save();
        Sta.WaitUntil(() => page.UnsavedChanges.Any(c => c.Contains("Green")), "the other copy's colour as the applied one");
        page.CloseWithoutAsking = true;
        page.Close();
        Assert.Equal(ThemeColour.Green, w.Settings.Colour);
        Assert.Equal(ThemeColour.Green, AppSettings.Load().Colour);
    });

    [Fact]
    public void Nothing_changes_under_a_name_being_typed() => WithWindow((t, w, other) =>
    {
        FolderView.BehindDialogForTest = true; // the test window never has the keyboard
        try
        {
            w.View!.SelectPaths(new[] { t["a.txt"] });
            w.HandleFileShortcut(System.Windows.Input.Key.F2, false, false);
            Sta.WaitUntil(() => w.View.RenameBox is { IsVisible: true }, "name box");
            other.ShowExtensions = false;
            other.Save();
            Sta.DoEvents(900);
            Assert.True(w.View.IsRenaming);
            Assert.True(w.Settings.ShowExtensions);
            w.View.CancelRename();
            Sta.WaitUntil(() => !w.Settings.ShowExtensions, "the change once the name is done");
        }
        finally { FolderView.BehindDialogForTest = null; }
    });

    [Fact]
    public void Automation_rules_run_in_one_copy_and_another_takes_over() 
    {
        var wait = MainWindow.AutomationWait;
        MainWindow.AutomationWait = TimeSpan.FromMilliseconds(150);
        try
        {
            WithWindow((t, w, other) =>
            {
                var turn = SharedFile.TryHold(Core.Automation.AutomationStore.FilePath + ".run"); // the other copy runs them
                Assert.NotNull(turn);
                other.AutomationEnabled = true;
                other.Save();
                Sta.WaitUntil(() => w.Settings.AutomationEnabled, "the switch");
                Sta.DoEvents(500);
                Assert.False(w.AutomationRunsForTest);
                turn!.Dispose(); // it closes
                Sta.WaitUntil(() => w.AutomationRunsForTest, "taking over");
                Assert.Null(SharedFile.TryHold(Core.Automation.AutomationStore.FilePath + ".run"));

                // rules changed in another copy are run from then on
                var before = w.AutomationForTest;
                Core.Automation.AutomationStore.Save(new[] { new Core.Automation.AutomationRule { Name = "new", Enabled = false } });
                Sta.WaitUntil(() => w.AutomationForTest != before && w.AutomationRunsForTest, "the new rules");

                other.AutomationEnabled = false;
                other.Save();
                Sta.WaitUntil(() => !w.AutomationRunsForTest, "switched off");
                using var free = SharedFile.TryHold(Core.Automation.AutomationStore.FilePath + ".run");
                Assert.NotNull(free);
            });
        }
        finally { MainWindow.AutomationWait = wait; }
    }
}
