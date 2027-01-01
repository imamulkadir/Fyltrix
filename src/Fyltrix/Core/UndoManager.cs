namespace Fyltrix.Core;

public interface IUndoAction
{
    string Description { get; }
    /// <summary>Reverts the action. Returns an error message, or null on success. After an error it may be called again: it
    /// then does only what is still to be done.</summary>
    string? Undo(IntPtr owner);
    /// <summary>Paths touched by the undo, so the views can refresh.</summary>
    IEnumerable<string> AffectedFolders { get; }
    /// <summary>Done at once, like a rename: needs no thread of its own.</summary>
    bool IsQuick => false;
    /// <summary>What was renamed or moved, for what Fyltrix remembers about a folder by its path.</summary>
    IReadOnlyList<(string from, string to)> Moves => [];
}

public sealed class UndoManager
{
    private readonly List<IUndoAction> _steps = new(); // the newest last
    private const int Limit = 100;

    public event EventHandler? Changed;

    /// <summary>A step is being undone. The next one waits for it: steps build on each other.</summary>
    public bool Running { get; private set; }
    public bool CanUndo => !Running && _steps.Count > 0;
    public IUndoAction? Newest => _steps.Count > 0 ? _steps[^1] : null;
    public string? NextDescription => Newest?.Description;

    public void Push(IUndoAction action)
    {
        _steps.Add(action);
        if (_steps.Count > Limit) _steps.RemoveAt(0);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The user stopped the undo in Windows' own dialog.</summary>
    public const string Cancelled = "Undo was cancelled.";

    /// <summary>Undoes the newest step. A step that fails stays available, so a briefly locked file doesn't cost the user
    /// the undo; <see cref="Skip"/> gives it up.</summary>
    public (IUndoAction? action, string? error) Undo(IntPtr owner) =>
        UndoAsync(owner, (_, undo) => Task.FromResult(undo())).GetAwaiter().GetResult();

    /// <summary>The same, with the work done wherever <paramref name="run"/> does it. New steps may be added meanwhile; they stay above
    /// this one.</summary>
    /// <param name="again">A step that failed, to be tried once more, whatever came after it.</param>
    public async Task<(IUndoAction? action, string? error)> UndoAsync(IntPtr owner, Func<IUndoAction, Func<string?>, Task<string?>> run, IUndoAction? again = null)
    {
        var action = again != null && _steps.Contains(again) ? again : Newest;
        if (Running || action == null) return (null, null);
        Running = true;
        Changed?.Invoke(this, EventArgs.Empty);
        string? error;
        try { error = await run(action, () => action.Undo(owner)); }
        catch (Exception ex) { error = ex.Message; }
        Running = false;
        if (error == null) _steps.Remove(action);
        Changed?.Invoke(this, EventArgs.Empty);
        return (action, error);
    }

    /// <summary>Gives up a step that can't be undone, so the steps before it can be reached.</summary>
    public void Skip(IUndoAction action)
    {
        if (!Running && _steps.Remove(action)) Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Undo for a copy or a new item: send the created items to the Recycle Bin.</summary>
public sealed class CreatedUndo : IUndoAction
{
    private readonly List<string> _created;
    private readonly List<(string original, DateTime when)> _replaced;
    private List<(string original, RecycleBin.Entry? entry)>? _toRestore;
    public string Description { get; }

    public CreatedUndo(string description, IEnumerable<string> created, IEnumerable<(string, DateTime)>? replaced = null)
    {
        Description = description;
        _created = created.ToList();
        _replaced = replaced?.ToList() ?? new();
        AffectedFolders = _created.Select(p => Path.GetDirectoryName(p) ?? p).Distinct().ToList();
    }

    public IEnumerable<string> AffectedFolders { get; }

    public string? Undo(IntPtr owner)
    {
        // Locate the replaced originals BEFORE recycling the copies (they share the same path).
        // Kept for another try: by then the newest entry for that path would be the copy.
        _toRestore ??= _replaced.Select(r => (r.original, entry: RecycleBin.Find(r.original, r.when.AddSeconds(-5)))).ToList();
        var existing = _created.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        if (existing.Count > 0 && !FileOps.Delete(existing, permanent: false, owner, silent: true))
            return UndoManager.Cancelled;
        _created.Clear(); // done: a restored original may now have the same path and must survive another try
        return UndoSteps.Run(_toRestore, e => RecycleBin.Restore(e.original, e.entry));
    }
}

/// <summary>Undo for a move: move every item back.</summary>
public sealed class MoveUndo : IUndoAction
{
    private readonly List<(string from, string to)> _moves;
    private readonly List<(string original, DateTime when)> _replaced;
    private readonly Func<string, DateTime, string?> _restore;
    public string Description { get; }

    public MoveUndo(string description, IEnumerable<(string from, string to)> moves, IEnumerable<(string, DateTime)>? replaced = null)
        : this(description, moves, replaced, RecycleBin.Restore) { }

    // A scoped boundary lets tests restore without the real Recycle Bin.
    internal MoveUndo(string description, IEnumerable<(string from, string to)> moves, IEnumerable<(string, DateTime)>? replaced,
        Func<string, DateTime, string?> restore)
    {
        Description = description;
        _moves = moves.ToList();
        Moves = _moves.ToList();
        _replaced = replaced?.ToList() ?? new();
        _restore = restore;
        AffectedFolders = _moves.SelectMany(m => new[] { Path.GetDirectoryName(m.from), Path.GetDirectoryName(m.to) })
            .Where(p => p != null).Select(p => p!).Distinct().ToList();
    }

    public IEnumerable<string> AffectedFolders { get; }
    public IReadOnlyList<(string from, string to)> Moves { get; }

    public string? Undo(IntPtr owner)
    {
        var back = _moves.Where(m => File.Exists(m.to) || Directory.Exists(m.to)).ToList();
        if (back.Count > 0 && !FileOps.RunMulti(Native.FO_MOVE, back.Select(m => m.to).ToList(), back.Select(m => m.from).ToList(), owner))
            return UndoManager.Cancelled;
        _moves.Clear(); // done: a restored original may now be where the moved item was and must stay there
        return UndoSteps.Run(_replaced, r => _restore(r.original, r.when));
    }
}

public sealed class RenameUndo : IUndoAction
{
    private readonly string _oldPath, _newPath;
    public string Description { get; }

    public RenameUndo(string oldPath, string newPath)
    {
        _oldPath = oldPath;
        _newPath = newPath;
        Description = $"Rename '{Path.GetFileName(newPath)}' back to '{Path.GetFileName(oldPath)}'";
    }

    public IEnumerable<string> AffectedFolders => new[] { Path.GetDirectoryName(_oldPath) ?? _oldPath };
    public IReadOnlyList<(string from, string to)> Moves => [(_oldPath, _newPath)];
    public bool IsQuick => true;

    public string? Undo(IntPtr owner)
    {
        try { FileOps.Rename(_newPath, Path.GetFileName(_oldPath)); return null; }
        catch (Exception ex) { return ex.Message; }
    }
}

/// <summary>Undo for a batch rename: every item gets its old name back.</summary>
public sealed class BatchRenameUndo : IUndoAction
{
    private readonly List<(string from, string to)> _renamed;
    public string Description { get; }

    public BatchRenameUndo(IEnumerable<(string from, string to)> renamed)
    {
        _renamed = renamed.ToList();
        Description = $"Rename {_renamed.Count} item{(_renamed.Count == 1 ? "" : "s")} back";
    }

    public IReadOnlyList<(string from, string to)> Moves => _renamed;
    public IEnumerable<string> AffectedFolders => _renamed.Select(r => Path.GetDirectoryName(r.from) ?? r.from).Distinct();
    public bool IsQuick => true;

    public string? Undo(IntPtr owner)
    {
        var errors = Tools.BatchRename.Revert(_renamed);
        return errors.Count > 0 ? string.Join("\n", errors) : null;
    }
}

/// <summary>Undo for a delete to the Recycle Bin: restore each item to its original path.</summary>
public sealed class DeleteUndo : IUndoAction
{
    private readonly List<string> _paths;
    private readonly DateTime _whenUtc;
    private readonly Func<string, DateTime, string?> _restore;
    public string Description { get; }

    public DeleteUndo(IEnumerable<string> paths, DateTime whenUtc) : this(paths, whenUtc, RecycleBin.Restore) { }

    // A scoped boundary lets tests restore only their isolated recycle store.
    internal DeleteUndo(IEnumerable<string> paths, DateTime whenUtc, Func<string, DateTime, string?> restore)
    {
        _paths = paths.ToList();
        _whenUtc = whenUtc;
        _restore = restore;
        AffectedFolders = _paths.Select(p => Path.GetDirectoryName(p) ?? p).Distinct().ToList();
        Description = _paths.Count == 1 ? $"Restore '{Path.GetFileName(_paths[0])}'" : $"Restore {_paths.Count} deleted items";
    }

    public IEnumerable<string> AffectedFolders { get; }

    /// <summary>Only with a store of a test, which is a folder.</summary>
    public bool IsQuick => _restore != (Func<string, DateTime, string?>)RecycleBin.Restore;

    public string? Undo(IntPtr owner) => UndoSteps.Run(_paths, p => _restore(p, _whenUtc));
}

internal static class UndoSteps
{
    /// <summary>Runs each step and takes the successful ones off the list, so another try only repeats what failed.
    /// Returns the errors, or null.</summary>
    internal static string? Run<T>(List<T> steps, Func<T, string?> run)
    {
        var errors = new List<string>();
        steps.RemoveAll(s =>
        {
            if (run(s) is not { } error) return true;
            errors.Add(error);
            return false;
        });
        return errors.Count > 0 ? string.Join("\n", errors) : null;
    }
}
