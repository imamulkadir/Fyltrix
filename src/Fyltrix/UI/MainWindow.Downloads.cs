using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Web;

namespace Fyltrix.UI;

/// <summary>The window's downloads: the Downloads tab, and the toolbar button that shows how far they are.</summary>
public sealed partial class MainWindow
{
    internal DownloadManager Downloads { get; } = new();
    internal DownloadsPage? DownloadsTab => _tabs.Select(t => t.Content).OfType<DownloadsPage>().FirstOrDefault();

    private Button? _btnDownloads, _btnDownload;

    /// <summary>In a web folder the toolbar has Download, usable as soon as something is selected. Nowhere else.</summary>
    private void ShowDownloadButton(FolderView? view, bool selected)
    {
        if (_btnDownload is not { } button) return;
        var shown = view is { IsWeb: true } && !Settings.HiddenToolbarButtons.Contains("download", StringComparer.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
        if (button.Visibility != shown) button.Visibility = shown;
        button.IsEnabled = selected;
    }
    private readonly ProgressBar _downloadBar = new() { Width = 44, Height = 4, Maximum = 1, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly DispatcherTimer _downloadTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
    private int _downloadsChanged;
    /// <summary>What was asked for a moment ago is selected when it arrives; later the user has gone on to something else.</summary>
    private readonly Dictionary<string, List<string>> _justArrived = new(StringComparer.OrdinalIgnoreCase);

    private void StartDownloads()
    {
        _downloadTimer.Tick += (_, _) => { ShowDownloads(); if (Downloads.Active == 0) _downloadTimer.Stop(); };
        Downloads.Changed += () =>
        {
            if (Interlocked.Exchange(ref _downloadsChanged, 1) == 1) return; // one update for many changes
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _downloadsChanged = 0; if (_windowClosed) return; ShowDownloads(); OnBackgroundWorkChanged(); if (Downloads.Active > 0) _downloadTimer.Start(); });
        };
        Downloads.Ended += job => Dispatcher.BeginInvoke(() => { if (!_windowClosed) DownloadEnded(job); });
        ShowDownloads();
    }

    private void ShowDownloads()
    {
        DownloadsTab?.Follow();
        if (_btnDownloads is not { } button) return;
        var jobs = Downloads.Jobs;
        bool shown = !Settings.HiddenToolbarButtons.Contains("downloads", StringComparer.OrdinalIgnoreCase);
        if (shown != (button.Visibility == Visibility.Visible)) button.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        var open = jobs.Where(j => !j.IsFinished).ToList();
        int active = open.Count(j => j.IsActive), waiting = open.Count(j => j.State == DownloadState.Queued), paused = open.Count - active - waiting, failed = jobs.Count(j => j.State == DownloadState.Failed);
        long total = open.All(j => j.Total >= 0) ? open.Sum(j => Math.Max(j.Total, j.Done)) : -1; // no number that isn't true
        _downloadBar.Visibility = open.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _downloadBar.IsIndeterminate = active > 0 && total < 0;
        _downloadBar.Value = total > 0 ? (double)open.Sum(j => j.Done) / total : 0;
        var text = jobs.Count == 0 ? "Download manager" : open.Count == 0 ? failed > 0 ? $"Downloads: {failed} failed" : "Downloads: all finished"
            : "Downloads: " + string.Join(", ", new[] { (active, "running"), (waiting, "in queue"), (paused, "paused"), (failed, "failed") }.Where(p => p.Item1 > 0).Select(p => p.Item2 == "in queue" ? $"in queue {p.Item1}" : $"{p.Item1} {p.Item2}")) + (total > 0 ? $", {_downloadBar.Value:P0}" : "");
        if (!Equals(button.ToolTip, text)) { button.ToolTip = text; System.Windows.Automation.AutomationProperties.SetName(button, text); }
        if (button.Content is StackPanel { Children: [TextBlock icon, ..] }) icon.Foreground = Theme.Brush(failed > 0 ? "Danger" : open.Count > 0 ? "Accent" : "Fg1");
    }

