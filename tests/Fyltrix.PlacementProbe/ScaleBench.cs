using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Archives;
using Fyltrix.UI;

namespace Fyltrix.PlacementProbe;

/// <summary>
/// Opt-in scaling baseline (roadmap Stage 0): folders of 1K/10K/100K files, UI-thread latency, sorting, selection, scrolling,
/// search and file operations. Real MainWindow, DWM-cloaked and never activated; own settings; preview off. Everything is
/// generated below the given roots (which must be new or made by this tool). Never uses the Recycle Bin or shows shell UI.
///   Fyltrix.PlacementProbe scale-data &lt;root&gt; &lt;result.json&gt;
///   Fyltrix.PlacementProbe scale-list &lt;root&gt; &lt;result.json&gt; &lt;1000|10000|100000&gt;
///   Fyltrix.PlacementProbe scale-pause &lt;root&gt; &lt;result.json&gt; &lt;1000|10000|100000&gt;
///   Fyltrix.PlacementProbe scale-index &lt;root&gt; &lt;result.json&gt; &lt;own | folder&gt;...   (reads names only; the result holds counts and times)
///   Fyltrix.PlacementProbe scale-search &lt;root&gt; &lt;result.json&gt;
///   Fyltrix.PlacementProbe scale-ops &lt;root&gt; &lt;result.json&gt; [root on another drive]
/// </summary>
internal static class ScaleBench
{
    private const string Marker = "fyltrix-scale-bench";
    private static readonly int[] Sizes = { 1_000, 10_000, 100_000 };
    private static readonly Dictionary<string, object> R = new();
    private static string _trace = "";
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>Written as it goes, so a run that is stopped still shows how far it got.</summary>
    private static void Step(string name) => File.AppendAllText(_trace, $"{Clock.Elapsed.TotalSeconds,7:0.0}s {name}{Environment.NewLine}");

    internal static int Run(string[] args)
    {
        string output = args[2];
        _trace = output + ".steps";
        File.WriteAllText(_trace, "");
        try
        {
            string root = Own(args[1]);
            AppSettings.Folder = Path.Combine(root, "settings-" + Environment.ProcessId);
            Core.Media.ThumbnailService.DiskCacheFolder = Path.Combine(root, "thumbs");
            Preview.PreviewPane.WebDataFolder = Path.Combine(root, "webview2");
            R["mode"] = args[0]; R["utc"] = DateTime.UtcNow.ToString("o");
            switch (args[0])
            {
                case "scale-data": MakeData(root); break;
                case "scale-list": List(root, int.Parse(args[3])); break;
                case "scale-pause": Pause(root, int.Parse(args[3])); break;
                case "scale-index": Index(root, args.Skip(3).ToArray()); break;
                case "scale-search": Search(root); break;
                case "scale-ops": Ops(root, args.Length > 3 ? Own(args[3]) : null); break;
                default: throw new ArgumentException(args[0]);
            }
        }
        catch (Exception ex) { R["error"] = ex.ToString(); }
        File.WriteAllText(output, JsonSerializer.Serialize(R, new JsonSerializerOptions { WriteIndented = true }));
        return R.ContainsKey("error") ? 1 : 0;
    }

    /// <summary>Refuses any folder that has content this tool did not make.</summary>
    private static string Own(string root)
    {
        root = Path.GetFullPath(root);
        string marker = Path.Combine(root, Marker);
        if (Directory.Exists(root) && !File.Exists(marker) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new InvalidOperationException("Not a benchmark folder: " + root);
        Directory.CreateDirectory(root);
        File.WriteAllText(marker, "generated data; safe to delete");
        return new DirectoryInfo(root).FullName;
    }

    private static string Flat(string root, int n) => Path.Combine(root, "flat", "files-" + n);

    private static void MakeData(string root)
    {
        string[] ext = { "txt", "log", "csv", "json", "md", "cs", "dat", "xml" };
        foreach (int n in Sizes)
        {
            var dir = Flat(root, n);
            if (File.Exists(dir + ".ready")) continue;
            Directory.CreateDirectory(dir);
            var watch = Stopwatch.StartNew();
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            {
                // names, sizes and dates in different orders, so each sort does real work
                var p = Path.Combine(dir, $"item {(long)i * 7919 % n} part{i % 97}.{ext[i % ext.Length]}");
                File.WriteAllBytes(p, new byte[i * 31 % 600]);
                File.SetLastWriteTimeUtc(p, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes((long)i * 104729 % 400_000));
            });
            File.WriteAllText(dir + ".ready", "ok");
            R["created" + n] = Math.Round(watch.Elapsed.TotalSeconds, 1);
        }
    }

