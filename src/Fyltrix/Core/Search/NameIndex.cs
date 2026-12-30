using System.Diagnostics;
using System.IO.Enumeration;
using System.Text;

namespace Fyltrix.Core.Search;

/// <summary>What the index says about a search: the folders in which a name matches. When <see cref="Complete"/> is false it was
/// loaded from the last time and is still being checked: it gives first results, and the disk has to be searched as well.</summary>
internal sealed record IndexAnswer(IReadOnlyList<string> Folders, bool Complete);

/// <summary>State of the index for Settings.</summary>
public sealed record IndexStatus(int Names, int Folders, bool Reading, IReadOnlyList<(string Folder, string Reason)> Left);

/// <summary>Remembers the names in chosen folders, so that a search need not go through all of them on the disk. It only ever answers
/// "in which folders is there such a name"; those are then read as always, so a result is never out of date. Windows reports changes
/// while Fyltrix runs; at each start the folders are read again beside everything else. It stays on this computer.</summary>
internal sealed class NameIndex : IDisposable
{
    /// <summary>The index the searches of this window use; null when it is switched off.</summary>
    internal static NameIndex? Current { get; set; }
    /// <summary>With more names than this a folder is left out: the index would take too much memory.</summary>
    internal int MaxNames { get; init; } = 1_000_000;
    internal TimeSpan Settle { get; init; } = TimeSpan.FromMilliseconds(400);
    internal TimeSpan SaveEvery { get; init; } = TimeSpan.FromMinutes(15);
    private const int MaxChanges = 20_000;

    /// <summary>One folder: the names in it, each ended by a zero character, and those of them that are folders.</summary>
    private sealed class Node
    {
        public string Name = "", Names = "";
        public int Count;
        public Node[] Folders = Array.Empty<Node>();
        public int Total() { int n = Count; foreach (var f in Folders) n += f.Total(); return n; }
    }

    private sealed class Root
    {
        public required string Path;
        public Node? Tree;
        public DateTime Created;
        public bool Current, Read;
        public string? Problem;
        public FileSystemWatcher? Watcher;
        /// <summary>Folders in which something changed, and names that are new there.</summary>
        public readonly HashSet<string> Changed = new(StringComparer.OrdinalIgnoreCase), New = new(StringComparer.OrdinalIgnoreCase);
        public bool Lost;
        public DateTime LastChange;
    }

    private readonly string _file;
    private readonly object _gate = new(), _changes = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly CancellationTokenSource _stop = new();
    private readonly Thread _thread;
    private List<Root> _roots = new();
    private bool _hidden, _loaded, _unsaved, _reading;
    private DateTime _saved = DateTime.UtcNow;

    /// <summary>Something for Settings to show changed; raised on the index's own thread.</summary>
    internal event Action? Changed;

