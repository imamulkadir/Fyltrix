using System.IO.Compression;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Send to → Desktop (create shortcut). Every test writes to a temporary "Desktop" (never the real one) and checks
/// real .lnk files through the Shell's own IShellLink.</summary>
[Collection("UI")]
public sealed class SendToDesktopTests
{
    private static List<ShortcutResult> Create(string desktop, params string[] sources)
    {
        List<ShortcutResult>? results = null;
        Sta.Run(() => results = DesktopShortcuts.Create(sources, desktop));
        return results!;
    }
    private static (string? Target, string? Dir) Read(string link)
    {
        (string?, string?) r = default;
        Sta.Run(() => r = DesktopShortcuts.Read(link));
        return r;
    }
    private static (byte[] Bytes, DateTime Written) Snapshot(string file) => (File.ReadAllBytes(file), File.GetLastWriteTimeUtc(file));

    [Fact]
    public void A_file_gets_a_real_shortcut_with_its_folder_and_the_original_is_untouched()
    {
        using var t = new TempDir();
        var file = t.File("docs/Report.pdf", "%PDF-1.4"); var desktop = t.Dir("Desktop"); var before = Snapshot(file);
        var r = Assert.Single(Create(desktop, file));
        Assert.Null(r.Error);
        Assert.Equal(Path.Combine(desktop, "Report - Shortcut.lnk"), r.Created);
        Assert.Equal((file, t["docs"]), Read(r.Created!));
        Assert.Equal("L", ((char)File.ReadAllBytes(r.Created!)[0]).ToString()); // a Shell Link (.lnk) file, not a copy
        Assert.Equal(before.Bytes, File.ReadAllBytes(file)); Assert.Equal(before.Written, File.GetLastWriteTimeUtc(file));
        Assert.Single(Directory.GetFiles(t["docs"])); // nothing added next to the original
    }

    [Fact]
    public void Folders_executables_and_existing_shortcuts()
    {
        using var t = new TempDir();
        var folder = t.Dir("work/Projects"); var exe = t.File("work/tool.exe", "MZ test-only"); var desktop = t.Dir("Desktop");
        var target = t.File("work/App data.txt", "x");
        // an existing shortcut, made the same way, then sent to the Desktop: it goes as itself (no second " - Shortcut")
        var made = Assert.Single(Create(t["work"], target)).Created!;
        var appLink = Path.Combine(t["work"], "App.lnk"); File.Move(made, appLink); var linkBefore = File.ReadAllBytes(appLink);

        var results = Create(desktop, folder, exe, appLink);
        Assert.All(results, r => Assert.Null(r.Error));
        Assert.Equal(new[] { "Projects - Shortcut.lnk", "tool - Shortcut.lnk", "App.lnk" }, results.Select(r => Path.GetFileName(r.Created)));
        Assert.Equal(folder, Read(results[0].Created!).Target); Assert.Null(Read(results[0].Created!).Dir);
        Assert.Equal((exe, t["work"]), Read(results[1].Created!));
        Assert.Equal((target, t["work"]), Read(results[2].Created!));
        Assert.Equal(linkBefore, File.ReadAllBytes(appLink));

        // a broken shortcut is sent as it is (not "repaired" to another file)
        File.Delete(target);
        var broken = Assert.Single(Create(desktop, appLink));
        Assert.Null(broken.Error); Assert.Equal("App (2).lnk", Path.GetFileName(broken.Created)); Assert.Equal(target, Read(broken.Created!).Target);
    }

    [Fact]
    public void Existing_desktop_items_are_never_replaced_and_names_count_up()
    {
        using var t = new TempDir();
        var file = t.File("a/Report.pdf", "1"); var desktop = t.Dir("Desktop");
        var existing = t.File("Desktop/Report - Shortcut.lnk", "the owner's own file"); t.Dir("Desktop/Report - Shortcut (2).lnk");
        var first = Assert.Single(Create(desktop, file)); var second = Assert.Single(Create(desktop, file));
        Assert.Equal("Report - Shortcut (3).lnk", Path.GetFileName(first.Created));
        Assert.Equal("Report - Shortcut (4).lnk", Path.GetFileName(second.Created));
        Assert.Equal("the owner's own file", File.ReadAllText(existing));
        // two files with the same name in different folders, in one go, in selection order
        var other = t.File("b/Report.pdf", "2");
        var both = Create(desktop, other, file);
        Assert.Equal(new[] { "Report - Shortcut (5).lnk", "Report - Shortcut (6).lnk" }, both.Select(r => Path.GetFileName(r.Created)));
        Assert.Equal(other, Read(both[0].Created!).Target); Assert.Equal(file, Read(both[1].Created!).Target);
    }

