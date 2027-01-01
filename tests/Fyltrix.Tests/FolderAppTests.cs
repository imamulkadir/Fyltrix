using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;
using Microsoft.Win32;

namespace Fyltrix.Tests;

/// <summary>Fyltrix as the default file manager: what it writes, that everything is put back as it was, and that folders go to an open
/// window. The registry is only touched in a place of the test's own, never where Windows looks.</summary>
[Collection("UI")]
public sealed class FolderAppTests
{
    private sealed class Place : IDisposable
    {
        private readonly string _root = @"Software\Fyltrix.Tests\" + Guid.NewGuid().ToString("N");
        internal string Classes => _root + @"\Classes";
        internal Place() { using var _ = Registry.CurrentUser.CreateSubKey(Classes); }
        internal FolderApp App(string program) => new(program, Classes, tellWindows: false);
        internal void Set(string key, string name, string value) { using var k = Registry.CurrentUser.CreateSubKey($@"{Classes}\{key}"); k.SetValue(name, value); }
        internal string? Get(string key, string name = "") { using var k = Registry.CurrentUser.OpenSubKey($@"{Classes}\{key}"); return k?.GetValue(name) as string; }
        internal List<string> All()
        {
            var all = new List<string>();
            void Add(RegistryKey k, string at) { foreach (var v in k.GetValueNames()) all.Add($"{at}[{v}]={k.GetValue(v)}"); foreach (var s in k.GetSubKeyNames()) { all.Add(at + s); using var sub = k.OpenSubKey(s)!; Add(sub, at + s + "\\"); } }
            using var root = Registry.CurrentUser.OpenSubKey(Classes)!; Add(root, ""); all.Sort(StringComparer.Ordinal); return all;
        }
        public void Dispose() { Registry.CurrentUser.DeleteSubKeyTree(_root, false); using (var t = Registry.CurrentUser.OpenSubKey(@"Software\Fyltrix.Tests")) if (t is not { SubKeyCount: 0 }) return; Registry.CurrentUser.DeleteSubKey(@"Software\Fyltrix.Tests", false); }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Switching_it_off_puts_back_exactly_what_was_there(bool another)
    {
        using var p = new Place(); var app = p.App(@"C:\Program Files\Fyltrix\Fyltrix.exe");
        if (another)
        {
            p.Set(@"Directory\shell", "", "openinother"); p.Set(@"Directory\shell\openinother\command", "", "other.exe"); p.Set(@"Drive\shell", "", "none"); p.Set(@"Directory\Background\shell\x", "", "y");
        }
        var before = p.All(); Assert.False(app.OpensFolders);
        app.SetFolders(true); Assert.True(app.OpensFolders);
        foreach (var kind in new[] { "Directory", "Drive" })
        {
            Assert.Equal("Fyltrix.Open", p.Get($@"{kind}\shell")); Assert.Equal("\"C:\\Program Files\\Fyltrix\\Fyltrix.exe\" --open \"%1\"", p.Get($@"{kind}\shell\Fyltrix.Open\command"));
            Assert.Equal("Open in Fyltrix", p.Get($@"{kind}\shell\Fyltrix.Here")); Assert.Equal("\"C:\\Program Files\\Fyltrix\\Fyltrix.exe\" \"%1\" --in-fyltrix", p.Get($@"{kind}\shell\Fyltrix.Here\command"));
        }
        app.SetFolders(true); // twice must not forget what was there first
        app.SetFolders(false);
        Assert.Equal(before, p.All());
        app.SetFolders(false); Assert.Equal(before, p.All());
    }

    [Fact]
    public void Someone_elses_later_choice_stays()
    {
        using var p = new Place(); var app = p.App(@"C:\f\Fyltrix.exe"); app.SetFolders(true);
        p.Set(@"Directory\shell", "", "openinother"); Assert.False(app.OpensFolders); app.SetFolders(false);
        Assert.Equal("openinother", p.Get(@"Directory\shell")); Assert.Null(p.Get(@"Directory\shell\Fyltrix.Open\command")); Assert.Null(p.Get(@"Drive\shell"));
    }

    [Fact]
    public void A_moved_copy_takes_its_entries_along_and_another_copy_keeps_them()
    {
        using var t = new TempDir(); using var p = new Place(); var there = t.File("one/Fyltrix.exe", ""); var here = t.File("two/Fyltrix.exe", "");
        p.App(there).SetFolders(true); var app = p.App(here);
        Assert.Equal(there, app.OtherCopy); Assert.False(app.Repair()); Assert.True(p.App(there).OpensFolders);
        File.Delete(there); Assert.True(app.Repair()); Assert.True(app.OpensFolders); Assert.Null(app.OtherCopy);
        app.SetFolders(false); Assert.Empty(p.All()); Assert.False(app.Repair()); Assert.Empty(p.All());
    }

