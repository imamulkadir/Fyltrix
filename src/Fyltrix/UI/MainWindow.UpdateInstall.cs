using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Sharing;
using Fyltrix.Updates;

namespace Fyltrix.UI;

/// <summary>What the update button does next, and how far it is.</summary>
public sealed record UpdateStep(string Label, bool Enabled = true, bool Primary = false, bool Running = false, double? Progress = null);

/// <summary>A folder tab as it comes back after an update.</summary>
internal sealed record KeptTab(string Path, string? Second, bool Pinned);

/// <summary>What a running copy says about itself before an update closes it.</summary>
internal sealed record CopyState
{
    /// <summary>Why it can't be closed until somebody does something there; null when it can.</summary>
    public string? Problem { get; init; }
    /// <summary>Files are being worked on, or a question is open: it can be closed when that is done.</summary>
    public bool Busy { get; init; }
    public bool UnsavedSettings { get; init; }
    public int Shares { get; init; }
    /// <summary>Not a window that was opened for a single moved tab.</summary>
    public bool Regular { get; init; }
    public int Active { get; init; }
    public List<KeptTab> Tabs { get; init; } = new();
}

/// <summary>Install and restart, from one press of the button: waits for running file work, closes everything Fyltrix has open (tools, other
/// windows, automation), and brings all folder tabs back afterwards. It asks only what nobody else can decide: unsaved settings, and
/// whether active shares may end. Handing over to the updater is unchanged (MainWindow.Updates.cs).</summary>
public sealed partial class MainWindow
{
    private const string Postponed = "The update is ready. Nothing was installed.", AskQuestion = "update?", CloseSaving = "update-close save", CloseDiscarding = "update-close";
    private bool _installing, _installWaits, _automationPaused;
    private CancellationTokenSource? _installCancel;
    /// <summary>The tabs of windows that were closed for the update; not null while the update closes this one.</summary>
    private List<CopyState>? _closedForUpdate;
    private IDisposable? _copyLink;

    /// <summary>Tests: unsaved settings and active shares in; true to save, false to drop the changes, null to cancel.</summary>
    internal Func<(bool Unsaved, int Shares), bool?>? AskBeforeInstallForTest { get; set; }
    internal static TimeSpan InstallWait = TimeSpan.FromMilliseconds(500);
    internal static TimeSpan CopyCloseLimit = TimeSpan.FromSeconds(20);
    internal bool InstallWaits => _installWaits;

    // ------------------------------------------------------------------ the button

    internal UpdateStep UpdateStepNow()
    {
        var session = UpdatesSession;
        if (_installWaits) return new("Cancel", Running: true);
        if (_installing || session.CanInstall && UpdateWorkerRunning) return new("Installing…", Enabled: false, Running: true);
        if (session.Downloading) return new("Cancel", Running: true, Progress: session.Progress is { Total: > 0 } p ? 100.0 * p.Received / p.Total : null);
        if (session.Busy) return new("Cancel", Running: true);
        if (session.CanInstall) return new("Install and restart", Primary: true);
        if (session.CanDownload) return new($"Download {session.AvailableVersion}", Primary: true);
        if (session.AvailableVersion != null && session.LayoutRoot == null) return new("Open the download page", Primary: true);
        return new("Check for updates");
    }

    /// <summary>The one update button, in Settings and in the notice above the files.</summary>
    internal Task DoUpdateStepAsync()
    {
        var session = UpdatesSession;
        if (_installWaits) { _installCancel?.Cancel(); return Task.CompletedTask; }
        if (_installing || session.CanInstall && UpdateWorkerRunning) return Task.CompletedTask;
        if (session.Busy) { session.Cancel(); return Task.CompletedTask; }
        if (session.CanInstall) return InstallAndRestartAsync();
        if (session.CanDownload) return session.DownloadAsync();
        if (session.AvailableVersion != null && session.LayoutRoot == null)
        {
            if (OpenDownloadPageForTest != null) OpenDownloadPageForTest(); else Shell.Open("https://github.com/imamulkadir/Fyltrix/releases/latest");
            return Task.CompletedTask;
        }
        return session.CheckAsync();
    }
    internal Action? OpenDownloadPageForTest { get; set; }

