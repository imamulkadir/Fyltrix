using System.Diagnostics;
using Fyltrix.Core;
using Fyltrix.Launcher;
using Fyltrix.Updates;

namespace Fyltrix.UI;

public sealed partial class MainWindow
{
    /// <summary>Some time after the start, in the background: versions that updates have left behind, except the one before this.</summary>
    internal void RemoveOldVersions(TimeSpan after)
    {
        if (Launcher.UpdateProtocol.PayloadRoot(AppContext.BaseDirectory) is not { } root) return;
        var running = Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))[4..];
        var browser = BrowserLink?.ProgramNow();
        var closing = new CancellationTokenSource();
        Closed += (_, _) => closing.Cancel();
        var thread = new Thread(() =>
        {
            try
            {
                if (closing.Token.WaitHandle.WaitOne(after)) return;
                bool InUse(string folder) => browser?.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase) == true || ShortcutLogo.PointsInto(ShortcutLogo.Folders(), folder);
                var gone = Updates.OldVersions.Remove(root, running, InUse, closing.Token);
                if (gone.Count > 0) Diagnostics.Info("Old versions", "removed: " + string.Join(", ", gone));
            }
            catch (Exception ex) { Diagnostics.Log("Old versions", ex); } // only tidying up: never a reason to disturb the user
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Old versions" };
        thread.SetApartmentState(ApartmentState.STA); // shortcuts are read with COM
        thread.Start();
    }

    private ManualUpdateSession? manualUpdates;
    private Task updateWorker = Task.CompletedTask;
    internal bool UpdateWorkerRunning => !updateWorker.IsCompleted;
    internal Func<ProcessStartInfo, Task>? StartUpdateWorkerForTest { get; set; }

    /// <summary>Everything about updates is on one page: Settings → Updates.</summary>
    internal SettingsPage OpenUpdates(ManualUpdateSession? session = null)
    {
        manualUpdates ??= session ?? ManualUpdateSession.Create();
        return OpenSettings("Updates");
    }
    /// <summary>Tools → Check for updates: shows the page and looks, unless something is already found, ready or running.</summary>
    internal void CheckForUpdates()
    {
        OpenUpdates();
        if (UpdateStepNow() is { Running: false, Primary: false }) _ = DoUpdateStepAsync();
    }
    internal Task<bool> InstallUpdateAsync(ManualUpdateSession session) => InstallUpdateAsync(session, false);
    private async Task<bool> InstallUpdateAsync(ManualUpdateSession session, bool onExit)
    {
        Dispatcher.VerifyAccess();
        if (!session.CanInstall || UpdateWorkerRunning || !session.BeginInstall()) return false;
        try
        {
            var problem = UpdateCloseProblem();
            if (problem != null) { session.SetMessage(problem); return false; }
            if (!UpdateProtocol.Supported(session.LayoutRoot!) || ReleaseLayout.Resolve(session.LayoutRoot!)?.Executable.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) != true)
            { session.SetMessage("The running installation changed. Restart Fyltrix before preparing an update."); return false; }
            var result = await UpdateHandover.PrepareAsync(session.Stage!, session.LayoutRoot!, onExit ? exitUpdateCancellation!.Token : default);
            if (result.Preparation == null) { session.SetMessage("The update could not be prepared. Check that this copy is writable and the download is still available. Nothing was installed."); return false; }
            var prepared = result.Preparation;
            if (!IsLoaded || onExit && !ExitUpdateAllowed(session))
            {
                await UpdateHandover.RequestCloseAsync(prepared, () => false);
                return false;
            }
            try
            {
                var start = UpdateWorker.StartInfo(prepared, notifyFailure: !onExit, restartAfterUpdate: !onExit);
                updateWorker = StartUpdateWorkerForTest?.Invoke(start) ?? StartWorker(start);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                await UpdateHandover.RequestCloseAsync(prepared, () => false);
                Diagnostics.Log("Start updater", ex); session.SetMessage("Windows could not start the updater. Fyltrix remains open."); return false;
            }
            _ = ObserveWorkerAsync();
            var closed = await UpdateHandover.RequestCloseAsync(prepared, () => !updateWorker.IsCompleted && (!onExit || ExitUpdateAllowed(session)) && TryCloseForUpdate());
            if (closed == HandoverFailure.None) return true;
            session.SetMessage(UpdateCloseProblem() ?? "Installation cancelled. Fyltrix remains open. The previous helper may take up to 30 seconds to exit before retrying.");
            return false;
        }
        finally { session.EndInstall(); }
    }
    private static Task StartWorker(ProcessStartInfo start)
    {
        var process = Process.Start(start) ?? throw new IOException("Updater process was not created.");
        return WaitAsync(process);
        static async Task WaitAsync(Process process) { using (process) await process.WaitForExitAsync(); }
    }
    private async Task ObserveWorkerAsync()
    {
        try { await updateWorker; }
        catch (Exception ex) { Diagnostics.Log("Updater process", ex); }
        if (IsLoaded) RefreshUpdateStatus();
    }
}
