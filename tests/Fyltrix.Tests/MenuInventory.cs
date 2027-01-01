using System.IO;
using System.IO.Compression;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Builds the right-click menu for every kind of selection and lists the commands in it.</summary>
internal static class MenuInventory
{
    private static readonly (string Name, string[] Files)[] Selections =
    {
        ("background", Array.Empty<string>()), ("text file", new[] { "a.txt" }), ("downloaded file", new[] { "down.txt" }), ("program", new[] { "tool.exe" }), ("picture", new[] { "pic.png" }),
        ("pdf", new[] { "doc.pdf" }), ("video", new[] { "movie.mp4" }), ("zip", new[] { "arc.zip" }), ("two zips", new[] { "arc.zip", "arc2.zip" }), ("two files", new[] { "a.txt", "b.txt" }),
        ("two pdfs", new[] { "doc.pdf", "doc2.pdf" }), ("two pictures", new[] { "pic.png", "pic2.jpg" }), ("three files", new[] { "a.txt", "b.txt", "pic.png" }),
        ("folder", new[] { "Folder1" }), ("two folders", new[] { "Folder1", "Folder2" }), ("file and folder", new[] { "a.txt", "Folder1" }),
    };

    /// <summary>One line for each menu: its name, then the commands by ID; "!" is a grey one, "id*8" eight without an own ID below it.</summary>
    internal static List<string> Collect(TempDir t, Action<string, ContextMenu>? also = null, Action<AppSettings>? configure = null)
    {
        var lines = new List<string>();
        foreach (var n in new[] { "a.txt", "b.txt", "tool.exe", "doc.pdf", "doc2.pdf", "pic.png", "pic2.jpg", "movie.mp4", "down.txt" }) if (!File.Exists(t["d/" + n])) t.File("d/" + n, "x");
        t.Dir("d/Folder1"); t.Dir("d/Folder2");
        if (!File.Exists(t["d/arc.zip"]))
        {
            t.File("z/in.txt", "x"); t.File("z/sub/in2.txt", "x");
            ZipFile.CreateFromDirectory(t["z"], t["d/arc.zip"]);
            File.Copy(t["d/arc.zip"], t["d/arc2.zip"]);
            File.WriteAllText(t["d/down.txt"] + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        var clipboard = MainWindow.ClipboardFactory;
        MainWindow.ClipboardFactory = () => new MemoryFileClipboard();
        var w = MainWindowUiTests.OpenWindow(t, t["d"], s =>
        {
            s.CustomActions.Add(new CustomAction { Name = "Mine", Program = "notepad.exe" });
            configure?.Invoke(s);
        });
        try
        {
            void Add(string name, IList<FileItem> items)
            {
                var menu = w.BuildContextMenu(w.View!, items);
                lines.Add(name + ": " + string.Join(" ", Commands(menu, name).OrderBy(c => c, StringComparer.Ordinal)));
                also?.Invoke(name, menu);
            }
            foreach (var (name, files) in Selections) Add(name, files.Select(f => w.View!.Items.Single(i => i.Name == f)).ToList());
            w.View!.Navigate(t["d/arc.zip"]);
            Sta.WaitUntil(() => w.View.IsArchive && w.View.Items.Count == 2, "archive");
            Add("in a zip, background", new List<FileItem>());
            Add("in a zip, file", w.View.Items.Where(i => !i.IsDirectory).ToList());
            Add("in a zip, folder", w.View.Items.Where(i => i.IsDirectory).ToList());
            w.View.Navigate(FolderView.ThisPC);
            Sta.WaitUntil(() => w.View.CurrentPath == FolderView.ThisPC && w.View.Items.Any(i => i.IsDrive), "drives");
            Add("this pc, background", new List<FileItem>());
            Add("drive", w.View.Items.Where(i => i.IsDrive).Take(1).ToList());
            w.View.Navigate(t["d"]);
            Sta.WaitUntil(() => w.View.CurrentPath == t["d"] && w.View.Items.Any(i => i.Name == "a.txt"), "folder");
            w.View.StartSearch("a.txt");
            Sta.WaitUntil(() => w.View.IsSearchResults && w.View.Items.Any(i => i.Name == "a.txt"), "search");
            Add("search result", w.View.Items.Where(i => i.Name == "a.txt").ToList());
        }
        finally { w.Close(); MainWindow.ClipboardFactory = clipboard; }
        return lines;
    }

    private static IEnumerable<string> Commands(ContextMenu menu, string name)
    {
        foreach (var b in ContextActionBar.Buttons(menu)) yield return "icon:" + b.Tag + (b.IsEnabled ? "" : "!");
        foreach (var c in Below(menu, null))
            // Windows decides for which types it offers this; Windows Server also does for PDF. A program has it everywhere.
            if (c != "run-as-administrator" || name == "program") yield return c;
    }

    private static IEnumerable<string> Below(ItemsControl parent, string? parentId)
    {
        int unnamed = 0;
        foreach (var item in parent.Items.OfType<MenuItem>().Where(i => i.Header is string))
        {
            var id = CommandId.Of(item);
            // the entry that only opens a submenu is not a command
            if (item.HasItems) { foreach (var c in Below(item, id)) yield return c; continue; }
            // depends on what is installed on this computer
            if (id is "open-in-ide" or "open-git-bash") continue;
            if (id is null or "label" or "folder-icon") unnamed++;
            else yield return id + (item.IsEnabled ? "" : "!");
        }
        if (unnamed > 0) yield return (parentId is "label" or "group-tags" ? "label" : parentId == "group-folder-icon" ? "folder-icon" : parentId) + "*" + unnamed;
    }
}