    // ------------------------------------------------------------------ install and restart

    internal async Task InstallAndRestartAsync()
    {
        Dispatcher.VerifyAccess();
        var session = UpdatesSession;
        if (!session.CanInstall || _installing || UpdateWorkerRunning) return;
        _installing = true;
        using var cancel = new CancellationTokenSource();
        _installCancel = cancel;
        var closed = new List<CopyState>();
        bool done = false, explain = true;
        try
        {
            session.SetMessage("Preparing the update…");
            var problem = await CloseForInstallAsync(session, closed, cancel.Token);
            if (problem == null)
            {
                _closedForUpdate = closed;
                done = await InstallUpdateAsync(session);
            }
            else
            {
                session.SetMessage(problem);
                explain = problem != Postponed;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Log("Install update", ex);
            session.SetMessage("The update could not be prepared. Nothing was installed.");
        }
        finally
        {
            (_installing, _installWaits, _installCancel, _closedForUpdate) = (false, false, null, null);
            if (!done && !_windowClosed) StayOpen(closed, explain);
        }
    }

    /// <summary>Nothing was installed: this window goes on as before, with the tabs of windows that had closed already.</summary>
    private void StayOpen(List<CopyState> closed, bool explain)
    {
        if (_automationPaused) { _automationPaused = false; RestartAutomation(); }
        if (SettingsTab is { } settings) settings.CloseWithoutAsking = false;
        if (Settings.TabsAfterUpdate) { Settings.TabsAfterUpdate = false; Settings.Save(); }
        foreach (var kept in closed.SelectMany(c => c.Tabs))
        {
            if (!FolderView.Exists(kept.Path) || TabsNow().Any(t => Same(t, kept))) continue;
            var tab = AddTab(kept.Path, activate: false);
            if (kept.Second is { } second && FolderView.Exists(second)) AddSecond(tab, second);
        }
        if (explain) OpenUpdates(); // says why
        RefreshUpdateStatus(); // the button can be used again
    }

    /// <summary>Everything that has to be decided, waited for and closed first. Returns why the update can't go ahead, or null.</summary>
    private async Task<string?> CloseForInstallAsync(ManualUpdateSession session, List<CopyState> closed, CancellationToken cancel)
    {
        bool? save = null;
        bool askedSettings = false, askedShares = false;
        List<(int Process, CopyState State)> others;
        while (true)
        {
            var mine = CopyStateNow();
            others = new();
            bool busy = mine.Busy;
            if (mine.Problem != null) return mine.Problem;
            foreach (int process in CopyLink.Others())
            {
                var state = Read(await CopyLink.AskAsync(process, AskQuestion));
                if (state == null)
                {
                    if (await CopyLink.WaitForExitAsync(process, TimeSpan.FromMilliseconds(50))) continue; // it has just closed
                    return "Another Fyltrix window can't be closed from here: it is an older version, belongs to another Windows user or doesn't respond. Close it, then choose Install and restart again. Nothing was installed.";
                }
                if (state.Problem != null) return "In another Fyltrix window: " + state.Problem;
                busy |= state.Busy;
                others.Add((process, state));
            }
            if (_windowClosed || cancel.IsCancellationRequested) return Postponed;
            var all = others.Select(o => o.State).Append(mine).ToList();
            bool unsaved = !askedSettings && all.Any(s => s.UnsavedSettings);
            int shares = askedShares ? 0 : all.Sum(s => s.Shares);
            // Asked at once, so that the wait needs nobody. What is new since then comes up only when it is time to install.
            if ((unsaved || shares > 0) && !(busy && _installWaits))
            {
                var answer = AskBeforeInstallForTest != null ? AskBeforeInstallForTest((unsaved, shares)) : AskBeforeInstall(unsaved, shares);
                if (answer == null) return Postponed;
                if (unsaved) (askedSettings, save) = (true, answer);
                if (shares > 0) askedShares = true;
                continue; // look again: the question may have been open for a while
            }
            if (!busy) break;
            if (!_installWaits)
            {
                _installWaits = true;
                session.SetMessage("Fyltrix installs the update and restarts as soon as running file operations are finished and open questions are answered. You can go on working meanwhile.");
                SetStatus("The update waits until the file operations are finished.");
            }
            try { await Task.Delay(InstallWait, cancel); }
            catch (OperationCanceledException) { return Postponed; }
        }
        _installWaits = false;
        session.SetMessage("Closing Fyltrix's windows…");

        // From here on without waiting for anybody. This window's part comes first: when it can't go ahead, nothing else has closed.
        _automationPaused = true;
        StopAutomation();
        if (await CloseWindowsForUpdateAsync(null, save, stopShares: askedShares) is { } problem) return problem;
        foreach (var (process, state) in others)
        {
            var answer = Read(await CopyLink.AskAsync(process, save == true ? CloseSaving : CloseDiscarding));
            if (answer?.Problem != null) return "In another Fyltrix window: " + answer.Problem;
            if (!await CopyLink.WaitForExitAsync(process, CopyCloseLimit)) return "Another Fyltrix window is still open. Close it, then choose Install and restart again. Nothing was installed.";
            closed.Add(answer ?? state);
        }
        return null;
    }

    private bool? AskBeforeInstall(bool unsaved, int shares)
    {
        bool? choice = null;
        var d = new DialogWindow(this, "Install update", 500);
        d.AddContent(Dialogs.Heading("Before Fyltrix restarts"));
        if (unsaved) d.AddContent(Dialogs.Note("Settings has changes that are not saved."));
        if (shares > 0) d.AddContent(Dialogs.Note($"{(shares == 1 ? "An active share ends" : $"{shares} active shares end")}: the link{(shares == 1 ? " stops" : "s stop")} working."));
        if (unsaved)
        {
            d.AddButton("Save and install", () => { choice = true; d.DialogResult = true; }, primary: true);
            d.AddButton("Install without saving", () => { choice = false; d.DialogResult = true; });
        }
        else d.AddButton("Stop sharing and install", () => { choice = false; d.DialogResult = true; }, primary: true);
        d.AddButton("Cancel", () => d.DialogResult = false, cancel: true);
        d.ShowDialog();
        return choice;
    }

    // ------------------------------------------------------------------ between copies

    /// <summary>From now on this window tells another copy how it is, and closes when an update there needs it to.</summary>
    internal void AnswerOtherCopies(int? process = null)
    {
        if (_copyLink != null) return;
        _copyLink = CopyLink.Listen(process ?? Environment.ProcessId, question => Dispatcher.InvokeAsync(() => AnswerAsync(question)).Task.Unwrap());
        Closed += (_, _) => _copyLink?.Dispose();
    }

    internal async Task<(string Reply, Action? After)> AnswerAsync(string question)
    {
        if (AnswerOpen(question) is { } open) return open;
        if (AnswerJoin(question) is { } join) return join;
        if (AnswerBrowser(question) is { } browser) return (browser, null);
        var state = CopyStateNow();
        if (question == AskQuestion) return (Write(state), null);
        if (question is not (CloseSaving or CloseDiscarding)) return (Write(new CopyState { Problem = "The question is not known here." }), null);
        if (state.Problem == null && state.Busy) state = state with { Problem = "File operations are still running, or a question is open. Nothing was installed." };
        if (state.Problem == null)
        {
            _automationPaused = true;
            StopAutomation();
            if (await CloseWindowsForUpdateAsync(null, question == CloseSaving, stopShares: true) is { } problem) state = state with { Problem = problem };
        }
        if (state.Problem != null)
        {
            if (_automationPaused) { _automationPaused = false; RestartAutomation(); }
            return (Write(state), null);
        }
        _closedForUpdate = new(); // its tabs go with the answer; nothing is asked any more
        return (Write(state), () => Dispatcher.BeginInvoke(() =>
        {
            if (_windowClosed || TryCloseForUpdate() || _windowClosed) return;
            _closedForUpdate = null;
            _automationPaused = false;
            RestartAutomation();
        }));
    }

    internal CopyState CopyStateNow() => new()
    {
        Problem = OwnedWindows.OfType<ImageToolsWindow>().Any(w => w.IsLoaded && w.HasUnsavedEdits) ? UnsavedImage : null,
        Busy = FilesAreBusy || !IsEnabled,
        UnsavedSettings = SettingsTab is { UnsavedChanges.Count: > 0 },
        Shares = ShareHost.Current.ActiveSessions.Count,
        Regular = !_guest,
        Active = ActiveFolderTab(),
        Tabs = TabsNow(),
    };

    private static string Write(CopyState state) => JsonSerializer.Serialize(state);
    private static CopyState? Read(string? text)
    {
        try { return text == null ? null : JsonSerializer.Deserialize<CopyState>(text); }
        catch (JsonException) { return null; }
    }

    // ------------------------------------------------------------------ the tabs afterwards

    private static bool Same(KeptTab a, KeptTab b) => string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase) && string.Equals(a.Second, b.Second, StringComparison.OrdinalIgnoreCase);