    internal NameIndex(string file)
    {
        _file = file;
        _thread = new Thread(Work) { IsBackground = true, Name = "Search index", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    // ------------------------------------------------------------------ which folders

    /// <summary>The folders to know, and whether hidden files belong to it. Folders that were known already stay as they are.</summary>
    internal void Use(IEnumerable<string> folders, bool hidden)
    {
        var wanted = Outermost(folders);
        lock (_gate)
        {
            if (_loaded && hidden != _hidden) foreach (var r in _roots) { r.Tree = null; r.Current = r.Read = false; }
            _hidden = hidden;
            var next = wanted.Select(p => _roots.FirstOrDefault(r => Same(r.Path, p)) ?? new Root { Path = p }).ToList();
            foreach (var gone in _roots.Except(next)) { gone.Watcher?.Dispose(); _unsaved = true; }
            _roots = next;
        }
        _wake.Set();
    }

    /// <summary>Reads everything again.</summary>
    internal void Rebuild()
    {
        lock (_gate) foreach (var r in _roots) r.Current = r.Read = false;
        _wake.Set();
    }

    /// <summary>Without folders that lie in another one and are found through it.</summary>
    private static List<string> Outermost(IEnumerable<string> folders)
    {
        var all = folders.Select(Clean).Where(f => f != null).Select(f => f!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f.Length).ToList();
        var kept = new List<string>();
        foreach (var f in all) if (!kept.Any(k => Inside(f, k) && Reached(k, f))) kept.Add(f);
        return kept;
    }

    /// <summary>A folder behind a link or a hidden folder isn't found from above it.</summary>
    private static bool Reached(string from, string folder)
    {
        try
        {
            for (var d = folder; !Same(d, from); d = Path.GetDirectoryName(d)!)
                if ((File.GetAttributes(d) & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) return false;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private static string? Clean(string folder)
    {
        try { return string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder) ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)); }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException) { return null; }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static bool Inside(string path, string folder) =>
        path.Length > folder.Length && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && (folder.EndsWith('\\') || path[folder.Length] == '\\');

    // ------------------------------------------------------------------ searching

    /// <summary>Where names under <paramref name="folder"/> match the pattern (* and ?), or null when the index can't tell.</summary>
    internal IndexAnswer? Find(string folder, string pattern, bool matchCase, bool hidden)
    {
        if (Clean(folder) is not { } start || pattern.IndexOfAny(new[] { '\\', '/' }) >= 0) return null;
        // the index is being worked on: searching the disk is better than waiting
        if (!Monitor.TryEnter(_gate, 200)) return null;
        try
        {
            if (hidden != _hidden) return null;
            var root = _roots.Where(r => Same(r.Path, start) || Inside(start, r.Path)).MaxBy(r => r.Path.Length);
            if (root == null) return null;
            if (root.Read && CreatedAt(root.Path) != root.Created) // gone, back again, or another folder has this name now
            {
                root.Current = root.Read = false;
                _wake.Set();
            }
            if (root.Tree == null) return null;
            if (root.Current) TakeChanges(root, 2_000);
            if (Locate(root, start) is not { } node) return null; // hidden, behind a link, or not known yet
            var found = new List<string>();
            var match = Matcher(pattern, matchCase);
            var next = new Queue<(Node, string)>();
            next.Enqueue((node, start));
            while (next.TryDequeue(out var at))
            {
                var (n, path) = at;
                if (match(n.Names)) found.Add(path);
                foreach (var f in n.Folders) next.Enqueue((f, Path.Combine(path, f.Name)));
            }
            return new(found, root.Current);
        }
        finally { Monitor.Exit(_gate); }
    }

    private static Func<string, bool> Matcher(string pattern, bool matchCase)
    {
        if (pattern is "*.*" or "*" or "." or "") return names => names.Length > 0; // Windows means everything, also names without a dot
        var how = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (pattern.Length > 2 && pattern[0] == '*' && pattern[^1] == '*' && pattern[1..^1] is var text && text.IndexOfAny(new[] { '*', '?', '<', '>', '"', '\0' }) < 0)
            return names => names.Contains(text, how);
        var expression = FileSystemName.TranslateWin32Expression(pattern);
        return names =>
        {
            for (int i = 0; i < names.Length;)
            {
                int end = names.IndexOf('\0', i);
                if (FileSystemName.MatchesWin32Expression(expression, names.AsSpan(i, end - i), !matchCase)) return true;
                i = end + 1;
            }
            return false;
        };
    }

    private static Node? Locate(Root root, string path)
    {
        var node = root.Tree;
        if (node == null || Same(path, root.Path)) return node;
        foreach (var name in path[root.Path.Length..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            node = Array.Find(node.Folders, f => Same(f.Name, name));
            if (node == null) return null;
        }
        return node;
    }

    internal IndexStatus Status()
    {
        lock (_gate)
            return new(_roots.Sum(r => r.Tree?.Total() ?? 0), _roots.Count(r => r.Tree != null), _reading || _roots.Any(r => !r.Read),
                _roots.Where(r => r.Problem != null).Select(r => (r.Path, r.Problem!)).ToList());
    }

    /// <summary>Tests: everything is read, and no change is waiting.</summary>
    internal bool IsCurrent { get { lock (_gate) lock (_changes) return _roots.All(r => r.Read && r.Changed.Count == 0 && r.New.Count == 0 && !r.Lost); } }

    // ------------------------------------------------------------------ reading and following

    private void Work()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                _wake.WaitOne(NextWait());
                if (_stop.IsCancellationRequested) break;
                try { WorkOnce(); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { Diagnostics.Log("Search index", ex); }
            }
        }
        catch (OperationCanceledException) { }
    }

    private TimeSpan NextWait()
    {
        lock (_gate) lock (_changes) return _roots.Any(r => !r.Read) ? TimeSpan.Zero : _roots.Any(r => r.Lost || r.Changed.Count > 0) ? Settle : _unsaved ? TimeSpan.FromMinutes(1) : Timeout.InfiniteTimeSpan;
    }

    private void WorkOnce()
    {
        if (!_loaded) Load();
        while (true)
        {
            Root? root;
            lock (_gate)
            {
                lock (_changes) foreach (var r in _roots) if (r.Lost) r.Current = r.Read = false;
                root = _roots.FirstOrDefault(r => !r.Read);
                _reading = root != null;
            }
            if (root == null) break;
            Read(root);
            Changed?.Invoke();
        }
        bool any = false;
        lock (_gate)
            foreach (var r in _roots.Where(r => r.Current))
            {
                lock (_changes) if (r.Changed.Count == 0 || DateTime.UtcNow - r.LastChange < Settle / 2) continue;
                TakeChanges(r, int.MaxValue);
                any = true;
            }
        if (any) Changed?.Invoke();
        if (_unsaved && (DateTime.UtcNow - _saved > SaveEvery || !File.Exists(_file))) Save();
    }

    private void Read(Root root)
    {
        root.Watcher?.Dispose();
        root.Watcher = null;
        lock (_changes) { root.Changed.Clear(); root.New.Clear(); root.Lost = false; }
        string? problem = null;
        Node? tree = null;
        var created = CreatedAt(root.Path);
        bool follows = false, hidden;
        lock (_gate) hidden = _hidden;
        if (created == default) problem = "not available";
        else if (!BuiltInDrive.Has(root.Path)) problem = "not on a built-in drive";
        else
        {
            follows = Follow(root); // first, so that nothing changes unnoticed while it is read
            if (!follows) problem = "changes can't be followed";
            int others, left;
            lock (_gate) others = _roots.Where(r => r != root).Sum(r => r.Tree?.Total() ?? 0);
            left = MaxNames - others;
            tree = follows ? ReadAll(root.Path, "", ref left) : null;
            if (left < 0) (tree, problem) = (null, "too many files");
        }
        lock (_gate)
        {
            if (tree == null) { root.Watcher?.Dispose(); root.Watcher = null; }
            (root.Tree, root.Problem, root.Created, root.Current, root.Read) = (tree, problem, created, tree != null, true);
            if (!_roots.Contains(root)) { root.Watcher?.Dispose(); return; } // not wanted any more
            if (hidden != _hidden) (root.Tree, root.Current, root.Read) = (null, false, false); // chosen differently meanwhile: once more
            _unsaved = true;
            _saved = default; // what was just read is worth keeping
        }
    }

    private static DateTime CreatedAt(string folder)
    {
        try { return Directory.Exists(folder) ? Directory.GetCreationTimeUtc(folder) : default; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return default; }
    }

    /// <summary>Folders nobody can rename: watching just below them keeps nobody from anything.</summary>
    private static readonly string[] Fixed = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Path.GetTempPath(),
    }.Where(f => f.Length > 0).Select(Path.TrimEndingDirectorySeparator).ToArray();

