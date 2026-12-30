using System.Net.Http.Headers;

namespace Fyltrix.Core.Web;

internal enum DownloadState { Queued, Connecting, Downloading, Pausing, Paused, Completed, Failed, Cancelled }

/// <summary>One file or one whole folder to be downloaded: a row of the Downloads tab. Its files come one after another, so it never
/// uses more than one connection. All changes of <see cref="State"/> happen under the manager's lock.</summary>
internal sealed class DownloadJob(WebEntry source, string folder, bool replace = false, WebSession? session = null)
{
    private const int MaxDepth = 60, MaxFiles = 200_000;

    internal WebEntry Source { get; } = source;
    internal string Folder { get; } = folder;
    internal DateTime Added { get; } = DateTime.UtcNow;
    internal DownloadState State { get; set; } = DownloadState.Queued;
    internal string? Error { get; set; }
    /// <summary>The finished file, or the folder made for a folder.</summary>
    internal string? Target { get; private set; }
    internal int Files { get; private set; } = 1;
    internal int FilesDone { get; private set; }
    private readonly List<string> _made = new(); // folders of its own
    private long _finished; // bytes of files that are complete
    private long _done, _total = source.IsDirectory ? -1 : source.Size;
    internal long Done => Interlocked.Read(ref _done);
    /// <summary>-1 when the server didn't say. For a folder it is the sum of what its pages say, often rounded.</summary>
    internal long Total => Interlocked.Read(ref _total);

    internal CancellationTokenSource? Stop;
    internal DownloadState Then; // what it becomes when it has stopped
    internal bool Removed;
    internal bool IsActive => State is DownloadState.Connecting or DownloadState.Downloading or DownloadState.Pausing;
    internal bool IsFinished => State is DownloadState.Completed or DownloadState.Failed or DownloadState.Cancelled;

    /// <summary>It came from a browser, whose cookies are only in memory: they are missing after a new start.</summary>
    internal bool FromBrowser { get; private init; } = session != null;

    private readonly WebPartial _partial = new();
    private List<SavedDownload.File>? _left;
    /// <summary>What belongs together is changed and saved under this lock.</summary>
    private readonly object _data = new();

    internal SavedDownload Save()
    {
        lock (_data)
        {
            var same = _partial.Same;
            return new()
            {
                Url = Source.Url, Name = Source.Name, IsDirectory = Source.IsDirectory, Size = Source.Size, Modified = Source.Modified, Folder = Folder, Replace = replace, FromBrowser = FromBrowser, Error = Error,
                State = State is DownloadState.Paused or DownloadState.Failed ? State : State == DownloadState.Pausing && Then == DownloadState.Paused ? DownloadState.Paused : DownloadState.Queued,
                Part = _partial.File, PartSize = _partial.Size, PartTag = same?.EntityTag?.Tag, PartModified = _partial.Modified, PartSafe = _partial.Safe, // last: with an older mark the server sends all of it again
                Target = Source.IsDirectory ? Target : null, Files = Files, FilesDone = FilesDone, Finished = _finished, Total = Total, Made = _made.ToList(), Left = _left?.ToList(),
            };
        }
    }

    internal static DownloadJob From(SavedDownload s)
    {
        var job = new DownloadJob(new(s.Url, s.Name, s.IsDirectory, s.Size, s.Modified), s.Folder, s.Replace) { State = s.State, Error = s.Error, FromBrowser = s.FromBrowser };
        if (s.Part != null)
            try
            {
                using (var file = new FileStream(s.Part, FileMode.Open, FileAccess.Write)) { s.PartSafe = Math.Min(s.PartSafe, file.Length); file.SetLength(Math.Max(0, s.PartSafe)); }
                (job._partial.File, job._partial.Size, job._partial.Modified, job._partial.Safe) = (s.Part, s.PartSize, s.PartModified, s.PartSafe);
                job._partial.Same = s.PartTag != null ? new(new EntityTagHeaderValue(s.PartTag)) : s.PartModified is { } m ? new(m) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException) { job._partial.File = null; s.PartSafe = 0; } // from the start
        else s.PartSafe = 0;
        (job.Target, job.Files, job.FilesDone, job._finished, job._left) = (s.Target, s.Files, s.FilesDone, s.Finished, s.Left);
        job._made.AddRange(s.Made);
        job._total = s.Total;
        job._done = s.Finished + s.PartSafe;
        return job;
    }