    [Fact]
    public void Unicode_names_spaces_and_partial_failures()
    {
        using var t = new TempDir();
        var unicode = t.File("folder with spaces/Résumé 報告 ✓.pdf", "x"); var desktop = t.Dir("Desktop");
        var missing = Path.Combine(t.Path, "gone.txt"); var fine = t.File("ok.txt", "x");
        var results = Create(desktop, unicode, missing, fine);
        Assert.Equal("Résumé 報告 ✓ - Shortcut.lnk", Path.GetFileName(results[0].Created));
        Assert.Equal(unicode, Read(results[0].Created!).Target);
        Assert.Null(results[1].Created); Assert.Equal("it no longer exists", results[1].Error);
        Assert.Equal(fine, Read(results[2].Created!).Target); // later items still created
        Assert.Equal(2, Directory.GetFiles(desktop).Length);
    }

    [Fact]
    public void A_very_long_path_is_either_exact_or_reported_never_a_wrong_target()
    {
        using var t = new TempDir();
        var deep = t.Path; for (int i = 0; i < 6; i++) deep = Path.Combine(deep, new string((char)('a' + i), 50));
        Directory.CreateDirectory(deep); var file = Path.Combine(deep, "long.txt"); File.WriteAllText(file, "x");
        Assert.True(file.Length > 300);
        var desktop = t.Dir("Desktop");
        var r = Assert.Single(Create(desktop, file));
        if (r.Created != null) Assert.Equal(file, Read(r.Created).Target);
        else { Assert.Contains("too long", r.Error); Assert.Empty(Directory.GetFileSystemEntries(desktop)); } // no half-made link left
    }

    [Fact]
    public void A_desktop_that_cannot_be_written_is_reported_and_leaves_nothing()
    {
        using var t = new TempDir();
        var file = t.File("a.txt", "x"); var desktop = t.Dir("Locked desktop");
        var info = new DirectoryInfo(desktop); var acl = info.GetAccessControl();
        var me = WindowsIdentity.GetCurrent().User!;
        var deny = new FileSystemAccessRule(me, FileSystemRights.CreateFiles | FileSystemRights.WriteData, AccessControlType.Deny);
        acl.AddAccessRule(deny); info.SetAccessControl(acl);
        try
        {
            var r = Assert.Single(Create(desktop, file));
            Assert.Null(r.Created); Assert.Contains("isn't allowed", r.Error);
            Assert.True(File.Exists(file));
        }
        finally { acl.RemoveAccessRule(deny); info.SetAccessControl(acl); }
        Assert.Empty(Directory.GetFileSystemEntries(desktop));
    }

    [Fact]
    public void The_real_desktop_is_resolved_through_the_known_folder_api_without_writing()
    {
        var saved = DesktopShortcuts.DesktopForTest; DesktopShortcuts.DesktopForTest = null;
        try
        {
            var desktop = DesktopShortcuts.DesktopFolder();
            Assert.NotNull(desktop); Assert.True(Directory.Exists(desktop)); // may be redirected (OneDrive, policy): never assumed
        }
        finally { DesktopShortcuts.DesktopForTest = saved; }
    }