    /// <summary>Somebody who chose it in 0.1.21 or before gets the separate menu entry at the next start, and off still puts everything back.</summary>
    [Fact]
    public void Entries_of_an_older_version_are_brought_up_to_date()
    {
        using var p = new Place(); var app = p.App(@"C:\f\Fyltrix.exe"); p.Set(@"Directory\shell", "", "openinother"); var before = p.All();
        app.SetFolders(true); var now = p.All();
        foreach (var kind in new[] { "Directory", "Drive" })
        {
            using (var k = Registry.CurrentUser.OpenSubKey($@"{p.Classes}\{kind}\shell", true)!) k.DeleteSubKeyTree("Fyltrix.Here");
            p.Set($@"{kind}\shell\Fyltrix.Open", "", "Open in Fyltrix"); p.Set($@"{kind}\shell\Fyltrix.Open", "Icon", "x");
        }
        Assert.True(app.OpensFolders); Assert.True(app.Repair()); Assert.Equal(now, p.All()); Assert.False(app.Repair());
        app.SetFolders(false); Assert.Equal(before, p.All());
    }

    /// <summary>Only the folder that is selected in the File Explorer window in front stays there.</summary>
    [Fact]
    public void A_double_click_inside_File_Explorer_stays_there()
    {
        var went = new List<string>(); var another = new List<string>();
        ExplorerWindow.Tab Tab(nint window, bool shown, string name, params string[] selected) => new(window, shown, selected, f => went.Add(name + ">" + f));
        bool Keeps(string folder, params ExplorerWindow.Tab[] tabs) { went.Clear(); another.Clear(); return ExplorerWindow.Keeps(folder, 7, tabs, another.Add); }
        Assert.True(Keeps(@"D:\a\b", Tab(7, true, "x", @"D:\a\b"))); Assert.Equal(new[] { @"x>D:\a\b" }, went); Assert.Empty(another);
        Assert.True(Keeps(@"C:\", Tab(7, true, "x", @"c:"))); Assert.True(Keeps(@"D:\A\B\", Tab(7, true, "x", @"D:\a\b")));
        Assert.False(Keeps(@"D:\a\b")); Assert.False(Keeps(@"D:\a\b", Tab(7, true, "x"))); Assert.False(Keeps(@"D:\a\b", Tab(7, true, "x", @"D:\a"))); // another program asked
        Assert.False(Keeps(@"D:\a\b", Tab(8, true, "x", @"D:\a\b"))); Assert.False(Keeps(@"D:\a\b", Tab(7, false, "x", @"D:\a\b"))); Assert.Empty(went); // another window, a tab behind
        Assert.True(Keeps(@"D:\a\b", Tab(7, false, "behind", @"D:\a\b"), Tab(7, true, "shown", @"D:\a\b"))); Assert.Equal(new[] { @"shown>D:\a\b" }, went);
        var both = Tab(7, true, "x", @"D:\a\b", @"D:\a\c"); // opened together: a window each
        Assert.True(Keeps(@"D:\a\b", both)); Assert.Equal(new[] { @"D:\a\b" }, another); Assert.Empty(went);
        var late = new CancellationToken(true); Assert.False(ExplorerWindow.Keeps(@"D:\a\b", 7, [Tab(7, true, "x", @"D:\a\b")], another.Add, late)); Assert.Empty(went);
    }

    [Theory]
    [InlineData(new[] { @"D:\a b", "--in-fyltrix" }, true, @"D:\a b")] [InlineData(new[] { "C:\" --in-fyltrix" }, true, @"C:\")] [InlineData(new[] { "--in-fyltrix" }, false, null)]
    [InlineData(new[] { "--open" }, false, null)] [InlineData(new[] { "--open", "" }, false, null)] [InlineData(new[] { "--open", "C:\"" }, true, @"C:\")]
    [InlineData(new[] { "--open", @"D:\a b" }, true, @"D:\a b")] [InlineData(new[] { "--open", @"\\srv\share" }, true, @"\\srv\share")] [InlineData(new[] { @"D:\a" }, false, null)] [InlineData(new string[0], false, null)]
    public void What_Windows_passes_is_understood(string[] args, bool request, string? folder)
    {
        Assert.Equal(request, FolderApp.IsRequest(args, out var got, out bool chosen)); if (request) { Assert.Equal(folder, got); Assert.Equal(args[^1].EndsWith("--in-fyltrix"), chosen); }
    }

    [Fact]
    public void Folders_go_to_the_window_used_last_and_a_busy_one_is_left_alone()
    {
        using var t = new TempDir(); t.File("start/a.txt"); t.File("wanted/b.txt"); const int number = int.MaxValue - 21, other = int.MaxValue - 22;
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["start"], s => s.StartupFolder = t["start"]); w.Settings.ConfirmCloseTabs = false;
            var asked = new List<string>(); long used = 1;
            using var second = CopyLink.Listen(other, q => { asked.Add(q); return Task.FromResult((JsonSerializer.Serialize(new MainWindow.OpenAnswer(true, used)), (Action?)null)); });
            CopyLink.OthersForTest = () => [other, number, int.MaxValue - 23]; // the last one doesn't answer, like an older version
            bool Give(string folder) { var give = Task.Run(() => MainWindow.GiveToOpenWindow(folder)); Sta.WaitUntil(() => give.IsCompleted, "given"); Sta.DoEvents(100); return give.Result; }
            try
            {
                w.AnswerOtherCopies(number); int tabs = w.TabCountForTest;
                Assert.True(Give(t["wanted"])); Sta.WaitUntil(() => w.View!.CurrentPath == t["wanted"], "opened"); Assert.Equal(tabs + 1, w.TabCountForTest); Assert.Equal(new[] { "open?" }, asked);
                w.OpenNewTab(); Assert.True(Give(t["wanted"])); Assert.Equal(t["wanted"], w.View!.CurrentPath); Assert.Equal(tabs + 2, w.TabCountForTest); // shown again, not a second time
                w.IsEnabled = false; asked.Clear(); Assert.True(Give(t["wanted"])); Assert.Equal(2, asked.Count); Assert.Equal(tabs + 2, w.TabCountForTest); w.IsEnabled = true; // a question is open there
                used = long.MaxValue; asked.Clear(); Assert.True(Give(t["wanted"])); Assert.Equal(2, asked.Count);
                CopyLink.OthersForTest = () => [number]; Assert.False(Give(t["gone"])); CopyLink.OthersForTest = () => []; Assert.False(Give(t["wanted"]));
            }
            finally { CopyLink.OthersForTest = null; w.IsEnabled = true; w.Close(); }
        });
    }

    [Fact]
    public void A_start_with_a_folder_that_comes_back_as_a_tab_shows_that_tab()
    {
        using var t = new TempDir(); t.File("a/1.txt"); t.File("b/2.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["a"], s => s.OpenTabs = [t["a"], t["b"]]); w.Settings.ConfirmCloseTabs = false;
            try { Assert.Equal(2, w.TabCountForTest); Assert.Equal(t["a"], w.View!.CurrentPath); } finally { w.Close(); }
        });
    }

    [Fact]
    public void Settings_changes_it_only_when_kept_and_resets_to_off()
    {
        using var t = new TempDir(); t.File("a.txt"); using var p = new Place(); var app = p.App(@"C:\f\Fyltrix.exe");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path); w.Settings.ConfirmCloseTabs = false;
            try
            {
                var page = w.OpenSettings("Navigation"); Assert.False(page.FolderAppCheck.IsEnabled); page.Close(); // nothing to change in a test or trial
                w.FolderApp = app; page = w.OpenSettings("Navigation"); Sta.DoEvents(100); Assert.True(page.FolderAppCheck.IsEnabled); Assert.False(page.FolderAppCheck.IsChecked);
                page.FolderAppCheck.IsChecked = true; Sta.DoEvents(150); Assert.Single(page.UnsavedChanges); Assert.Empty(p.All()); // only shown so far
                page.FolderAppCheck.BringIntoView(); Sta.DoEvents(50); Sta.Render(w, "settings-default-file-manager");
                page.StartupFolderBox.Text = t["missing"]; Assert.False(page.TrySave()); Assert.Empty(p.All()); // not while something else is wrong
                page.StartupFolderBox.Text = "Desktop"; Assert.True(page.TrySave()); Assert.True(app.OpensFolders);
                page.Close(); page = w.OpenSettings("Navigation"); Assert.True(page.FolderAppCheck.IsChecked); Assert.Empty(page.UnsavedChanges);
                page.ResetPage("Navigation"); Assert.False(page.FolderAppCheck.IsChecked); Assert.True(page.TrySave()); Assert.Empty(p.All());
            }
            finally { if (w.SettingsTab is { } s) s.CloseWithoutAsking = true; w.Close(); }
        });
    }

    [Fact]
    public void The_uninstaller_knows_the_same_names()
    {
        var repo = AppContext.BaseDirectory; while (repo != null && !File.Exists(Path.Combine(repo, "packaging", "installer", "Fyltrix.iss"))) repo = Path.GetDirectoryName(repo.TrimEnd('\\'));
        var script = File.ReadAllText(Path.Combine(repo!, "packaging", "installer", "Fyltrix.iss"));
        foreach (var name in new[] { FolderApp.Verb, FolderApp.MenuVerb, "'Fyltrix.Before'", "GiveFoldersBack('Directory')", "GiveFoldersBack('Drive')" }) Assert.Contains(name, script);
    }
}