    // ------------------------------------------------------------------ listing, sorting, selecting, scrolling

    private static void List(string root, int n)
    {
        string dir = Flat(root, n), small = Path.Combine(root, "small");
        Directory.CreateDirectory(small);
        if (!File.Exists(Path.Combine(small, "a.txt"))) File.WriteAllText(Path.Combine(small, "a.txt"), "a");
        int reps = n >= 100_000 ? 3 : 8;

        // where the time goes, outside the UI
        var w1 = Stopwatch.StartNew();
        Step("phases");
        int count = new DirectoryInfo(dir).EnumerateFileSystemInfos().Count();
        R["phaseEnumerateMs"] = Ms(w1); w1.Restart();
        var items = new DirectoryInfo(dir).EnumerateFileSystemInfos().Select(FileItem.FromInfo).ToList();
        R["phaseEnumerateAndItemsMs"] = Ms(w1); w1.Restart();
        foreach (var i in items) i.LoadShellInfo();
        R["phaseShellInfoMs"] = Ms(w1); w1.Restart();
        items.Sort((a, b) => Native.StrCmpLogicalW(a.Name, b.Name));
        R["phaseNameSortMs"] = Ms(w1);
        w1.Restart(); // what every selection change does for each selected file (MainWindow.Availability)
        bool readable = items.All(i => File.Exists(i.FullPath) && FileAccessPolicy.Readable(i.FullPath));
        R["phaseAccessCheckMs"] = Ms(w1);
        if (!readable) throw new InvalidDataException("A fixture is not readable.");
        items.Clear();
        if (count != n) throw new InvalidDataException($"Expected {n} files, found {count}.");

        Step("open");
        var w = Open(small);
        var view = w.View!;
        R["memoryBefore"] = Mem();
        var times = new List<double>();
        using (var lag = new Lag(w.Dispatcher))
        {
            for (int i = 0; i < reps; i++) { Step("navigate " + i); Navigate(w, small); times.Add(Navigate(w, dir)); }
            R["navigateUiLag"] = lag.Stop();
        }
        R["navigateMs"] = Stats(times);
        if (view.Items.Count != n) throw new InvalidDataException("Listing is incomplete.");
        Pump(500);
        R["memoryListed"] = Mem();

        Step("sort");
        foreach (var col in new[] { SortColumn.Modified, SortColumn.Size, SortColumn.Type, SortColumn.Name })
            {
            bool sorted = false; // a large folder is sorted beside the window
            EventHandler h = (_, _) => sorted = true;
            view.ItemsLoaded += h;
            R["sort" + col + "Ms"] = Blocked(w, () => { view.SortBy(col, true); WaitUntil(() => sorted, 60_000); });
            view.ItemsLoaded -= h;
        }
        Step("filter");
        R["filterMs"] = Blocked(w, () => view.SetFilter("part42"));
        R["filterClearMs"] = Blocked(w, () => view.SetFilter(""));

        Step("scroll details");
        R["scrollDetailsPageMs"] = Scroll(w, view, 100);
        Step("switch to tiles");
        w.SetView(96);
        Pump(500);
        Step("scroll tiles");
        R["scrollTilesPageMs"] = Scroll(w, view, 100);
        Step("switch to details");
        w.SetView(0);
        Pump(500);
        R["memoryAfterScroll"] = Mem();
        Step("select all");
        R["selectAllMs"] = Blocked(w, () => view.List.SelectAll());
        R["selectAllCount"] = view.SelectedItems.Count;
        Step("select all again");
        view.List.UnselectAll();
        R["selectAllAgainMs"] = Blocked(w, () => view.List.SelectAll());
        Step("menu");
        R["contextMenuForAllMs"] = Blocked(w, () => w.BuildContextMenu(view, view.SelectedItems));
        if (n <= 10_000)
        {
            Step("refresh with all selected");
            var watch = Stopwatch.StartNew();
            var refresh = view.Refresh();
            WaitUntil(() => refresh.IsCompleted, 60_000);
            R["refreshAllSelectedMs"] = Ms(watch);
            Step("refresh with half selected");
            var half = view.Items.Where((_, i) => i % 2 == 0).Select(i => i.FullPath).ToList();
            R["selectHalfMs"] = Blocked(w, () => view.SelectPaths(half));
            watch.Restart();
            refresh = view.Refresh();
            WaitUntil(() => refresh.IsCompleted, 60_000);
            R["refreshHalfSelectedMs"] = Ms(watch);
            if (view.SelectedItems.Count != half.Count) throw new InvalidDataException("Selection was not restored.");
        }
        Step("select none");
        R["selectNoneMs"] = Blocked(w, () => view.List.UnselectAll());
        Step("close");
        w.Close();
        Step("done");
    }