    internal DownloadsPage OpenDownloads()
    {
        if (DownloadsTab is not { } page)
        {
            page = new DownloadsPage(Downloads, job => { if (job.Target != null) ShowDownloaded(job.Target); }, job => OpenDownloaded(job), DeleteDownloaded);
            var tab = NewTab(page);
            page.Closed += () => RemoveTab(tab);
        }
        ActivateTab(_tabs.First(t => t.Content == page));
        return page;
    }

    private void ShowDownloaded(string path)
    {
        if (!FileOps.Exists(path)) { SetStatus($"'{Path.GetFileName(path)}' is no longer there."); return; }
        if (FolderTab() is not { } view) return;
        view.Navigate(Path.GetDirectoryName(path)!, select: path);
        view.FocusList();
    }

    internal Func<int, bool>? ConfirmDeleteDownloadsForTest { get; set; }

    /// <summary>Takes the downloads off the list and puts their files into the Recycle Bin. Always asked before.</summary>
    private async void DeleteDownloaded(IReadOnlyList<DownloadJob> jobs)
    {
        var there = jobs.Where(j => j.State == DownloadState.Completed && j.Target != null && FileOps.Exists(j.Target)).ToList();
        if (there.Count > 0)
        {
            var what = there.Count == 1 ? $"'{Path.GetFileName(there[0].Target)}'" : $"{there.Count} downloaded items";
            if (!(ConfirmDeleteDownloadsForTest?.Invoke(there.Count) ?? Dialogs.Confirm(this, "Delete", $"Move {what} to the Recycle Bin?" + (jobs.Count > there.Count ? "\n\nThe other selected downloads are cancelled and taken off the list." : "")))) return;
        }
        foreach (var j in jobs.Except(there)) Downloads.Remove(j); // unfinished: what has arrived goes, too
        if (there.Count == 0) return;
        ReleasePreviews(there.Select(j => j.Target!));
        _activeTransfers++;
        try { await Task.Run(() => { foreach (var j in there) WebDownload.Discard(j.Target!); }); }
        finally { _activeTransfers--; }
        var left = there.Where(j => FileOps.Exists(j.Target!)).ToList();
        foreach (var j in there.Except(left)) Downloads.Remove(j);
        RefreshFolders(there.Select(j => j.Folder).Distinct().ToArray());
        SetStatus(left.Count == 0 ? $"Moved {there.Count} item{(there.Count == 1 ? "" : "s")} to the Recycle Bin." : $"{left.Count} item{(left.Count == 1 ? "" : "s")} couldn't be deleted.");
    }

    private void OpenDownloaded(DownloadJob job)
    {
        if (job.Target is not { } path || !FileOps.Exists(path)) { ShowDownloaded(job.Target ?? job.Source.Name); return; }
        if (job.Source.IsDirectory && FolderTab() is { } view) { view.Navigate(path); view.FocusList(); }
        else if (OpenWebCopyForTest is { } test) test(path);
        else Shell.Open(path);
    }

    private string? _downloadedTo;
    internal static string DownloadStoreFolder { get; } = Path.Combine(Launcher.DataFolders.Local, "Downloads");

    /// <summary>For a normal start: takes over what the last Fyltrix left unfinished.</summary>
    internal void KeepDownloads(DownloadStore? store = null)
    {
        int left = Downloads.Keep(store ?? new DownloadStore(DownloadStoreFolder, Environment.ProcessId, DownloadStore.FyltrixRuns));
        if (left > 0) SetStatus($"{(left == 1 ? "A download goes" : $"{left} downloads go")} on from last time. See the download manager.");
    }

    /// <summary>The toolbar's Download: the folder is asked for once, whatever is selected.</summary>
    private void DownloadSelection()
    {
        if (View is not { IsWeb: true } view || view.SelectedItems is not { Count: > 0 } sel) return;
        DownloadTo(sel);
    }

    private void DownloadTo(IList<FileItem> sel) => DownloadTo(Entries(sel));
    private static List<WebEntry> Entries(IEnumerable<FileItem> items) => items.Select(i => new WebEntry(i.FullPath, i.Name, i.IsDirectory, i.Size, i.Modified)).ToList();

