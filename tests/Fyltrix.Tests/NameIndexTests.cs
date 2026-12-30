using Fyltrix.Core;
using Fyltrix.Core.Search;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The index of names may only make a search faster: it must find what a search on the disk finds, whatever happened to the files.</summary>
[Collection("UI")]
public sealed class NameIndexTests
{
    private static readonly string[] Patterns = { "*a*", "*report*", "*.txt", "*", "?1*", "*e?1.*", "report", "*b.*", "*Ä*", "*no such name*", "*.*", "a*.pdf" };

    private static EnumerationOptions Rules(bool hidden, bool matchCase = false) => new()
    {
        RecurseSubdirectories = true, IgnoreInaccessible = true, MatchType = MatchType.Win32, MatchCasing = matchCase ? MatchCasing.CaseSensitive : MatchCasing.CaseInsensitive,
        AttributesToSkip = hidden ? FileAttributes.ReparsePoint : FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };
    private static List<string> OnDisk(string root, string pattern, bool hidden = false, bool matchCase = false) =>
        new DirectoryInfo(root).EnumerateFileSystemInfos(pattern, Rules(hidden, matchCase)).Select(i => i.FullName).Order(StringComparer.Ordinal).ToList();
    private static List<string> WithIndex(NameIndex? index, string root, string pattern, bool hidden = false, bool matchCase = false) =>
        NameSearch.Find(root, pattern, Rules(hidden, matchCase), hidden, index, default).Select(i => i.FullName).Order(StringComparer.Ordinal).ToList();