    /// <summary>Downloads what is still missing. Throws when it can't, or was stopped.</summary>
    internal void Run(CancellationToken cancel, Action received)
    {
        try { RunNow(cancel, received); }
        catch (IOException ex) when (FromBrowser && session == null && ex is not WebDownload.DiskFullException) { throw new IOException(ex.Message + " Start it again in the browser.", ex); }
    }

    private void RunNow(CancellationToken cancel, Action received)
    {
        if (!Source.IsDirectory)
        {
            Target = WebDownload.Fetch(Source.Url, Folder, WebDownload.SafeName(Source.Name), long.MaxValue, (got, size) => { Interlocked.Exchange(ref _total, size); Interlocked.Exchange(ref _done, got); received(); }, cancel, _partial, replace, session);
            FilesDone = 1;
            Interlocked.Exchange(ref _done, new FileInfo(Target).Length);
            Interlocked.Exchange(ref _total, Done);
            return;
        }
        if (_left == null) Plan(cancel);
        var failed = new List<SavedDownload.File>();
        string? firstError = null;
        while (_left!.Count > 0)
        {
            cancel.ThrowIfCancellationRequested();
            var part = _left[0];
            long before = _finished;
            string file;
            try { file = WebDownload.Fetch(part.Url, part.Folder, part.Name, long.MaxValue, (got, _) => { Interlocked.Exchange(ref _done, before + got); received(); }, cancel, _partial); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (ex is WebDownload.DiskFullException) throw; // the others won't fit either
                _partial.Delete();
                Interlocked.Exchange(ref _done, before);
                firstError ??= $"{part.Name}: {ex.Message}";
                failed.Add(part);
                lock (_data) _left.RemoveAt(0);
                continue;
            }
            long length = new FileInfo(file).Length;
            lock (_data)
            {
                _finished += length;
                Interlocked.Exchange(ref _done, _finished);
                if (Total >= 0) Interlocked.Add(ref _total, length - part.Size); // the page's number was rounded
                FilesDone++;
                _left.RemoveAt(0);
            }
        }
        lock (_data) _left = failed; // another try asks only for these
        if (failed.Count > 0) throw new IOException(failed.Count == 1 ? firstError : $"{failed.Count:N0} files are missing. {firstError}");
    }

    /// <summary>Reads the folder and all below it, then makes the local folders. Nothing is made when the server doesn't answer.</summary>
    private void Plan(CancellationToken cancel)
    {
        var parts = new List<SavedDownload.File>();
        var root = FileOps.UniqueName(Folder, WebDownload.SafeName(Source.Name));
        var folders = new List<string> { root };
        Collect(Source.Url, root, 1);
        foreach (var f in folders) Directory.CreateDirectory(f);
        lock (_data) { _made.AddRange(folders); (Target, _left, Files) = (root, parts, parts.Count); }
        Interlocked.Exchange(ref _total, parts.All(p => p.Size >= 0) ? parts.Sum(p => p.Size) : -1);

        void Collect(string url, string to, int depth)
        {
            if (depth > MaxDepth) throw new IOException("There are too many folders inside each other.");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in WebFolder.List(url, cancel).OrderByDescending(e => e.IsDirectory))
            {
                cancel.ThrowIfCancellationRequested();
                var name = WebDownload.SafeName(e.Name);
                if (!e.IsDirectory)
                {
                    if (parts.Count >= MaxFiles) throw new IOException($"There are more than {MaxFiles:N0} files. Choose fewer folders.");
                    parts.Add(new(e.Url, to, name, e.Size));
                    continue;
                }
                var unique = name; // Movies and movies are two folders there
                for (int i = 2; !names.Add(unique); i++) unique = $"{name} ({i})";
                folders.Add(Path.Combine(to, unique));
                Collect(e.Url, folders[^1], depth + 1);
            }
        }
    }

    /// <summary>Removes what is incomplete, and its folders while there is nothing in them. Files that are complete stay.</summary>
    internal void Forget()
    {
        if (State == DownloadState.Completed) return;
        _partial.Delete();
        Interlocked.Exchange(ref _done, _finished);
        if (FilesDone > 0 || _made.Count == 0) return;
        foreach (var f in _made.AsEnumerable().Reverse()) try { Directory.Delete(f); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // not empty: the user's
        lock (_data) { _made.Clear(); (_left, Target) = (null, null); }
    }
}