    private List<KeptTab> TabsNow() => FolderTabs.Select(t => new KeptTab(t.Unavailable is { } path && ((FolderView)t.First).IsThisPC ? path : ((FolderView)t.First).CurrentPath, t.Second?.CurrentPath, t.Pinned)).ToList();

    private int ActiveFolderTab() => Math.Max(0, FolderTabs.ToList().IndexOf(_active is { IsFolder: true } ? _active : _lastFolder!));

    /// <summary>All folder tabs for the one window that opens after the update, the active one of <paramref name="mine"/> shown. A normal
    /// window's come first, so that pinned tabs stay pinned and at the left; the same folder is not opened twice.</summary>
    internal static (List<KeptTab> Tabs, int Active) TabsTogether(CopyState mine, IEnumerable<CopyState> others)
    {
        var all = others.Append(mine).OrderBy(s => s.Regular ? 0 : 1).ThenBy(s => ReferenceEquals(s, mine) ? 0 : 1).ToList();
        var tabs = new List<KeptTab>();
        for (int i = 0; i < all.Count; i++)
            foreach (var tab in all[i].Tabs)
                if (i == 0 || !tabs.Any(t => Same(t, tab))) tabs.Add(i == 0 ? tab : tab with { Pinned = false });
        int active = mine.Active < mine.Tabs.Count ? tabs.FindIndex(t => Same(t, mine.Tabs[mine.Active])) : 0;
        return (tabs, Math.Max(0, active));
    }

    /// <summary>The tabs that the next start opens: after an update those of every window that was closed for it.</summary>
    private (List<KeptTab> Tabs, int Active) TabsToKeep()
    {
        var mine = CopyStateNow();
        if (_closedForUpdate is not { } others) return (mine.Tabs, mine.Active);
        if (_guest && !others.Any(o => o.Regular))
        {
            // no normal window is open: what the last one left for the next start stays
            var left = AppSettings.Load();
            int pinned = Math.Clamp(left.PinnedTabs, 0, left.OpenTabs.Count);
            others = others.Prepend(new CopyState
            {
                Regular = true,
                Tabs = left.OpenTabs.Take(left.RestoreTabs ? left.OpenTabs.Count : pinned).Select((path, i) => new KeptTab(path, i < left.SecondFolders.Count ? left.SecondFolders[i] : null, i < pinned)).ToList(),
            }).ToList();
        }
        return TabsTogether(mine, others);
    }
}