    /// <summary>How long the window doesn't answer while a folder opens, is read again, sorted, grouped and filtered (roadmap Stage 4B).
    /// "total" is until the rows are on screen, "wait" the longest an input would have waited meanwhile.</summary>
    private static void Pause(string root, int n)
    {
        string dir = Flat(root, n), small = Path.Combine(root, "small");
        Directory.CreateDirectory(small);
        if (!File.Exists(Path.Combine(small, "a.txt"))) File.WriteAllText(Path.Combine(small, "a.txt"), "a");
        var w = Open(small);
        var view = w.View!;
        bool grouped = false;
        view.GroupByDateFor = _ => grouped;
        var results = new Dictionary<string, (List<double> Total, List<double> Wait)>();
        void Time(string name, Action action, bool lists = true)
        {
            Step(name);
            if (!results.TryGetValue(name, out var r)) results[name] = r = (new(), new());
            Pump(150);
            bool loaded = !lists;
            EventHandler h = (_, _) => loaded = true;
            view.ItemsLoaded += h;
            using var lag = new Lag(w.Dispatcher);
            Pump(50);
            var watch = Stopwatch.StartNew();
            action();
            WaitUntil(() => loaded, 120_000);
            w.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            r.Total.Add(watch.Elapsed.TotalMilliseconds);
            Pump(100);
            view.ItemsLoaded -= h;
            r.Wait.Add(lag.Longest());
        }
        for (int i = 0; i < 5; i++)
        {
            Navigate(w, small);
            Time("open", () => view.Navigate(dir));
            if (view.Items.Count != n) throw new InvalidDataException("Listing is incomplete.");
            Time("refresh", () => _ = view.Refresh());
            foreach (var col in new[] { SortColumn.Modified, SortColumn.Size, SortColumn.Type, SortColumn.Name })
                Time("sort" + col, () => view.SortBy(col, true));
            Time("filter", () => view.SetFilter("part42"), lists: false);
            Time("filterClear", () => view.SetFilter(""), lists: false);
            grouped = true;
            Time("group", view.RefreshGrouping);
            grouped = false;
            Time("ungroup", view.RefreshGrouping);
            Time("leave", () => view.Navigate(small));
        }
        foreach (var (name, (total, wait)) in results) R[name] = new { totalMs = Stats(total), waitMs = Stats(wait) };
        w.Close();
    }

    /// <summary>One page at a time: from the scroll call until layout and render work for it has been done on the UI thread.</summary>
    private static object Scroll(MainWindow w, FolderView view, int pages)
    {
        var scroller = VisualTree.FindDescendant<ScrollViewer>(view.List)!;
        scroller.ScrollToTop();
        Pump(300);
        var ms = new List<double>();
        for (int i = 0; i < pages; i++)
        {
            ms.Add(Blocked(w, scroller.PageDown));
            Pump(1);
        }
        return Stats(ms);
    }

    // ------------------------------------------------------------------ the index of names