    [Fact]
    public void The_context_menu_sends_the_selection_to_a_redirected_desktop()
    {
        using var t = new TempDir();
        t.File("shown/one.txt", "1"); t.File("shown/two.txt", "2"); t.Dir("shown/Sub");
        var redirected = t.Dir("OneDrive/Desktop"); // e.g. OneDrive folder backup
        Sta.Run(() =>
        {
            DesktopShortcuts.DesktopForTest = () => redirected;
            var w = MainWindowUiTests.OpenWindow(t, t["shown"]);
            try
            {
                var view = w.View!;
                view.SelectPaths(new[] { t["shown/two.txt"], t["shown/Sub"], t["shown/one.txt"] });
                var menu = w.BuildContextMenu(view, view.SelectedItems);
                var sendTo = MainWindowUiTests.Item(menu, "Send to");
                Assert.Contains(sendTo, menu.Items.OfType<MenuItem>()); // a submenu of the menu itself
                // not in the icon row, which keeps exactly its own actions
                Assert.DoesNotContain(ContextActionBar.Buttons(menu), b => System.Windows.Automation.AutomationProperties.GetName(b).Contains("Send"));
                var order = view.SelectedItems.Select(i => i.FullPath).ToList();
                MainWindowUiTests.Click(MainWindowUiTests.Item(menu, "Desktop (create shortcut)"));
                Sta.WaitUntil(() => w.SendToTask.IsCompleted && Directory.GetFiles(redirected).Length == 3, "three shortcuts");
                w.SendToTask.GetAwaiter().GetResult();
                Assert.Equal("Created 3 shortcuts on the Desktop.  Ctrl+Z to undo.", w.OperationStatusForTest);
                var targets = Directory.GetFiles(redirected).Select(f => Read(f).Target).OrderBy(x => x).ToList();
                Assert.Equal(order.OrderBy(x => x), targets);
                Assert.True(File.Exists(t["shown/one.txt"]) && File.Exists(t["shown/two.txt"]) && Directory.Exists(t["shown/Sub"]));
                // the shortcuts can be undone (shown in the background menu; not run here: Undo uses the Recycle Bin)
                var background = w.BuildContextMenu(view, new List<FileItem>());
                Assert.Contains(MainWindowUiTests.AllItems(background), mi => mi.Header as string == "Undo: Create 3 shortcuts on the Desktop");

                // one file: its own status line
                view.SelectPaths(new[] { t["shown/one.txt"] });
                MainWindowUiTests.Click(MainWindowUiTests.Item(w.BuildContextMenu(view, view.SelectedItems), "Desktop (create shortcut)"));
                Sta.WaitUntil(() => w.SendToTask.IsCompleted && Directory.GetFiles(redirected).Length == 4, "fourth shortcut");
                Assert.Equal("Created 'one - Shortcut (2).lnk' on the Desktop.  Ctrl+Z to undo.", w.OperationStatusForTest);

                // hidden in Settings like other context-menu actions
                w.Settings.HiddenMenuActions.Add("sendto");
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(view, view.SelectedItems)), mi => CommandId.Of(mi) == "send-to-desktop");
                w.Settings.HiddenMenuActions.Remove("sendto");

                // no Desktop available: said, nothing created
                DesktopShortcuts.DesktopForTest = () => null;
                MainWindowUiTests.Click(MainWindowUiTests.Item(w.BuildContextMenu(view, view.SelectedItems), "Desktop (create shortcut)"));
                Sta.WaitUntil(() => w.SendToTask.IsCompleted, "no desktop");
                Assert.Contains("Desktop folder couldn't be found", w.OperationStatusForTest);
            }
            finally { DesktopShortcuts.DesktopForTest = null; w.Close(); }
        });
    }

    [Fact]
    public void Archive_entries_and_drives_do_not_offer_it()
    {
        using var t = new TempDir();
        t.File("src/Project/README.md", "# P");
        ZipFile.CreateFromDirectory(t["src/Project"], t["sample.zip"], CompressionLevel.Optimal, includeBaseDirectory: true);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var view = w.View!;
                view.Navigate(t["sample.zip/Project"]);
                Sta.WaitUntil(() => view.Items.Any(i => i.Name == "README.md"), "archive listing");
                var entry = view.Items.Where(i => i.Name == "README.md").ToList();
                Assert.False(MainWindow.CanSendToDesktop(entry));
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(view, entry)), mi => CommandId.Of(mi) == "send-to-desktop");

                view.Navigate(FolderView.ThisPC);
                Sta.WaitUntil(() => view.Items.Count > 0 && view.Items.All(i => i.IsDrive), "drives");
                var drive = view.Items.Take(1).ToList();
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(view, drive)), mi => CommandId.Of(mi) == "send-to-desktop");
            }
            finally { w.Close(); }
        });
    }
}