    /// <summary>Every Download asks where to, once for all that is selected. It suggests the folder chosen last.</summary>
    private void DownloadTo(IReadOnlyList<WebEntry> sel) { if (PickDownloadFolder(sel) is { } folder) StartDownload(sel, folder); }

    private string? PickDownloadFolder(IReadOnlyList<WebEntry> sel)
    {
        string? folder;
        if (PickDownloadFolderForTest is { } test) folder = test();
        else
        {
            var start = _downloadedTo ?? AppSettings.DownloadsFolder;
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = sel.Count == 1 ? $"Download '{sel[0].Name}' to" : $"Download {sel.Count} items to", InitialDirectory = Directory.Exists(start) ? start : "" };
            folder = dialog.ShowDialog(this) == true ? dialog.FolderName : null;
        }
        if (folder != null) _downloadedTo = folder;
        return folder;
    }

    /// <summary>False when it was called off, or there is nothing to do.</summary>
    private bool StartDownload(IReadOnlyList<WebEntry> items, string folder, Dictionary<WebEntry, WebSession?>? sessions = null)
    {
        if (!Directory.Exists(folder)) { SetStatus($"The folder '{folder}' isn't there."); return false; }
        if (ResolveNames(items, folder) is not { } wanted) { SetStatus("Download cancelled."); return false; }
        int added = Downloads.Add(wanted.Keys, folder, e => wanted[e], e => sessions?.GetValueOrDefault(e));
        SetStatus(wanted.Count == 0 ? "Nothing to download." : added == 0 ? "This is being downloaded already." : $"Downloading {(added == 1 ? $"'{wanted.Keys.First().Name}'" : $"{added} items")} to '{FolderView.NameOf(folder)}'.");
        return wanted.Count > 0;
    }

    /// <summary>Asks about names that are there already, before anything starts. The result says for each whether it replaces the old
    /// file; null when cancelled. A folder is never replaced.</summary>
    private Dictionary<WebEntry, bool>? ResolveNames(IReadOnlyList<WebEntry> items, string folder)
    {
        var wanted = new Dictionary<WebEntry, bool>();
        ConflictChoice? forFiles = null, forFolders = null; // "do this for all"
        foreach (var e in items)
        {
            var target = Path.Combine(folder, WebDownload.SafeName(e.Name));
            if (!FileOps.Exists(target)) { wanted[e] = false; continue; }
            bool canReplace = !e.IsDirectory && !Directory.Exists(target);
            if ((canReplace ? forFiles : forFolders) is not { } choice)
            {
                (choice, bool all) = ConflictForTest?.Invoke(target) ?? ConflictDialog.Ask(this, target, canReplace);
                if (all)
                {
                    if (canReplace) forFiles = choice;
                    if (choice != ConflictChoice.Replace) { forFolders = choice; forFiles ??= choice; }
                }
            }
            if (choice == ConflictChoice.Cancel) return null;
            if (choice != ConflictChoice.Skip) wanted[e] = choice == ConflictChoice.Replace && canReplace;
        }
        return wanted;
    }

    private void DownloadEnded(DownloadJob job)
    {
        if (job.State == DownloadState.Failed) { SetStatus($"'{job.Source.Name}' couldn't be downloaded. See the download manager."); RefreshFolders(new[] { job.Folder }); return; }
        if (job.State != DownloadState.Completed || job.Target == null) return;
        RequestDriveRefresh();
        if (Downloads.Unfinished == 0) SetStatus($"Downloaded '{job.Source.Name}' to '{FolderView.NameOf(job.Folder)}'.");
        RefreshFolders(new[] { job.Folder });
        if (DateTime.UtcNow - job.Added > TimeSpan.FromSeconds(3)) return;
        if (!_justArrived.TryGetValue(job.Folder, out var arrived))
        {
            _justArrived[job.Folder] = arrived = new();
            var forget = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            forget.Tick += (_, _) => { forget.Stop(); _justArrived.Remove(job.Folder); };
            forget.Start();
        }
        arrived.Add(job.Target);
        foreach (var (_, view) in ShownBars)
            if (view.CanModify && AppSettings.SameFolder(view.CurrentPath, job.Folder)) _ = view.Refresh(arrived);
    }
}