/// <summary>All downloads of this window, in the order they were asked for. At most <see cref="Most"/> receive data at the same time; a
/// paused, finished or failed one makes room for the next. With a <see cref="DownloadStore"/> they go on at the next start.</summary>
internal sealed class DownloadManager
{
    internal const int Most = 4;
    private readonly object _gate = new();
    private readonly List<DownloadJob> _jobs = new();
    private int _active;
    private bool _closed;

    /// <summary>A row came, went or changed its state. Raised on any thread, outside the lock.</summary>
    internal event Action? Changed;
    /// <summary>A download is complete, failed or was cancelled.</summary>
    internal event Action<DownloadJob>? Ended;

    /// <summary>Tests: the most that were ever active at once.</summary>
    internal int MostActive { get; private set; }
    internal int Active { get { lock (_gate) return _active; } }
    internal List<DownloadJob> Jobs { get { lock (_gate) return _jobs.ToList(); } }
    internal int Unfinished { get { lock (_gate) return _jobs.Count(j => !j.IsFinished); } }
    /// <summary>Running or waiting for a place; not the paused ones.</summary>
    internal int Working { get { lock (_gate) return _jobs.Count(j => j.IsActive || j.State == DownloadState.Queued); } }

    private DownloadStore? _store;
    private Timer? _saving;
    private int _dirty;

    /// <summary>From now on unfinished downloads are kept on the disk; those a closed Fyltrix left go on. Returns how many.</summary>
    internal int Keep(DownloadStore store)
    {
        var left = store.TakeOver().ConvertAll(DownloadJob.From);
        lock (_gate)
        {
            _store = store;
            _jobs.InsertRange(0, left);
            StartNext();
        }
        _saving = new Timer(_ => { if (Interlocked.Exchange(ref _dirty, 0) == 1 || Active > 0) Save(); }, null, 2000, 2000);
        Save();
        Tell();
        return left.Count;
    }

    private readonly object _writing = new();
    private void Save()
    {
        lock (_writing)
        {
            List<SavedDownload> open;
            lock (_gate) open = _jobs.Where(j => !j.IsFinished || j.State == DownloadState.Failed).Select(j => j.Save()).ToList();
            _store?.Save(open);
        }
    }

    private void Tell() { Interlocked.Exchange(ref _dirty, 1); Changed?.Invoke(); }

    /// <summary>Puts them at the end of the queue. The same thing into the same folder isn't downloaded twice at once. Returns how many
    /// are new.</summary>
    internal int Add(IEnumerable<WebEntry> entries, string folder, Func<WebEntry, bool>? replace = null, Func<WebEntry, WebSession?>? session = null)
    {
        int added = 0;
        lock (_gate)
        {
            if (_closed) return 0;
            foreach (var e in entries)
            {
                if (_jobs.Any(j => !j.IsFinished && j.Source.Url == e.Url && string.Equals(j.Folder, folder, StringComparison.OrdinalIgnoreCase))) continue;
                _jobs.Add(new DownloadJob(e, folder, replace?.Invoke(e) == true, session?.Invoke(e)));
                added++;
            }
            StartNext();
        }
        Tell();
        return added;
    }

    internal void Pause(DownloadJob job) => Change(job, () =>
    {
        if (job.State == DownloadState.Queued) job.State = DownloadState.Paused;
        else if (job.State is DownloadState.Connecting or DownloadState.Downloading) End(job, DownloadState.Paused);
    });

    /// <summary>Goes on, or tries again after it failed or was cancelled.</summary>
    internal void Resume(DownloadJob job) => Change(job, () =>
    {
        if (job.State == DownloadState.Pausing) { if (job.Then == DownloadState.Paused) job.Then = DownloadState.Queued; } // as soon as it has stopped
        else if (job.State is DownloadState.Paused or DownloadState.Failed or DownloadState.Cancelled) { job.State = DownloadState.Queued; job.Error = null; }
    });