    private static void Index(string root, string[] folders)
    {
        folders = folders.SelectMany(f => f == "own" ? AppSettings.SearchIndexFolders([], [], []) : [f]).ToList().ToArray();
        string file = Path.Combine(root, "index-" + Environment.ProcessId, "names.bin");
        static EnumerationOptions Rules() => new() { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchType = MatchType.Win32, MatchCasing = MatchCasing.CaseInsensitive, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
        R["memoryBefore"] = Mem();
        var watch = Stopwatch.StartNew();
        using (var index = new Core.Search.NameIndex(file))
        {
            index.Use(folders, hidden: false);
            while (!index.IsCurrent) Thread.Sleep(2);
            R["readMs"] = Ms(watch); R["memoryAfter"] = Mem();
            var state = index.Status(); R["names"] = state.Names; R["folders"] = state.Folders; R["leftOut"] = state.Left.Select(l => l.Reason).ToArray();
            Thread.Sleep(300);
            foreach (var query in new[] { "report", "invoice", "e", "no such name at all", "*.pdf", "*.dll", "setup" })
            {
                var pattern = query.Contains('*') ? query : "*" + query + "*";
                List<double> disk = new(), first = new(), all = new(); int found = 0; bool complete = true;
                for (int i = 0; i < 5; i++)
                {
                    watch.Restart();
                    var a = folders.Where(Directory.Exists).SelectMany(f => new DirectoryInfo(f).EnumerateFileSystemInfos(pattern, Rules())).Select(x => x.FullName).ToHashSet();
                    disk.Add(watch.Elapsed.TotalMilliseconds);
                    var b = new HashSet<string>(); double? hit = null; watch.Restart();
                    foreach (var f in folders.Where(Directory.Exists))
                        foreach (var x in Core.Search.NameSearch.Find(f, pattern, Rules(), false, index, default)) { hit ??= watch.Elapsed.TotalMilliseconds; b.Add(x.FullName); }
                    all.Add(watch.Elapsed.TotalMilliseconds); if (hit is { } h) first.Add(h);
                    if (!a.SetEquals(b)) throw new InvalidDataException($"Different results: {a.Count} and {b.Count}.");
                    found = b.Count; complete &= folders.Where(Directory.Exists).All(f => index.Find(f, pattern, false, false)?.Complete == true);
                }
                R["search " + query] = new { found, complete, diskMs = Stats(disk), indexMs = Stats(all), firstMs = first.Count > 0 ? Stats(first) : null };
            }
        }
        R["fileKB"] = new FileInfo(file).Length >> 10;
        watch.Restart();
        using (var again = new Core.Search.NameIndex(file))
        {
            again.Use(folders, false);
            while (again.Status().Names == 0) Thread.Sleep(1);
            R["loadMs"] = Ms(watch);
            while (!again.IsCurrent) Thread.Sleep(2);
            R["readAgainMs"] = Ms(watch);
        }
        Directory.Delete(Path.GetDirectoryName(file)!, true);
    }

    // ------------------------------------------------------------------ search

    private static void Search(string root)
    {
        string flat = Path.Combine(root, "flat");
        var w = Open(flat);
        var view = w.View!;
        foreach (var (name, query, expected) in new[] { ("few", "part42.xml", -1), ("many", "part4", -1), ("none", "no-such-name", 0) })
        {
            var first = new List<double>(); var final = new List<double>(); int found = 0;
            for (int i = 0; i < 3; i++)
            {
                double? hit = null;
                var watch = Stopwatch.StartNew();
                EventHandler h = (_, _) => { if (hit == null && view.Items.Count > 0) hit = watch.Elapsed.TotalMilliseconds; };
                view.ItemsLoaded += h;
                view.StartSearch(query);
                WaitUntil(() => !view.IsSearching && view.IsSearchResults, 60_000);
                final.Add(watch.Elapsed.TotalMilliseconds);
                view.ItemsLoaded -= h;
                if (hit is { } t) first.Add(t);
                found = view.Items.Count;
                view.EndSearch();
                Pump(300);
            }
            int actual = Directory.EnumerateFiles(flat, "*" + query + "*", SearchOption.AllDirectories).Count();
            if (found != actual || expected >= 0 && found != expected) throw new InvalidDataException($"{query}: {found} results, {actual} on disk.");
            R[name] = new { query, found, firstResultMs = first.Count > 0 ? Stats(first) : null, finalMs = Stats(final) };
        }
        w.Close();
    }

    // ------------------------------------------------------------------ file operations and extraction

    private static void Ops(string root, string? other)
    {
        var src = Path.Combine(root, "ops-src");
        var many = Path.Combine(src, "many"); var large = Path.Combine(src, "large.bin");
        if (!File.Exists(large))
        {
            Directory.CreateDirectory(many);
            var random = new Random(1);
            var small = new byte[4096];
            for (int i = 0; i < 1000; i++) { random.NextBytes(small); File.WriteAllBytes(Path.Combine(many, $"f{i:0000}.bin"), small); }
            var block = new byte[1 << 20];
            using var f = File.Create(large);
            for (int i = 0; i < 256; i++) { random.NextBytes(block); f.Write(block); }
        }
        var w = Open(Flat(root, 1000));
        foreach (var (label, target) in new[] { ("sameDrive", root), ("otherDrive", other) })
        {
            if (target == null) continue;
            var copySmall = new List<double>(); var copyLarge = new List<double>(); var move = new List<double>(); var delete = new List<double>();
            for (int i = 0; i < 3; i++)
            {
                string a = Path.Combine(target, "ops-a"), b = Path.Combine(target, "ops-b");
                Directory.CreateDirectory(a); Directory.CreateDirectory(b);
                copySmall.Add(Shell(Native.FO_COPY, many, Path.Combine(a, "many")));
                copyLarge.Add(Shell(Native.FO_COPY, large, Path.Combine(a, "large.bin")));
                move.Add(Shell(Native.FO_MOVE, Path.Combine(a, "many"), Path.Combine(b, "many")));
                if (Directory.GetFiles(Path.Combine(b, "many")).Length != 1000 || new FileInfo(Path.Combine(a, "large.bin")).Length != 256L << 20)
                    throw new InvalidDataException("Copy or move is incomplete.");
                delete.Add(Shell(Native.FO_DELETE, Path.Combine(b, "many"), null));
                Directory.Delete(a, true); Directory.Delete(b, true);
            }
            R[label] = new { copy1000x4KBMs = Stats(copySmall), copy256MBMs = Stats(copyLarge), moveFolderWithinDriveMs = Stats(move), deletePermanently1000Ms = Stats(delete) };
        }

        // the UI thread while a copy runs on Fyltrix's own background shell thread
        string busy = Path.Combine(root, "ops-busy");
        Directory.CreateDirectory(busy);
        using (var lag = new Lag(w.Dispatcher))
        {
            var navigate = new List<double>();
            var task = FileOps.RunOnShellThreadAsync(() => { for (int i = 0; i < 3; i++) Shell(Native.FO_COPY, many, Path.Combine(busy, "copy" + i)); return true; });
            while (!task.IsCompleted) { navigate.Add(Navigate(w, Path.Combine(root, "small"))); navigate.Add(Navigate(w, Flat(root, 1000))); }
            task.GetAwaiter().GetResult();
            R["duringCopy"] = new { uiLag = lag.Stop(), navigateMs = Stats(navigate) };
        }
        Directory.Delete(busy, true);

        var zip = Path.Combine(root, "ops.zip");
        if (File.Exists(zip)) File.Delete(zip);
        var watch = Stopwatch.StartNew();
        ArchiveService.Create(new[] { src }, zip, new CreateOptions());
        R["zipCreateMs"] = Ms(watch);
        var extract = new List<double>();
        for (int i = 0; i < 3; i++)
        {
            var to = Path.Combine(root, "ops-extract");
            Directory.CreateDirectory(to);
            watch.Restart();
            var result = ArchiveService.Extract(zip, to, new ExtractOptions());
            extract.Add(watch.Elapsed.TotalMilliseconds);
            if (result.Files != 1001 || result.Errors.Count > 0) throw new InvalidDataException("Extraction is incomplete.");
            Directory.Delete(to, true);
        }
        R["zipExtractMs"] = Stats(extract);
        w.Close();
    }

    /// <summary>The engine Fyltrix uses (SHFileOperation), but silent and never with the Recycle Bin.</summary>
    private static double Shell(uint func, string from, string? to)
    {
        var op = new Native.SHFILEOPSTRUCT
        {
            wFunc = func, pFrom = from + "\0", pTo = to == null ? null : to + "\0",
            fFlags = (ushort)(Native.FOF_SILENT | Native.FOF_NOCONFIRMATION | Native.FOF_NOCONFIRMMKDIR | Native.FOF_NOERRORUI),
        };
        var watch = Stopwatch.StartNew();
        int rc = Native.SHFileOperation(ref op);
        if (rc != 0 || op.fAnyOperationsAborted) throw new IOException($"SHFileOperation {func} failed: {rc}");
        return watch.Elapsed.TotalMilliseconds;
    }

    // ------------------------------------------------------------------ plumbing

    /// <summary>How long input would wait: posts to the UI thread at input priority every 10 ms and times each answer.</summary>
    private sealed class Lag : IDisposable
    {
        private readonly List<double> _ms = new();
        private readonly Thread _thread;
        private volatile bool _stop;
        internal Lag(Dispatcher ui)
        {
            _thread = new Thread(() =>
            {
                while (!_stop)
                {
                    var watch = Stopwatch.StartNew();
                    var op = ui.InvokeAsync(() => { }, DispatcherPriority.Input);
                    while (op.Status is DispatcherOperationStatus.Pending or DispatcherOperationStatus.Executing && !_stop) op.Wait(TimeSpan.FromMilliseconds(50));
                    if (!_stop || op.Status == DispatcherOperationStatus.Completed) lock (_ms) _ms.Add(watch.Elapsed.TotalMilliseconds);
                    Thread.Sleep(10);
                }
            }) { IsBackground = true };
            _thread.Start();
        }
        internal object Stop() { _stop = true; lock (_ms) return new { stats = Stats(_ms), over100ms = _ms.Count(m => m > 100) }; }
        internal double Longest() { _stop = true; lock (_ms) return _ms.Count > 0 ? _ms.Max() : 0; }
        public void Dispose() => _stop = true;
    }

    private static MainWindow Open(string folder)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Apply(app);
        var w = new MainWindow(new AppSettings { PreviewVisible = false, WindowWidth = 1400, WindowHeight = 850 }, folder) { ShowActivated = false, ShowInTaskbar = false };
        w.SourceInitialized += (_, _) => { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 13, ref on, 4); };
        w.Show();
        WaitUntil(() => w.View?.StartupListingReady == true, 60_000);
        Pump(2000);
        return w;
    }

    private static double Navigate(MainWindow w, string path)
    {
        var view = w.View!;
        bool loaded = false;
        EventHandler h = (_, _) => loaded = true;
        view.ItemsLoaded += h;
        var watch = Stopwatch.StartNew();
        view.Navigate(path);
        WaitUntil(() => loaded && view.CurrentPath == path, 120_000);
        w.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded); // the rows are laid out and rendered
        view.ItemsLoaded -= h;
        return watch.Elapsed.TotalMilliseconds;
    }

    /// <summary>UI-thread time of an action including the layout and render it causes.</summary>
    private static double Blocked(MainWindow w, Action action)
    {
        var watch = Stopwatch.StartNew();
        action();
        w.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        return Ms(watch);
    }

    private static double Ms(Stopwatch w) => Math.Round(w.Elapsed.TotalMilliseconds, 1);

    private static object Stats(List<double> values)
    {
        var s = values.OrderBy(x => x).ToList();
        double P(double q) => Math.Round(s[(int)Math.Min(s.Count - 1, Math.Ceiling(q * s.Count) - 1)], 1);
        return new { n = s.Count, min = Math.Round(s[0], 1), p50 = P(0.5), p95 = P(0.95), p99 = P(0.99), max = Math.Round(s[^1], 1) };
    }

    private static object Mem()
    {
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        using var me = Process.GetCurrentProcess();
        return new { workingSetMB = me.WorkingSet64 >> 20, privateMB = me.PrivateMemorySize64 >> 20, managedMB = GC.GetTotalMemory(false) >> 20, cpuMs = Math.Round(me.TotalProcessorTime.TotalMilliseconds) };
    }

    private static void WaitUntil(Func<bool> done, int timeoutMs)
    {
        var watch = Stopwatch.StartNew();
        while (!done()) { if (watch.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("scale bench step"); Pump(5); }
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
