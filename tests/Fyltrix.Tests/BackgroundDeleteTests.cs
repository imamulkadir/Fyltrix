using System.IO;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Deleting and undoing on a thread of their own: the window stays usable, the order stays right, nothing is cut off.
/// "Deleted" files go to a folder of the test, never to the real Recycle Bin.</summary>
[Collection("UI")]
public class BackgroundDeleteTests
{
    /// <summary>Deletes into a folder, held up until the test lets it go.</summary>
    private sealed class SlowBin(TempDir t) : IDisposable
    {
        public readonly ManualResetEventSlim Started = new(), Release = new();
        public readonly List<string[]> Requests = new();
        public int ThreadId;
        public string? Refuses;
        private readonly string _store = t.Dir("_bin");

        public bool Delete(IList<string> paths, bool permanent)
        {
            lock (Requests) Requests.Add(paths.ToArray());
            ThreadId = Environment.CurrentManagedThreadId;
            Started.Set();
            Release.Wait(TimeSpan.FromSeconds(30));
            foreach (var p in paths) if (Path.GetFileName(p) != Refuses) File.Move(p, Path.Combine(_store, Path.GetFileName(p)));
            return Refuses == null;
        }

        public string? Restore(string path, DateTime when) { File.Move(Path.Combine(_store, Path.GetFileName(path)), path); return null; }
        public void Dispose() { Release.Set(); }
    }

    private static void WithWindow(Action<TempDir, MainWindow, SlowBin> check)
    {
        using var t = new TempDir();
        foreach (var n in new[] { "a", "b", "c", "d" }) t.File($"data/{n}.txt", n);
        t.File("other/x.txt");
        Sta.Run(() =>
        {
            using var bin = new SlowBin(t);
            var w = MainWindowUiTests.OpenWindow(t, t["data"], s => s.Theme = ThemeMode.Dark);
            w.DeleteInBackgroundForTest = bin.Delete;
            w.RestoreDeletedForTest = bin.Restore;
            try { check(t, w, bin); }
            finally
            {
                bin.Release.Set();
                Sta.WaitUntil(() => w.ActiveTransferCount == 0, "nothing is running");
                w.Close();
            }
        });
    }

    private static void Delete(MainWindow w, params string[] paths) { w.View!.SelectPaths(paths); w.HandleFileShortcut(Key.Delete, false, false); }
    private static void Undo(MainWindow w) => w.HandleFileShortcut(Key.Z, true, false);

    [Fact]
    public void The_next_file_is_selected_although_the_list_was_read_again_during_the_question() => WithWindow((t, w, bin) =>
    {
        bin.Release.Set();
        w.ConfirmPermanentDeleteForTest = _ => { var refresh = w.View!.Refresh(); Sta.WaitUntil(() => refresh.IsCompleted, "read again"); return true; };
        w.View!.SelectPaths([t["data/b.txt"]]); w.HandleFileShortcut(Key.Delete, false, true);
        Sta.WaitUntil(() => w.DeleteTask.IsCompleted && w.View!.Items.Count == 3, "deleted"); Sta.DoEvents(100);
        Assert.Equal("c.txt", Assert.Single(w.View!.SelectedItems).Name);
    });

    [Fact]
    public void The_window_stays_usable_while_files_are_deleted_and_closing_cuts_nothing_off() => WithWindow((t, w, bin) =>
    {
        int blocked = 0;
        w.TransferCloseBlockedForTest = n => blocked = n;
        Delete(w, t["data/a.txt"]);
        Sta.WaitUntil(() => bin.Started.IsSet, "delete started");
        Assert.NotEqual(Environment.CurrentManagedThreadId, bin.ThreadId);
        Assert.False(w.DeleteTask.IsCompleted);
        Assert.Equal(1, w.ActiveTransferCount);
        Assert.Equal("Wait for file operations to finish.", w.UpdateCloseProblem());
        w.NoTrayForTest = true; w.Close(); // the window goes, the delete goes on
        Assert.Equal(0, blocked); Assert.False(w.IsVisible); Assert.True(w.InBackground); Assert.False(w.DeleteTask.IsCompleted);
        var back = w.AnswerAsync("back from downloading"); Sta.WaitUntil(() => back.IsCompleted, "asked"); back.Result.After!(); Sta.WaitUntil(() => w.IsVisible, "started again: the same window");

        w.View!.Navigate(t["other"]);
        Sta.WaitUntil(() => w.View.Items.Any(i => i.Name == "x.txt"), "another folder meanwhile");
        bin.Release.Set();
        Sta.WaitUntil(() => w.DeleteTask.IsCompleted, "deleted");
        Assert.False(File.Exists(t["data/a.txt"]));
        Assert.Equal(t["other"], w.View.CurrentPath);
        Assert.Contains("1 item", w.OperationStatusForTest);
        w.TransferCloseBlockedForTest = null;
    });