    /// <summary>Where to watch a folder from. Windows refuses to rename a folder while one inside it is watched, for every program; the
    /// watched folder itself can be renamed. So it is watched from the top: D:\Projects for D:\Projects\App.</summary>
    internal static string WatchPoint(string folder)
    {
        var top = Fixed.Where(f => Inside(folder, f)).MaxBy(f => f.Length) ?? Path.GetPathRoot(folder)!;
        if (Same(folder, top)) return folder;
        int start = top.EndsWith('\\') ? top.Length : top.Length + 1, end = folder.IndexOf('\\', start);
        return end < 0 ? folder : folder[..end];
    }

    /// <summary>The same rules as a search on the disk: links are not followed, hidden files only when they are shown.</summary>
    private EnumerationOptions Rules() => new()
    {
        IgnoreInaccessible = true, RecurseSubdirectories = false,
        AttributesToSkip = _hidden ? FileAttributes.ReparsePoint : FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    private (Node Node, List<string> Folders) ReadOne(string path, string name)
    {
        var names = new StringBuilder();
        var folders = new List<string>();
        int count = 0;
        try
        {
            foreach (var (item, folder) in new FileSystemEnumerable<(string, bool)>(path, (ref FileSystemEntry e) => (e.FileName.ToString(), e.IsDirectory), Rules()))
            {
                names.Append(item).Append('\0');
                count++;
                if (folder) folders.Add(item);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // gone or closed to us: a search finds nothing there either
        return (new Node { Name = name, Names = names.ToString(), Count = count }, folders);
    }

    private Node ReadAll(string path, string name, ref int left)
    {
        _stop.Token.ThrowIfCancellationRequested();
        var (node, folders) = ReadOne(path, name);
        left -= node.Count;
        if (left < 0 || folders.Count == 0) return node;
        node.Folders = new Node[folders.Count];
        for (int i = 0; i < folders.Count; i++) node.Folders[i] = left < 0 ? new Node { Name = folders[i] } : ReadAll(Path.Combine(path, folders[i]), folders[i], ref left);
        return node;
    }

    private bool Follow(Root root)
    {
        try
        {
            var w = new FileSystemWatcher(WatchPoint(root.Path))
            {
                IncludeSubdirectories = true, InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Attributes, // a file can become hidden
            };
            void Note(string? path, bool isNew)
            {
                if (path == null) return;
                bool itself = Same(path, root.Path) || Inside(root.Path, path);
                if (!itself && !Inside(path, root.Path)) return; // something beside it
                lock (_changes)
                {
                    root.LastChange = DateTime.UtcNow;
                    if (itself || root.Changed.Count + root.New.Count > MaxChanges) root.Lost = true; // moved, replaced, hidden…: read again
                    else
                    {
                        if (Path.GetDirectoryName(path) is { } parent) root.Changed.Add(parent);
                        if (isNew) root.New.Add(path);
                    }
                }
                _wake.Set();
            }
            w.Created += (_, e) => Note(e.FullPath, true);
            w.Deleted += (_, e) => Note(e.FullPath, false);
            w.Changed += (_, e) => Note(e.FullPath, false);
            w.Renamed += (_, e) => { Note(e.OldFullPath, false); Note(e.FullPath, true); };
            w.Error += (_, _) => { lock (_changes) root.Lost = true; _wake.Set(); }; // some changes were missed: read again
            w.EnableRaisingEvents = true;
            root.Watcher = w;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    /// <summary>Brings the folders in which something changed up to date. Under the gate. With more than <paramref name="most"/> names
    /// to read the root counts as not current, and the search looks on the disk as well.</summary>
    private void TakeChanges(Root root, int most)
    {
        List<string> changed, added;
        lock (_changes)
        {
            if (root.Lost) { root.Current = root.Read = false; _wake.Set(); return; }
            if (root.Changed.Count == 0) return;
            if (root.Changed.Count > most) { root.Current = root.Read = false; root.Lost = true; _wake.Set(); return; }
            (changed, added) = (root.Changed.OrderBy(p => p.Length).ToList(), root.New.ToList());
            root.Changed.Clear();
            root.New.Clear();
        }
        // a folder that appeared may have the name of one that was there before: it is read anew
        foreach (var path in added)
            if (Path.GetDirectoryName(path) is { } parent && Known(root, parent) is { } node && Array.Exists(node.Folders, f => Same(f.Name, Path.GetFileName(path))))
                node.Folders = Array.FindAll(node.Folders, f => !Same(f.Name, Path.GetFileName(path)));
        foreach (var path in changed)
        {
            if (Known(root, path) is not { } node) continue; // not indexed, or gone: its own folder has changed too
            var (now, folders) = ReadOne(path, node.Name);
            int left = MaxNames;
            node.Folders = folders.Select(f => Array.Find(node.Folders, old => old.Name == f) ?? ReadAll(Path.Combine(path, f), f, ref left)).ToArray();
            (node.Names, node.Count) = (now.Names, now.Count);
        }
        _unsaved = true;
    }

    private static Node? Known(Root root, string path) => Same(path, root.Path) || Inside(path, root.Path) ? Locate(root, path) : null;

    // ------------------------------------------------------------------ the file

    private static readonly byte[] Mark = "FyltrixNames1"u8.ToArray();

    /// <summary>What was known the last time, for first results while the folders are read again.</summary>
    private void Load()
    {
        _loaded = true;
        try
        {
            if (new FileInfo(_file) is not { Exists: true, Length: < 512L * 1024 * 1024 }) return;
            var clock = Stopwatch.StartNew();
            using var r = new BinaryReader(new BufferedStream(new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), 1 << 16), Encoding.Unicode);
            if (!r.ReadBytes(Mark.Length).AsSpan().SequenceEqual(Mark) || r.ReadBoolean() != _hidden) return;
            int count = r.ReadInt32(), left = MaxNames;
            for (int i = 0; i < count; i++)
            {
                var path = r.ReadString();
                var tree = ReadNode(r, ref left, 0);
                lock (_gate) if (_roots.FirstOrDefault(x => Same(x.Path, path)) is { Tree: null } root) root.Tree = tree;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OverflowException)
        {
            lock (_gate) foreach (var root in _roots) if (!root.Read) root.Tree = null; // damaged: read everything as the first time
        }
    }

    private static Node ReadNode(BinaryReader r, ref int left, int depth)
    {
        var node = new Node { Name = r.ReadString(), Names = r.ReadString(), Count = r.ReadInt32() };
        int folders = r.ReadInt32();
        if (depth > 4000 || node.Count < 0 || folders < 0 || folders > node.Count || (left -= node.Count) < 0 || node.Names.Length > 0 && node.Names[^1] != '\0') throw new InvalidDataException();
        node.Folders = new Node[folders];
        for (int i = 0; i < folders; i++) node.Folders[i] = ReadNode(r, ref left, depth + 1);
        return node;
    }

    private void Save()
    {
        lock (_gate)
        {
            var tmp = $"{_file}.{Environment.ProcessId}.tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
                using (var w = new BinaryWriter(new BufferedStream(File.Create(tmp), 1 << 16), Encoding.Unicode))
                {
                    var known = _roots.Where(r => r.Tree != null).ToList();
                    w.Write(Mark); w.Write(_hidden); w.Write(known.Count);
                    foreach (var r in known) { w.Write(r.Path); Write(w, r.Tree!); }
                }
                File.Move(tmp, _file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                try { File.Delete(tmp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            (_unsaved, _saved) = (false, DateTime.UtcNow); // not tried again at once when it failed
        }
        static void Write(BinaryWriter w, Node n)
        {
            w.Write(n.Name); w.Write(n.Names); w.Write(n.Count); w.Write(n.Folders.Length);
            foreach (var f in n.Folders) Write(w, f);
        }
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested) return;
        _stop.Cancel();
        _wake.Set();
        if (!_thread.Join(1500)) return; // a drive doesn't answer; the thread ends with the program
        if (_unsaved && _loaded) Save();
        foreach (var r in _roots) r.Watcher?.Dispose();
    }

    /// <summary>Switched off: nothing about the user's files stays behind.</summary>
    internal static void Delete(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Diagnostics.Log("Search index", ex, "delete"); }
    }
}