    private static NameIndex Index(TempDir t, bool hidden, params string[] folders)
    {
        var index = new NameIndex(t["index/names.bin"]) { Settle = TimeSpan.FromMilliseconds(60) };
        index.Use(folders, hidden); Wait(() => index.IsCurrent, "the folders are read");
        return index;
    }
    private static void Wait(Func<bool> done, string what)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!done()) { Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), what); Thread.Sleep(15); }
    }
    private static void SameEverywhere(NameIndex index, string root, bool hidden = false)
    {
        foreach (var pattern in Patterns)
            foreach (var matchCase in new[] { false, true })
            {
                List<string> disk = OnDisk(root, pattern, hidden, matchCase), found = WithIndex(index, root, pattern, hidden, matchCase);
                Assert.True(disk.SequenceEqual(found), $"{pattern} {matchCase}: {disk.Count} on the disk, {found.Count} found; missing {string.Join(", ", disk.Except(found).Take(3))}; too many {string.Join(", ", found.Except(disk).Take(3))}; twice {found.Count - found.Distinct().Count()}");
            }
        Wait(() => index.Find(root, "*a*", false, hidden)?.Complete == true, "the index answers");
    }

    private static string Tree(TempDir t, int files = 900)
    {
        var random = new Random(11); string[] words = { "Report", "report", "alpha", "Beta", "ärger", "ÄRGER", "e1", "x1", "notes", "a b" }; string[] ext = { ".txt", ".TXT", ".pdf", "", ".b.c" };
        var folders = new List<string> { t.Dir("files") };
        for (int i = 0; i < 70; i++) folders.Add(Directory.CreateDirectory(Path.Combine(folders[random.Next(folders.Count)], $"{words[random.Next(words.Length)]} {i}")).FullName);
        for (int i = 0; i < files; i++) File.WriteAllText(Path.Combine(folders[random.Next(folders.Count)], $"{words[random.Next(words.Length)]}{i}{ext[random.Next(ext.Length)]}"), "");
        File.SetAttributes(folders[5], FileAttributes.Hidden | FileAttributes.Directory);
        foreach (var f in Directory.GetFiles(folders[0]).Take(3)) File.SetAttributes(f, FileAttributes.Hidden);
        return folders[0];
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void It_finds_exactly_what_a_search_on_the_disk_finds(bool hidden)
    {
        using var t = new TempDir(); var root = Tree(t); using var index = Index(t, hidden, root);
        SameEverywhere(index, root, hidden);
        foreach (var below in Directory.GetDirectories(root)) if ((File.GetAttributes(below) & FileAttributes.Hidden) == 0) SameEverywhere(index, below, hidden);
        Assert.Null(index.Find(root, "*a*", false, !hidden)); // the other kind of search goes to the disk
        Assert.Null(index.Find(t.Path, "*a*", false, hidden)); Assert.Null(index.Find(root + "-other", "*a*", false, hidden));
        Assert.Equal(OnDisk(t.Path, "*a*"), WithIndex(index, t.Path, "*a*"));
    }

    [Fact]
    public void It_follows_what_happens_to_files_and_folders()
    {
        using var t = new TempDir(); var root = Tree(t, 200); var outside = t.Dir("outside"); using var index = Index(t, false, root);
        string In(string name) => Path.Combine(root, name);
        void After(string what, Action change)
        {
            change(); Thread.Sleep(120); // Windows reports it
            Wait(() => index.IsCurrent, what); SameEverywhere(index, root);
        }
        After("new file", () => File.WriteAllText(In("new a.txt"), ""));
        After("renamed", () => File.Move(In("new a.txt"), In("newer report.pdf")));
        After("new folder", () => { Directory.CreateDirectory(In("deep/er/a")); File.WriteAllText(In("deep/er/a/report 1.txt"), ""); });
        After("folder renamed", () => Directory.Move(In("deep"), In("deep a")));
        After("folder moved out", () => Directory.Move(In("deep a/er"), Path.Combine(outside, "er")));
        After("folder moved in", () => { File.WriteAllText(Path.Combine(outside, "er", "alpha.txt"), ""); Directory.Move(Path.Combine(outside, "er"), In("er")); });
        After("another folder with the same name", () => { Directory.CreateDirectory(Path.Combine(outside, "er")); File.WriteAllText(Path.Combine(outside, "er", "e1 other.txt"), ""); Directory.Delete(In("er"), true); Directory.Move(Path.Combine(outside, "er"), In("er")); });
        After("hidden", () => File.SetAttributes(In("er"), FileAttributes.Hidden | FileAttributes.Directory));
        After("shown again", () => File.SetAttributes(In("er"), FileAttributes.Directory));
        After("many at once", () => { for (int i = 0; i < 3000; i++) File.WriteAllText(In($"er/a{i}.txt"), ""); });
        After("deleted", () => Directory.Delete(In("er"), true));
        File.WriteAllText(In("a at once.txt"), ""); Thread.Sleep(30); Assert.Equal(OnDisk(root, "*at once*"), WithIndex(index, root, "*at once*")); // before the index has settled
    }

    [Fact]
    public void Nobody_is_kept_from_renaming_folders_above_and_the_answers_stay_right()
    {
        using var t = new TempDir(); var tree = Tree(t, 200); var root = t.Dir("Projects/Mine"); Directory.Delete(root); Directory.Move(tree, root);
        using var index = Index(t, false, root); SameEverywhere(index, root);
        // refused by Windows for as long as the folder itself is watched; a program that is just reading it (a virus scanner) refuses it for a moment only
        Wait(() => { try { Directory.Move(t["Projects"], t["Projects 2"]); return true; } catch (IOException) { return false; } }, "renaming a folder above");
        Wait(() => index.Find(root, "*a*", false, false)?.Complete != true && index.IsCurrent && index.Status().Left.Count == 1, "gone"); Assert.Equal("not available", index.Status().Left.Single().Reason);
        Assert.Equal(OnDisk(t["Projects 2/Mine"], "*a*"), WithIndex(index, t["Projects 2/Mine"], "*a*"));
        t.File("Projects/Mine/another a.txt", ""); Assert.Equal(OnDisk(root, "*a*"), WithIndex(index, root, "*a*")); Wait(() => index.Find(root, "*a*", false, false)?.Complete == true, "a new one with this name"); Assert.Empty(index.Status().Left); SameEverywhere(index, root);
        File.SetAttributes(root, FileAttributes.Hidden | FileAttributes.Directory); Thread.Sleep(120); Wait(() => index.IsCurrent, "hidden itself"); Assert.Equal(OnDisk(root, "*a*"), WithIndex(index, root, "*a*"));
        File.SetAttributes(root, FileAttributes.Directory);

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Assert.Equal(@"Q:\Projects", NameIndex.WatchPoint(@"Q:\Projects\a\b")); Assert.Equal(@"Q:\Projects", NameIndex.WatchPoint(@"Q:\Projects")); Assert.Equal(@"Q:\", NameIndex.WatchPoint(@"Q:\"));
        Assert.Equal(Path.Combine(profile, "Work"), NameIndex.WatchPoint(Path.Combine(profile, "Work", "a"))); Assert.Equal(Path.Combine(profile, "Documents"), NameIndex.WatchPoint(Path.Combine(profile, "Documents")));
        Assert.True(BuiltInDrive.Has(root)); Assert.False(BuiltInDrive.Has(@"\\server\share"));
    }

    [Fact]
    public void After_a_restart_the_first_results_come_from_the_last_time_and_the_rest_from_the_disk()
    {
        using var t = new TempDir(); var root = Tree(t); using (Index(t, false, root)) { }
        Assert.True(File.Exists(t["index/names.bin"]));
        var old = Directory.GetFiles(root, "*a*").First(); File.Delete(old); File.WriteAllText(Path.Combine(root, "added alpha.txt"), ""); Directory.CreateDirectory(Path.Combine(root, "later")); File.WriteAllText(Path.Combine(root, "later", "a.txt"), "");
        using var index = new NameIndex(t["index/names.bin"]); index.Use(new[] { root }, false);
        for (int i = 0; i < 50 && !index.IsCurrent; i++) { Assert.Equal(OnDisk(root, "*a*"), WithIndex(index, root, "*a*")); }
        Wait(() => index.IsCurrent, "read again"); SameEverywhere(index, root);
    }

    [Theory]
    [InlineData("nonsense")] [InlineData("FyltrixNames1")] [InlineData("cut")]
    public void A_damaged_file_is_read_as_none(string content)
    {
        using var t = new TempDir(); var root = Tree(t, 100); using (Index(t, false, root)) { }
        var file = t["index/names.bin"]; if (content == "cut") { var all = File.ReadAllBytes(file); File.WriteAllBytes(file, all[..(all.Length / 2)]); } else File.WriteAllText(file, content);
        using var index = Index(t, false, root); SameEverywhere(index, root);
    }

    [Fact]
    public void Folders_it_cannot_keep_are_named_and_searched_on_the_disk()
    {
        using var t = new TempDir(); var root = Tree(t, 300); var small = t.Dir("small"); t.File("small/a.txt", "");
        using var index = new NameIndex(t["index/names.bin"]) { MaxNames = 100 }; index.Use(new[] { root, small, t["missing"], Path.Combine(small, "."), "relative" }, false);
        Wait(() => index.IsCurrent, "read"); var state = index.Status();
        Assert.Equal(new[] { "not available", "too many files" }, state.Left.Select(l => l.Reason).Order()); Assert.Equal((1, 1, false), (state.Names, state.Folders, state.Reading));
        Assert.Null(index.Find(root, "*a*", false, false)); Assert.Equal(OnDisk(root, "*a*"), WithIndex(index, root, "*a*")); SameEverywhere(index, small);
        index.Use(new[] { small }, true); Wait(() => index.IsCurrent, "read with hidden files"); SameEverywhere(index, small, hidden: true);
        index.Use(Array.Empty<string>(), true); Assert.Null(index.Find(small, "*a*", false, true)); Assert.Equal(0, index.Status().Names);
    }

    [Fact]
    public void The_folders_are_the_users_own_the_favourites_and_added_ones()
    {
        using var t = new TempDir(); var fav = t.Dir("fav"); var added = t.Dir("added");
        var folders = AppSettings.SearchIndexFolders(new[] { fav, @"C:\", t["gone"], "::thispc" }, new[] { added }, Array.Empty<string>());
        Assert.Contains(fav, folders); Assert.Contains(added, folders); Assert.Contains(AppSettings.DownloadsFolder, folders, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\", folders); Assert.DoesNotContain(t["gone"], folders);
        Assert.DoesNotContain(fav, AppSettings.SearchIndexFolders(new[] { fav }, Array.Empty<string>(), new[] { fav.ToUpperInvariant() }));
    }

    [Fact]
    public void The_window_searches_with_it_and_Settings_chooses_the_folders()
    {
        using var t = new TempDir(); var root = Tree(t, 300); var extra = t.Dir("extra"); t.File("extra/x.txt", "");
        var own = MainWindow.SearchIndexFile; MainWindow.SearchIndexFile = t["ui-index/names.bin"];
        Sta.Run(() =>
        {
            // nothing but the test's folders: the user's own are left out
            var w = MainWindowUiTests.OpenWindow(t, root, s => { s.SearchIndexRemoved = AppSettings.SearchIndexFolders([], [], []); s.SearchIndexAdded = [root]; }); w.Settings.ConfirmCloseTabs = false;
            try
            {
                Assert.Null(NameIndex.Current); w.StartSearchIndex(TimeSpan.Zero);
                Sta.WaitUntil(() => NameIndex.Current?.IsCurrent == true, "index"); Assert.Equal(1, NameIndex.Current!.Status().Folders);
                w.View!.StartSearch("report"); Sta.WaitUntil(() => !w.View.IsSearching, "search");
                Assert.Equal(OnDisk(root, "*report*"), w.View.Items.Select(i => i.FullPath).Order(StringComparer.Ordinal)); w.View.EndSearch();

                var page = w.OpenSettings("Search"); Sta.DoEvents(100); Assert.Equal(root, Assert.Single(page.IndexFolders.Items.OfType<System.Windows.Controls.ListBoxItem>()).Tag); Assert.StartsWith("Up to date", page.IndexState.Text);
                page.PickIndexFolderForTest = () => extra; page.AddIndexFolder(); Assert.NotEmpty(page.UnsavedChanges); Assert.Equal(2, page.IndexFolders.Items.Count); Sta.Render(w, "settings-search-index");
                Assert.True(page.TrySave()); Sta.WaitUntil(() => NameIndex.Current!.IsCurrent && NameIndex.Current.Status().Folders == 2, "added"); Assert.Contains(extra, AppSettings.Load().SearchIndexAdded);
                page = w.OpenSettings("Search"); page.IndexFolders.SelectedIndex = 0; page.IndexRemove.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(extra, Assert.Single(page.IndexFolders.Items.OfType<System.Windows.Controls.ListBoxItem>()).Tag);
                Sta.WaitUntil(() => File.Exists(MainWindow.SearchIndexFile), "kept"); page.IndexCheck.IsChecked = false; Assert.True(page.TrySave()); Sta.DoEvents(100);
                Assert.Null(NameIndex.Current); Assert.False(File.Exists(MainWindow.SearchIndexFile)); Assert.False(AppSettings.Load().SearchIndex);
            }
            finally { if (w.SettingsTab is { } p) p.CloseWithoutAsking = true; w.Close(); MainWindow.SearchIndexFile = own; }
        });
        Assert.Null(NameIndex.Current);
    }
}