    [Fact]
    public void Undo_right_after_a_delete_brings_back_that_delete() => WithWindow((t, w, bin) =>
    {
        w.UndoStack.Push(new CreatedUndo("an older step", new[] { t["data/d.txt"] })); // would recycle d.txt
        Delete(w, t["data/a.txt"], t["data/b.txt"]);
        Sta.WaitUntil(() => bin.Started.IsSet, "delete started");
        Undo(w);
        Undo(w); // impatient: still one undo
        Assert.False(w.UndoTask.IsFaulted);
        bin.Release.Set();
        Sta.WaitUntil(() => File.Exists(t["data/a.txt"]) && File.Exists(t["data/b.txt"]) && w.UndoStack.NextDescription == "an older step", "both are back");
        Assert.True(File.Exists(t["data/d.txt"]));
    });

    [Fact]
    public void When_nothing_was_deleted_the_waiting_undo_touches_no_older_step() => WithWindow((t, w, bin) =>
    {
        w.UndoStack.Push(new CreatedUndo("an older step", new[] { t["data/d.txt"] }));
        bin.Refuses = "a.txt";
        Delete(w, t["data/a.txt"]);
        Sta.WaitUntil(() => bin.Started.IsSet, "delete started");
        Undo(w);
        var undo = w.UndoTask;
        bin.Release.Set();
        Sta.WaitUntil(() => undo.IsCompleted, "undo gives up");
        Assert.Contains("nothing was undone", w.OperationStatusForTest);
        Assert.Equal("an older step", w.UndoStack.NextDescription);
        Assert.True(File.Exists(t["data/d.txt"]));
    });

    [Fact]
    public void Files_on_their_way_out_are_not_deleted_twice_and_others_can_be() => WithWindow((t, w, bin) =>
    {
        Delete(w, t["data/a.txt"]);
        Sta.WaitUntil(() => bin.Started.IsSet, "delete started");
        Delete(w, t["data/a.txt"], t["data/b.txt"]);
        Assert.Contains("already being deleted", w.OperationStatusForTest);
        Delete(w, t["data/c.txt"]);
        Sta.WaitUntil(() => { lock (bin.Requests) return bin.Requests.Count == 2; }, "the second delete");
        Assert.Equal(2, w.ActiveTransferCount);
        bin.Release.Set();
        Sta.WaitUntil(() => w.ActiveTransferCount == 0, "both done");
        Assert.True(File.Exists(t["data/b.txt"]));
        Assert.False(File.Exists(t["data/a.txt"]) || File.Exists(t["data/c.txt"]));
    });

    [Fact]
    public void A_finished_delete_leaves_a_new_selection_alone() => WithWindow((t, w, bin) =>
    {
        Delete(w, t["data/a.txt"]);
        Sta.WaitUntil(() => bin.Started.IsSet, "delete started");
        w.View!.SelectPaths(new[] { t["data/d.txt"] });
        bin.Release.Set();
        Sta.WaitUntil(() => w.DeleteTask.IsCompleted && w.View.Items.All(i => i.Name != "a.txt"), "deleted and listed");
        Sta.DoEvents(200);
        Assert.Equal(new[] { "d.txt" }, w.View.SelectedItems.Select(i => i.Name));
    });

    private sealed class SlowUndo(Func<string?> undo) : IUndoAction
    {
        public string Description => "a slow step";
        public IEnumerable<string> AffectedFolders => Array.Empty<string>();
        public string? Undo(IntPtr owner) => undo();
    }

    [Fact]
    public void Undo_runs_in_the_background_one_at_a_time_and_a_newer_step_stays_above_a_failed_one() => WithWindow((t, w, bin) =>
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int runs = 0, thread = 0;
        var step = new SlowUndo(() => { runs++; thread = Environment.CurrentManagedThreadId; started.Set(); release.Wait(TimeSpan.FromSeconds(30)); return runs == 1 ? "in use" : null; });
        w.UndoStack.Push(step);
        var choices = new Queue<MainWindow.UndoFailedChoice>(new[] { MainWindow.UndoFailedChoice.TryAgain });
        w.UndoFailedForTest = _ => choices.Dequeue();
        Undo(w);
        var undo = w.UndoTask;
        Sta.WaitUntil(() => started.IsSet, "undo started");
        Assert.NotEqual(Environment.CurrentManagedThreadId, thread);
        Assert.False(w.UndoStack.CanUndo);
        Undo(w);
        Assert.Contains("still running", w.OperationStatusForTest);
        var newer = new SlowUndo(() => null);
        w.UndoStack.Push(newer); // something else is finished meanwhile
        release.Set();
        Sta.WaitUntil(() => undo.IsCompleted, "tried again and done");
        Assert.Equal(2, runs); // the same step again, not the newer one
        Assert.Same(newer, w.UndoStack.Newest);
    });

    [Fact]
    public void Undo_keeps_the_newest_hundred_steps_in_order()
    {
        var stack = new UndoManager();
        var done = new List<int>();
        for (int i = 0; i < 105; i++) { int n = i; stack.Push(new SlowUndo(() => { done.Add(n); return null; })); }
        while (stack.CanUndo) Assert.Null(stack.Undo(IntPtr.Zero).error);
        Assert.Equal(Enumerable.Range(5, 100).Reverse(), done);
    }
}
