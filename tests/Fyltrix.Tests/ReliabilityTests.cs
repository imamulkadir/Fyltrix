using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Roadmap Stage 0.6: large selections (R1), undo that can be tried again (R2), settings that are never lost silently (R3).</summary>
[Collection("UI")]
public class ReliabilityTests
{
    private static bool Enabled(MainWindow w, string id) => ((Button)w.ToolbarForTest.Single(b => b.Id == id).Element).IsEnabled;

    private static void Files(TempDir t, string folder, int count)
    {
        t.Dir(folder);
        for (int i = 0; i < count; i++) File.WriteAllText(t[$"{folder}/f{i:0000}.txt"], "");
    }

    // ------------------------------------------------------------------ R1: large selections

    [Fact]
    public void Large_selection_is_checked_in_the_background_and_keeps_the_rules()
    {
        using var t = new TempDir(); Files(t, "many", 600);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["many"]);
            using var gate = new ManualResetEventSlim();
            try
            {
                var view = w.View!;
                int ui = Environment.CurrentManagedThreadId, onUi = 0, checkedFiles = 0;
                string? unreadable = null;
                w.ReadableForTest = path =>
                {
                    if (Environment.CurrentManagedThreadId == ui) { onUi++; return true; }
                    gate.Wait(10_000);
                    Interlocked.Increment(ref checkedFiles);
                    return path != unreadable;
                };
                view.List.SelectAll(); // returns while no file has been checked yet
                Assert.Equal(600, view.SelectedItems.Count);
                Assert.True(Enabled(w, "copy") && Enabled(w, "cut") && Enabled(w, "delete"));
                Assert.False(Enabled(w, "quickview") || Enabled(w, "compare"));
                var menu = w.BuildContextMenu(view, view.SelectedItems); // neither the menu nor a command waits for the check
                Assert.True(MainWindowUiTests.Action(menu, "Copy").IsEnabled);
                gate.Set();
                Sta.WaitUntil(() => w.SelectionCheckTask.IsCompleted, "background check");
                Assert.Equal(600, checkedFiles);
                Assert.Equal(0, onUi);
                Assert.True(Enabled(w, "copy"));

                // one file that can't be read: Copy is off, Cut and Delete stay on, as for a small selection
                view.List.UnselectAll();
                unreadable = t["many/f0300.txt"];
                view.List.SelectAll();
                Sta.WaitUntil(() => w.SelectionCheckTask.IsCompleted, "second check");
                Assert.False(Enabled(w, "copy"));
                Assert.True(Enabled(w, "cut") && Enabled(w, "delete"));
                Assert.False(MainWindowUiTests.Action(w.BuildContextMenu(view, view.SelectedItems), "Copy").IsEnabled);
                Assert.Equal(0, onUi);
            }
            finally { gate.Set(); w.Close(); }
        });
    }

    [Theory]
    [InlineData(100)] // asked for one by one
    [InlineData(600)] // compared with one listing of the folder
    public void Large_selection_with_a_vanished_file_is_not_acted_on(int count)
    {
        using var t = new TempDir(); Files(t, "many", count);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["many"]);
            try
            {
                int deletes = 0;
                w.DeleteFilesForTest = (_, _, _) => { deletes++; return true; };
                w.View!.List.SelectAll();
                File.Delete(t["many/f0050.txt"]);
                w.HandleFileShortcut(Key.Delete, false, false); // before the folder is listed again
                Assert.Equal(0, deletes);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Restoring_a_large_selection_is_reported_as_one_change()
    {
        using var t = new TempDir(); Files(t, "many", 300);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["many"]);
            try
            {
                var view = w.View!;
                view.List.SelectAll();
                Sta.WaitUntil(() => w.SelectionCheckTask.IsCompleted, "check");
                int before = w.SelectionReportsForTest;
                var refresh = view.Refresh();
                Sta.WaitUntil(() => refresh.IsCompleted, "refresh");
                Assert.Equal(300, view.SelectedItems.Count);
                view.SortBy(SortColumn.Size, false);
                Assert.Equal(300, view.SelectedItems.Count);
                view.SelectPaths(view.Items.Select(i => i.FullPath).ToList());
                Assert.Equal(300, view.SelectedItems.Count);
                Assert.InRange(w.SelectionReportsForTest - before, 1, 30); // was once per file, each time for all of them

                // part of the folder, and with a filter: only files that are shown can be selected
                view.SelectPaths(new[] { t["many/f0007.txt"], t["many/f0003.txt"] });
                Assert.Equal(new[] { "f0003.txt", "f0007.txt" }, view.SelectedItems.Select(i => i.Name).Order());
                view.SetFilter("f000");
                view.SelectPaths(Enumerable.Range(5, 10).Select(i => t[$"many/f{i:0000}.txt"]));
                Assert.Equal(Enumerable.Range(5, 5).Select(i => $"f{i:0000}.txt"), view.SelectedItems.Select(i => i.Name).Order());
            }
            finally { w.Close(); }
        });
    }

    // ------------------------------------------------------------------ R2: undo

    [Fact]
    public void Failed_undo_can_be_tried_again_or_skipped()
    {
        using var t = new TempDir(); t.File("data/a.txt", "a"); t.File("data/b.txt", "b");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["data"]);
            try
            {
                void Rename(string from, string to)
                {
                    FileOps.Rename(t["data/" + from], to);
                    w.UndoStack.Push(new RenameUndo(t["data/" + from], t["data/" + to]));
                }
                Rename("a.txt", "a2.txt");
                Rename("b.txt", "b2.txt");
                var choices = new Queue<MainWindow.UndoFailedChoice>();
                int asked = 0;
                FileStream? held = File.Open(t["data/b2.txt"], FileMode.Open, FileAccess.Read, FileShare.None);
                try
                {
                    w.UndoFailedForTest = _ => { asked++; return choices.Dequeue(); };
                    choices.Enqueue(MainWindow.UndoFailedChoice.Keep);
                    w.RunCommand(w.PaletteEntries("").First(e => e.Title.StartsWith("Undo")).Title);
                    Assert.Equal(1, asked);
                    Assert.True(Enabled(w, "undo"));
                    Assert.Contains("b.txt", w.UndoStack.NextDescription);

                    // "Try again" once the file is free
                    w.UndoFailedForTest = _ => { asked++; held!.Dispose(); held = null; return MainWindow.UndoFailedChoice.TryAgain; };
                    w.RunCommand(w.PaletteEntries("").First(e => e.Title.StartsWith("Undo")).Title);
                    Assert.Equal(2, asked);
                    Assert.True(File.Exists(t["data/b.txt"]));
                    Assert.Contains("a.txt", w.UndoStack.NextDescription);
                }
                finally { held?.Dispose(); }

                // a step that can never work doesn't block the ones before it
                w.UndoStack.Push(new DeleteUndo(new[] { t["data/gone.txt"] }, DateTime.UtcNow, (_, _) => "not in the Recycle Bin"));
                w.UndoFailedForTest = _ => MainWindow.UndoFailedChoice.Skip;
                w.RunCommand(w.PaletteEntries("").First(e => e.Title.StartsWith("Undo")).Title);
                w.RunCommand(w.PaletteEntries("").First(e => e.Title.StartsWith("Undo")).Title);
                Assert.True(File.Exists(t["data/a.txt"]));
                Assert.False(w.UndoStack.CanUndo);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Another_try_only_repeats_what_failed()
    {
        var calls = new List<string>();
        bool locked = true;
        var undo = new DeleteUndo(new[] { @"C:\x\1", @"C:\x\2", @"C:\x\3" }, DateTime.UtcNow, (p, _) => { calls.Add(p); return locked && p.EndsWith('2') ? "in use" : null; });
        var stack = new UndoManager();
        stack.Push(undo);
        Assert.Equal("in use", stack.Undo(IntPtr.Zero).error);
        Assert.True(stack.CanUndo);
        locked = false; calls.Clear();
        Assert.Null(stack.Undo(IntPtr.Zero).error);
        Assert.Equal(new[] { @"C:\x\2" }, calls);
        Assert.False(stack.CanUndo);
        Assert.Equal(new[] { @"C:\x" }, undo.AffectedFolders);
    }

    [Fact]
    public void Another_try_of_a_move_leaves_restored_originals_in_place()
    {
        // a and b were moved over existing files; undo moves both back, restores the old a, and can't restore the old b yet
        using var t = new TempDir(); t.Dir("from"); t.File("to/a.txt", "moved a"); t.File("to/b.txt", "moved b");
        bool locked = true;
        var undo = new MoveUndo("Move", new[] { (t["from/a.txt"], t["to/a.txt"]), (t["from/b.txt"], t["to/b.txt"]) },
            new[] { (t["to/a.txt"], DateTime.UtcNow), (t["to/b.txt"], DateTime.UtcNow) }, (path, _) =>
            {
                if (locked && path.EndsWith("b.txt")) return "in use";
                if (File.Exists(path)) return "already exists";
                File.WriteAllText(path, "old");
                return null;
            });
        Sta.Run(() => Assert.Equal("in use", undo.Undo(IntPtr.Zero)));
        locked = false;
        Sta.Run(() => Assert.Null(undo.Undo(IntPtr.Zero)));
        Assert.Equal("moved a", File.ReadAllText(t["from/a.txt"]));
        Assert.Equal("moved b", File.ReadAllText(t["from/b.txt"]));
        Assert.Equal("old", File.ReadAllText(t["to/a.txt"]));
        Assert.Equal("old", File.ReadAllText(t["to/b.txt"]));
    }

    // ------------------------------------------------------------------ R3: settings

    private static void WithSettings(Action<TempDir> test)
    {
        using var t = new TempDir();
        var previous = AppSettings.Folder;
        AppSettings.Folder = t.Path;
        try { test(t); }
        finally { AppSettings.Folder = previous; }
    }

    [Theory]
    [InlineData("{ \"Favourites\": [\"C:\\\\Work\"], \"Theme\": ")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{ \"Theme\": 1, \"ActiveTab\": \"text\" }")]
    public void Unreadable_settings_are_kept_before_defaults_replace_them(string content) => WithSettings(t =>
    {
        File.WriteAllText(t["settings.json"], content);
        var settings = AppSettings.Load();
        var copy = Assert.Single(Directory.GetFiles(t.Path, "settings.unreadable-*.json"));
        Assert.Contains(copy, settings.LoadProblem);
        settings.StartupFolder = "This PC";
        Assert.True(settings.Save());
        Assert.Equal(content, File.ReadAllText(copy));
        var next = AppSettings.Load();
        Assert.Null(next.LoadProblem);
        Assert.Equal("This PC", next.StartupFolder);
        Assert.Single(Directory.GetFiles(t.Path, "settings.unreadable-*.json"));
        Assert.DoesNotContain("Problem", File.ReadAllText(t["settings.json"])); // state, not a setting: an older version must still read the file
    });

    [Fact]
    public void Settings_file_in_use_is_never_overwritten_and_the_failure_is_reported() => WithSettings(t =>
    {
        var file = t["settings.json"];
        File.WriteAllText(file, JsonSerializer.Serialize(new { StartupFolder = @"C:\Work" }));
        var reasons = new List<string>();
        void Failed(string reason) => reasons.Add(reason);
        AppSettings.SaveFailed += Failed;
        try
        {
            AppSettings settings;
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Delete)) // can be replaced, but not read
            {
                settings = AppSettings.Load();
                Assert.NotNull(settings.LoadProblem);
                Assert.False(settings.Save());
                Assert.Single(reasons);
            }
            Assert.Contains("Work", File.ReadAllText(file));
            Assert.True(settings.Save()); // readable again: kept first, then replaced
            Assert.Contains("Work", File.ReadAllText(Assert.Single(Directory.GetFiles(t.Path, "settings.unreadable-*.json"))));

            File.Delete(file);
            Directory.CreateDirectory(file); // can't be written
            Assert.False(settings.Save());
            Assert.Equal(2, reasons.Count);
            Assert.NotNull(settings.SaveProblem);
        }
        finally { AppSettings.SaveFailed -= Failed; }
    });

    [Fact]
    public void Settings_window_stays_open_when_saving_fails()
    {
        using var t = new TempDir(); t.File("a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var file = Path.Combine(AppSettings.Folder, "settings.json");
                if (File.Exists(file)) File.Delete(file);
                Directory.CreateDirectory(file);
                var dialog = new SettingsPage(w, w.Settings, templates: new List<Core.Templates.FileTemplate>(), host: w.SettingsHostFor());
                Assert.False(dialog.TrySave());
                Assert.Contains(VisualTree_Texts(dialog), text => text.Contains("could not be saved"));
                Sta.WaitUntil(() => w.OperationStatusForTest.Contains("could not be saved"), "status message");
                Directory.Delete(file);
                Assert.True(dialog.TrySave());
                dialog.Close();
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void A_selection_made_while_the_folder_refreshes_is_kept()
    {
        using var t = new TempDir();
        for (int i = 0; i < 20; i++) t.File($"many/{i:00}.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["many"]);
            try
            {
                var view = w.View!;
                view.SelectPaths(new[] { t["many/03.txt"] });
                var refresh = view.Refresh(); // as the folder watcher does; the listing runs in the background
                Assert.False(refresh.IsCompleted);
                view.SelectPaths(new[] { t["many/03.txt"], t["many/04.txt"], t["many/05.txt"] });
                Sta.WaitUntil(() => refresh.IsCompleted, "refresh");
                Assert.Equal(new[] { "03.txt", "04.txt", "05.txt" }, view.SelectedItems.Select(i => i.Name).Order());

                refresh = view.Refresh(new[] { t["many/07.txt"] }); // a command that chooses what is selected still does
                view.SelectPaths(new[] { t["many/01.txt"] });
                Sta.WaitUntil(() => refresh.IsCompleted, "refresh");
                Assert.Equal("07.txt", Assert.Single(view.SelectedItems).Name);
            }
            finally { w.Close(); }
        });
    }

    private static IEnumerable<string> VisualTree_Texts(SettingsPage page) => page.Texts;
}
