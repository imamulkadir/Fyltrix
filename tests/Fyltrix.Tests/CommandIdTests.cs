using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Commands are known by permanent IDs, not by their captions (audit R8, decision D2).</summary>
[Collection("UI")]
public class CommandIdTests
{
    // How 0.1.14 decided by caption which hidden action a menu item belongs to. The IDs must agree, or a hidden item comes back.
    private static string? ByCaption(string h)
    {
        bool Is(params string[] all) => all.Contains(h, StringComparer.OrdinalIgnoreCase);
        bool Starts(string p) => h.StartsWith(p, StringComparison.OrdinalIgnoreCase);
        return Is("Open in new tab") ? "newtab" : Is("Open with…", "Open with default app") ? "openwith" : Is("Run as administrator") ? "runas"
            : Is("Show in File Explorer", "Open in File Explorer", "File Explorer") ? "explorer" : Starts("Open in ") ? "ide" : Is("Open Command Prompt here", "Command Prompt", "Open PowerShell here", "PowerShell") ? "terminal"
            : Is("Open Git Bash here", "Git Bash") ? "gitbash" : Is("Open file location") ? "location" : Is("Quick view") ? "quickview" : Starts("Compare ") ? "compare"
            : Is("Copy") ? "copy" : Is("Desktop (create shortcut)", "Send to Desktop (create shortcut)") ? "sendto" : Is("Copy path", "Copy folder path", "Copy archive path") ? "copypath"
            : Is("Delete permanently") ? "deletepermanently" : Starts("Unblock") ? "unblock"
            : Is("Add to Favourites", "Add all to Favourites", "Add folder to Favourites", "Remove from Favourites") ? "favourite"
            : Is("Compress", "Archive") ? "compress" : Starts("Extract ") ? "extract" : Is("Tags…", "Label") || Enum.TryParse<Core.Tools.ColorLabel>(h, out _) || Is("No label") ? "tags" : Is("Batch rename…") ? "batchrename"
            : Starts("Find duplicates") ? "duplicates" : Is("Folder sizes…") ? "foldersizes" : Is("Checksums…") ? "checksums" : Is("Convert…") ? "convert"
            : Is("PDF tools…") || Starts("Merge ") && h.Contains("PDF") ? "pdf" : Is("Share on this network…") ? "share" : Is("Actions") ? "actions"
            : Is("Advanced search here…") ? "advancedsearch" : Is("Properties") ? "properties" : null;
    }

    [Fact]
    public void Every_context_menu_item_has_an_id_that_hides_with_the_same_action_as_before()
    {
        using var t = new TempDir();
        foreach (var f in new[] { "a.txt", "b.txt", "x.pdf", "y.pdf", "p.bmp", "run.bat" }) t.File(f);
        MediaFixtures.Png(t["i.png"], MediaFixtures.Marker(8, 8)); MediaFixtures.Png(t["j.png"], MediaFixtures.Marker(8, 8));
        t.Dir("one"); t.Dir("two");
        using (var zip = System.IO.Compression.ZipFile.Open(t["z.zip"], System.IO.Compression.ZipArchiveMode.Create)) zip.CreateEntry("inner.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.CustomActions.Add(new CustomAction { Name = "Mine", Program = "notepad.exe" }));
            try
            {
                var view = w.View!;
                var seen = new HashSet<string>();
                void Check(ContextMenu menu)
                {
                    // an entry of a group can be hidden as if it stood in the menu itself; the group is not a command
                    static IEnumerable<MenuItem> Entries(ItemsControl c) => c.Items.OfType<MenuItem>().SelectMany(i => MenuGroup.IsGroup(i) ? Entries(i) : new[] { i });
                    foreach (var item in Entries(menu).Where(i => i.Header is string))
                    {
                        var caption = (string)item.Header;
                        if (CommandId.Of(item) == "open-in-ide") { Assert.Equal("ide", ContextMenuActions.IdFor(item)); continue; } // named after the program
                        if (CommandId.Of(item) == "folder-icon") { Assert.Equal("foldericon", ContextMenuActions.IdFor(item)); seen.Add("foldericon"); continue; } // newer than this list
                        Assert.True(CommandId.Of(item) != null, $"'{caption}' has no ID");
                        Assert.True(ByCaption(caption) == ContextMenuActions.IdFor(item), $"'{caption}': {ContextMenuActions.IdFor(item)}, was {ByCaption(caption)}");
                        if (ContextMenuActions.IdFor(item) is { } id) seen.Add(id);
                    }
                }
                Check(w.BuildContextMenu(view, new List<FileItem>()));
                foreach (var names in new[] { "a.txt", "a.txt|b.txt", "x.pdf", "x.pdf|y.pdf", "i.png", "i.png|j.png", "z.zip", "run.bat", "one", "one|two", "one|a.txt" })
                    Check(w.BuildContextMenu(view, names.Split('|').Select(n => view.Items.Single(i => i.Name == n)).ToList()));
                view.Navigate(t["z.zip"]);
                Sta.WaitUntil(() => view.IsArchive && view.Items.Count == 1, "archive");
                Check(w.BuildContextMenu(view, new List<FileItem>()));
                Check(w.BuildContextMenu(view, view.Items.ToList()));
                foreach (var id in new[] { "newtab", "openwith", "runas", "explorer", "quickview", "compare", "copy", "copypath", "sendto", "deletepermanently", "favourite",
                             "compress", "extract", "tags", "batchrename", "duplicates", "foldersizes", "checksums", "convert", "pdf", "share", "actions", "advancedsearch", "properties", "terminal" })
                    Assert.Contains(id, seen); // the menus above really covered them
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Hiding_does_not_depend_on_the_caption()
    {
        using var t = new TempDir(); t.File("a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.HiddenMenuActions = new() { "copypath" });
            try
            {
                var menu = new ContextMenu();
                menu.Items.Add(Theme.MenuItem("Reworded", null, () => { }).Id("copy-path"));
                menu.Items.Add(Theme.MenuItem("Copy path", null, () => { })); // the old caption on something else
                Assert.Equal("Copy path", ((MenuItem)Assert.Single(w.FilterMenu(menu).Items.Cast<object>())).Header);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Saved_toolbar_buttons_keep_working_when_a_caption_changes_with_the_state()
    {
        using var t = new TempDir(); t.File("a.txt");
        Sta.Run(() =>
        {
            // as saved by 0.1.14 at a moment when hidden files were shown and something could be undone
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.ToolbarExtras = new() { "Hide hidden files", "Undo: Rename 'x' back to 'y'", "New tab" });
            try
            {
                var buttons = w.ToolbarExtrasForTest.Children.OfType<Button>().ToList();
                Assert.Equal(new[] { true, false, true }, buttons.Select(b => b.IsEnabled)); // nothing to undo yet
                w.RunCommand("Hide hidden files");
                Assert.True(w.Settings.ShowHidden);
                w.RunCommand("Hide hidden files");
                Assert.False(w.Settings.ShowHidden);
                w.UndoStack.Push(new RenameUndo(t["y"], t["x"]));
                Assert.True(buttons[1].IsEnabled);
                var choices = w.ToolbarCommandChoices();
                Assert.Contains("Undo", choices); Assert.Contains("Show hidden files", choices);
                Assert.DoesNotContain(choices, c => c.StartsWith("Undo: "));
                Assert.All(ApplicationDefaults.ToolbarExtras, saved => Assert.Contains(saved, choices));
            }
            finally { w.Close(); }
        });
    }
}
