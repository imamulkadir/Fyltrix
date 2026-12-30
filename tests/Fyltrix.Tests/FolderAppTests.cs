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
    private const string WinE = @"CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command";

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
            p.Set(WinE, "", "other.exe"); p.Set(WinE, "DelegateExecute", "{1}");
        }
        var before = p.All(); Assert.False(app.OpensFolders); Assert.False(app.OpensWinE);
        app.SetFolders(true); Assert.True(app.OpensFolders); Assert.False(app.OpensWinE); app.SetWinE(true); Assert.True(app.OpensWinE);
        foreach (var kind in new[] { "Directory", "Drive" })
        {
            Assert.Equal("Fyltrix.Open", p.Get($@"{kind}\shell")); Assert.Equal("\"C:\\Program Files\\Fyltrix\\Fyltrix.exe\" --open \"%1\"", p.Get($@"{kind}\shell\Fyltrix.Open\command"));
        }
        Assert.Equal("\"C:\\Program Files\\Fyltrix\\Fyltrix.exe\" --open", p.Get(WinE)); Assert.Equal("", p.Get(WinE, "DelegateExecute"));
        app.SetFolders(true); app.SetWinE(true); // twice must not forget what was there first
        app.SetWinE(false); Assert.True(app.OpensFolders); app.SetFolders(false);
        Assert.Equal(before, p.All());
        app.SetFolders(false); app.SetWinE(false); Assert.Equal(before, p.All());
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
        p.App(there).SetFolders(true); p.App(there).SetWinE(true); var app = p.App(here);
        Assert.Equal(there, app.OtherCopy); Assert.False(app.Repair()); Assert.True(p.App(there).OpensFolders);
        File.Delete(there); Assert.True(app.Repair()); Assert.True(app.OpensFolders); Assert.True(app.OpensWinE); Assert.Null(app.OtherCopy);
        app.SetFolders(false); app.SetWinE(false); Assert.Empty(p.All()); Assert.False(app.Repair()); Assert.Empty(p.All());
    }

    [Theory]
    [InlineData(new[] { "--open" }, true, null)] [InlineData(new[] { "--open", "" }, true, null)] [InlineData(new[] { "--open", "C:\"" }, true, @"C:\")]
    [InlineData(new[] { "--open", @"D:\a b" }, true, @"D:\a b")] [InlineData(new[] { "--open", @"\\srv\share" }, true, @"\\srv\share")] [InlineData(new[] { @"D:\a" }, false, null)] [InlineData(new string[0], false, null)]
    public void What_Windows_passes_is_understood(string[] args, bool request, string? folder)
    {
        Assert.Equal(request, FolderApp.IsRequest(args, out var got)); if (request) Assert.Equal(folder, got);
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
            bool Give(string? folder) { var give = Task.Run(() => MainWindow.GiveToOpenWindow(folder)); Sta.WaitUntil(() => give.IsCompleted, "given"); Sta.DoEvents(100); return give.Result; }
            try
            {
                w.AnswerOtherCopies(number); int tabs = w.TabCountForTest;
                Assert.True(Give(t["wanted"])); Sta.WaitUntil(() => w.View!.CurrentPath == t["wanted"], "opened"); Assert.Equal(tabs + 1, w.TabCountForTest); Assert.Equal(new[] { "open?" }, asked);
                w.OpenNewTab(); Assert.True(Give(t["wanted"])); Assert.Equal(t["wanted"], w.View!.CurrentPath); Assert.Equal(tabs + 2, w.TabCountForTest); // shown again, not a second time
                Assert.True(Give(null)); Sta.WaitUntil(() => w.View!.CurrentPath == t["start"], "Win+E"); Assert.Equal(tabs + 3, w.TabCountForTest);
                w.IsEnabled = false; asked.Clear(); Assert.True(Give(t["wanted"])); Assert.Equal(2, asked.Count); Assert.Equal(tabs + 3, w.TabCountForTest); w.IsEnabled = true; // a question is open there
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
                page.FolderAppCheck.IsChecked = true; page.WinECheck.IsChecked = true; Sta.DoEvents(150); Assert.Equal(2, page.UnsavedChanges.Count); Assert.Empty(p.All()); // only shown so far
                page.FolderAppCheck.BringIntoView(); Sta.DoEvents(50); Sta.Render(w, "settings-default-file-manager");
                page.StartupFolderBox.Text = t["missing"]; Assert.False(page.TrySave()); Assert.Empty(p.All()); // not while something else is wrong
                page.StartupFolderBox.Text = "Desktop"; Assert.True(page.TrySave()); Assert.True(app.OpensFolders); Assert.True(app.OpensWinE);
                page.Close(); page = w.OpenSettings("Navigation"); Assert.True(page.FolderAppCheck.IsChecked); Assert.True(page.WinECheck.IsChecked); Assert.Empty(page.UnsavedChanges);
                page.WinECheck.IsChecked = false; Assert.True(page.TrySave()); Assert.True(app.OpensFolders); Assert.False(app.OpensWinE);
                page.Close(); page = w.OpenSettings("Navigation"); page.ResetPage("Navigation"); Assert.False(page.FolderAppCheck.IsChecked); Assert.True(page.TrySave()); Assert.Empty(p.All());
            }
            finally { if (w.SettingsTab is { } s) s.CloseWithoutAsking = true; w.Close(); }
        });
    }

    [Fact]
    public void The_uninstaller_knows_the_same_names()
    {
        var repo = AppContext.BaseDirectory; while (repo != null && !File.Exists(Path.Combine(repo, "packaging", "installer", "Fyltrix.iss"))) repo = Path.GetDirectoryName(repo.TrimEnd('\\'));
        var script = File.ReadAllText(Path.Combine(repo!, "packaging", "installer", "Fyltrix.iss"));
        foreach (var name in new[] { FolderApp.Verb, "'Fyltrix.Before'", "'Fyltrix.BeforeDelegate'", "'DelegateExecute'", @"CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}", @"\shell\opennewwindow\command", "GiveFoldersBack('Directory')", "GiveFoldersBack('Drive')" }) Assert.Contains(name, script);
    }
}