    internal void Cancel(DownloadJob job) => Change(job, () => CancelNow(job));

    private void CancelNow(DownloadJob job)
    {
        if (job.IsActive) End(job, DownloadState.Cancelled);
        else if (job.State is DownloadState.Queued or DownloadState.Paused) { job.State = DownloadState.Cancelled; job.Forget(); }
    }

    /// <summary>Takes it off the list; one that isn't finished is cancelled. What is complete on the disk stays.</summary>
    internal void Remove(DownloadJob job) => Change(job, () => RemoveNow(job));

    private void RemoveNow(DownloadJob job)
    {
        CancelNow(job);
        job.Removed = true;
        _jobs.Remove(job);
        if (!job.IsActive) job.Forget();
    }

    internal void ClearFinished() => Change(null, () => { foreach (var j in _jobs.Where(j => j.State is DownloadState.Completed or DownloadState.Cancelled).ToList()) RemoveNow(j); });
    internal void PauseAll() { foreach (var j in Jobs.AsEnumerable().Reverse()) Pause(j); } // the waiting ones first, so that none starts meanwhile
    internal void ResumeAll() { foreach (var j in Jobs.Where(j => j.State is DownloadState.Paused or DownloadState.Pausing)) Resume(j); }

    private void Change(DownloadJob? job, Action change)
    {
        lock (_gate)
        {
            if (_closed || job != null && !_jobs.Contains(job)) return;
            change();
            StartNext();
        }
        Tell();
    }

    private static void End(DownloadJob job, DownloadState then)
    {
        job.Then = then;
        job.State = DownloadState.Pausing;
        job.Stop!.Cancel();
    }

    /// <summary>Under the lock, so there can't be a fifth.</summary>
    private void StartNext()
    {
        while (!_closed && _active < Most && _jobs.Find(j => j.State == DownloadState.Queued) is { } next)
        {
            _active++;
            MostActive = Math.Max(MostActive, _active);
            next.State = DownloadState.Connecting;
            next.Then = DownloadState.Completed;
            next.Stop = new CancellationTokenSource();
            new Thread(() => Work(next, next.Stop)) { IsBackground = true, Name = "Download" }.Start();
        }
    }

    private void Work(DownloadJob job, CancellationTokenSource stop)
    {
        string? error = null;
        bool complete = false;
        try
        {
            job.Run(stop.Token, () =>
            {
                if (job.State != DownloadState.Connecting) return;
                lock (_gate) { if (job.State != DownloadState.Connecting) return; job.State = DownloadState.Downloading; }
                Tell();
            });
            complete = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception) when (stop.IsCancellationRequested) { } // whatever it was, the user has decided
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { error = ex.Message; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Diagnostics.Log("Download", ex); error = ex.Message; }
        lock (_gate)
        {
            _active--;
            // finished before the wish to stop came through; a failure doesn't matter to someone who has given up
            job.State = complete ? DownloadState.Completed : job.Then == DownloadState.Completed ? DownloadState.Failed : job.Then;
            job.Error = job.State == DownloadState.Failed ? error : null;
            if (job.Removed || job.State == DownloadState.Cancelled || _closed && !complete && _store == null) job.Forget();
            job.Stop = null;
            StartNext();
            Monitor.PulseAll(_gate);
        }
        stop.Dispose();
        Tell();
        if (job.IsFinished) Ended?.Invoke(job);
    }

    /// <summary>The window closes: stops everything. What is incomplete is kept for the next start, or removed when nothing keeps it.</summary>
    internal void Close()
    {
        lock (_gate)
        {
            _closed = true;
            foreach (var j in _jobs) if (j.IsActive) End(j, _store == null ? DownloadState.Cancelled : j.State == DownloadState.Pausing ? j.Then : DownloadState.Queued); else if (_store == null && j.State != DownloadState.Completed) j.Forget();
            for (long until = Environment.TickCount64 + 2000; _active > 0 && until > Environment.TickCount64;) Monitor.Wait(_gate, 100);
        }
        _saving?.Dispose();
        Save();
    }
}
