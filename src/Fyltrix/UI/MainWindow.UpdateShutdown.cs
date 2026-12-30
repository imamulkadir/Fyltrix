using System.Windows;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Sharing;

namespace Fyltrix.UI;

public sealed partial class MainWindow
{
    private bool _updateCloseRequested;
    private int _updateCriticalWork, _updatePastes;

    // Deliberately stricter than ordinary closing: do not cancel file work or change sharing/automation preferences.
    internal string? UpdateCloseProblem() => !IsEnabled || OwnedWindows.Count > 0 ? "Close other Fyltrix dialogs and tool windows first."
        : UpdateWorkProblem();

    /// <summary>What closing Fyltrix's own windows cannot solve: work that must finish, automation and sharing.</summary>
    internal string? UpdateWorkProblem() => FilesAreBusy ? "Wait for file operations to finish."
        : Downloads.Unfinished > 0 ? "Wait for downloads to finish, or cancel them."
        : !_automationPaused && Settings.AutomationEnabled || _automation != null ? "Turn off automation before preparing an update."
        : InBackground || ShareHost.Current.ActiveSessions.Count > 0 ? "Stop active shares before preparing an update."
        : null;

    /// <summary>Files are being copied, moved, deleted, converted or written.</summary>
    private bool FilesAreBusy => JobWindow.RunningCount > 0 || UpdateWork.RunningCount > 0 || _updateCriticalWork > 0 || _updatePastes > 0 || _activeTransfers > 0;
    private const string UnsavedImage = "The image editor has unsaved changes. Save or close it, then choose Install and restart again. Nothing was installed.";

    /// <summary>After Install and restart was chosen: closes this window's tool windows (Compare, Quick View, tools) so the
    /// normal update close can go ahead. Nothing is closed when work must finish first or an image editor has unsaved changes.
    /// Settings is saved (<paramref name="saveSettings"/> true, through its own validation) or will close without saving (false) as
    /// the user chose. Its tab closes with the window, so it can still show what happens. <paramref name="stopShares"/> once the user
    /// agreed that active shares end. Returns the reason when the update cannot go ahead.</summary>
    internal async Task<string?> CloseWindowsForUpdateAsync(Window? keep, bool? saveSettings, bool stopShares = false)
    {
        Dispatcher.VerifyAccess();
        if (FilesAreBusy) return "Wait for file operations to finish.";
        if (!stopShares && UpdateWorkProblem() is { } work) return work;
        var windows = OwnedWindows.OfType<Window>().Where(w => !ReferenceEquals(w, keep) && w.IsLoaded).ToList();
        if (windows.OfType<ImageToolsWindow>().Any(w => w.HasUnsavedEdits))
            return UnsavedImage;
        if (SettingsTab is { } settings)
        {
            if (settings.UnsavedChanges.Count > 0)
            {
                if (saveSettings == null) return "Settings has unsaved changes. Save or discard them, then choose Install and restart again. Nothing was installed.";
                if (saveSettings == true && !settings.TrySave())
                    return "Settings could not be saved. Correct the problem shown in Settings, then try again. Nothing was installed.";
            }
            settings.CloseWithoutAsking = true; // the user has just been asked
        }
        foreach (var w in windows) if (w.IsLoaded) w.Close();
        if (stopShares)
        {
            _sharesWindow?.Close(); // not owned when it was opened from the notification area
            if (ShareHost.Current.ActiveSessions.Count > 0) ShareHost.Current.StopAll();
        }
        // A closed modal dialog's message loop unwinds first.
        await Dispatcher.Yield(DispatcherPriority.Background);
        if (OwnedWindows.OfType<Window>().FirstOrDefault(w => !ReferenceEquals(w, keep) && w.IsLoaded) is { } open)
            return $"'{open.Title}' is still open. Close it, then choose Install and restart again. Nothing was installed.";
        return _windowClosed ? null : UpdateWorkProblem(); // one that only shared from the notification area closes by itself now
    }

    /// <summary>Only for an explicitly requested update. Existing tab confirmations and close cancellation remain authoritative.</summary>
    internal bool TryCloseForUpdate()
    {
        Dispatcher.VerifyAccess();
        if (_updateCloseRequested || UpdateCloseProblem() != null) return false;
        bool closed = false;
        void OnClosed(object? sender, EventArgs args) => closed = true;
        Closed += OnClosed;
        _updateCloseRequested = true;
        try { Close(); return closed; }
        finally { _updateCloseRequested = false; Closed -= OnClosed; }
    }

    private async Task RunUpdateTrackedPasteAsync(string target)
    {
        _updatePastes++;
        try { await PasteIntoAsync(target); }
        finally { _updatePastes--; RequestDriveRefresh(immediate: true); } // a pasted image (files also refresh after their transfer)
    }
    private IDisposable TrackUpdateWork()
    {
        _updateCriticalWork++;
        return new UpdateWorkScope(() => _updateCriticalWork--);
    }
    private sealed class UpdateWorkScope(Action done) : IDisposable
    {
        public void Dispose() => done();
    }
}
