using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Keeps the sidebar's drive usage ("x GB free of y GB") current: after Fyltrix changes files, when a shown folder
/// changes, when drives arrive or leave, and with a slow reconciliation while the window is shown. Only Windows' volume
/// figures are read (never a scan), off the UI thread, at most one query at a time.</summary>
public sealed partial class MainWindow
{
    /// <summary>How long requests are gathered before the drives are asked once (a burst of changes costs one query).</summary>
    internal static TimeSpan DriveRefreshDelay = TimeSpan.FromMilliseconds(750);
    /// <summary>The slow reconciliation for changes Fyltrix can't see (other programs, folders not shown).</summary>
    internal static TimeSpan DrivePollInterval = TimeSpan.FromSeconds(60);

    private DispatcherTimer? _driveRefreshTimer, _drivePollTimer;
    private Task _driveQuery = Task.CompletedTask;
    private bool _driveQueryAgain;
    private readonly Dictionary<string, (Border Row, ProgressBar? Bar, TextBlock? Text)> _sidebarDriveRows = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Tests: replaces the drive query (the real one is <see cref="FolderView.Drives"/>).</summary>
    internal Func<List<FileItem>>? DriveQueryForTest { get; set; }
    /// <summary>Tests: how many drive queries have started.</summary>
    internal int DriveQueryCount { get; private set; }
    /// <summary>Tests: how many times the sidebar was rebuilt for new drive figures (in-place updates don't count).</summary>
    internal int DriveSidebarRebuilds { get; private set; }
    internal bool DriveRefreshPending => _driveRefreshTimer?.IsEnabled == true;

    /// <summary>Minimum time between refreshes caused by switching back to Fyltrix (e.g. after uninstalling a program in Windows).</summary>
    internal static TimeSpan DriveActivationInterval = TimeSpan.FromSeconds(5);
    private DateTime _lastActivationQuery = DateTime.MinValue;

    /// <summary>Asks for fresh drive figures. <paramref name="immediate"/> (after Fyltrix's own paste, move, delete or undo)
    /// asks right away; otherwise requests within <see cref="DriveRefreshDelay"/> are gathered into one query (folder
    /// watchers, device messages), so calling often is cheap.</summary>
    internal void RequestDriveRefresh(bool immediate = false)
    {
        if (_closingDrives) return;
        if (immediate) { _driveRefreshTimer?.Stop(); StartDriveQuery(); return; }
        if (_driveRefreshTimer == null)
        {
            _driveRefreshTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = DriveRefreshDelay };
            _driveRefreshTimer.Tick += (_, _) => { _driveRefreshTimer.Stop(); StartDriveQuery(); };
        }
        _driveRefreshTimer.Interval = DriveRefreshDelay;
        _driveRefreshTimer.Stop();
        _driveRefreshTimer.Start();
    }
    private bool _closingDrives;

    private void StartDriveQuery()
    {
        if (_closingDrives) return;
        // A slow drive (sleeping disk, lost network share) may still be answering: ask again once it has.
        if (!_driveQuery.IsCompleted) { _driveQueryAgain = true; return; }
        _driveQuery = RunDriveQueryAsync();
    }
    private async Task RunDriveQueryAsync()
    {
        try { await RefreshSidebarDrives(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { Diagnostics.Log("Drive usage", ex); }
        // asked again while this query was answering: the change may be newer than these figures, so ask once more now
        if (_driveQueryAgain && !_closingDrives) { _driveQueryAgain = false; _ = Dispatcher.BeginInvoke(StartDriveQuery); } // after this query has completed
    }

    private List<FileItem> QueryDrives() => (DriveQueryForTest ?? FolderView.Drives)();

    /// <summary>Starts the slow reconciliation and listens for drives arriving and leaving.</summary>
    private void StartDriveMonitoring()
    {
        _drivePollTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = DrivePollInterval };
        _drivePollTimer.Tick += (_, _) =>
        {
            _drivePollTimer.Interval = DrivePollInterval;
            // nothing to show while minimised or hidden in the tray; the next request or poll catches up
            if (IsVisible && WindowState != WindowState.Minimized) StartDriveQuery();
        };
        _drivePollTimer.Start();
        HwndSource.FromHwnd(Hwnd)?.AddHook(DeviceChangeHook);
    }
    /// <summary>Switching back to Fyltrix: space may have changed elsewhere (a program uninstalled in Windows Settings, a
    /// download finished), so the figures are refreshed right away, at most once per <see cref="DriveActivationInterval"/>.</summary>
    private void RefreshDrivesOnActivation()
    {
        if (DateTime.UtcNow - _lastActivationQuery < DriveActivationInterval) return;
        _lastActivationQuery = DateTime.UtcNow;
        RequestDriveRefresh(immediate: true);
    }
    internal void ActivatedForTest() => RefreshDrivesOnActivation();

    private void StopDriveMonitoring()
    {
        _closingDrives = true;
        _driveRefreshTimer?.Stop();
        _drivePollTimer?.Stop();
    }

    private const int WM_DEVICECHANGE = 0x0219, DBT_DEVICEARRIVAL = 0x8000, DBT_DEVICEREMOVECOMPLETE = 0x8004;
    private IntPtr DeviceChangeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // a volume (USB disk, card, mounted image, mapped drive) came or went: refresh the list and figures
        if (msg == WM_DEVICECHANGE && (int)wParam is DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE) RequestDriveRefresh();
        return IntPtr.Zero;
    }

    /// <summary>The sidebar's drives from a fresh list. A drive that didn't answer in time keeps the figures it last
    /// showed rather than flickering to none. When the same drives are listed, the figures are updated in place (no
    /// sidebar rebuild, so hover, drag-and-drop and context menus on the sidebar are undisturbed).</summary>
    private void SetSidebarDrives(IEnumerable<FileItem> drives)
    {
        _driveRefresh++;
        var previous = (_driveCache ?? []).ToDictionary(d => d.FullPath, StringComparer.OrdinalIgnoreCase);
        var fresh = drives.Where(d => d.IsDrive)
            .Select(d => !d.DriveAnswered && previous.TryGetValue(d.FullPath, out var old) && old.HasUsage ? old : d)
            .ToList();
        bool sameRows = _driveCache != null && _driveCache.Count == fresh.Count
            && _driveCache.Zip(fresh).All(p => string.Equals(p.First.FullPath, p.Second.FullPath, StringComparison.OrdinalIgnoreCase)
                                               && p.First.Name == p.Second.Name && p.First.HasUsage == p.Second.HasUsage)
            && fresh.Where(d => d.HasUsage).All(d => _sidebarDriveRows.ContainsKey(d.FullPath));
        _driveCache = fresh;
        RefreshCrumbs(); // a drive's name in the address ("Local Disk (C:)") may have just become known
        if (!sameRows) { DriveSidebarRebuilds++; RebuildSidebar(); return; }
        foreach (var d in fresh)
            if (d.HasUsage && _sidebarDriveRows.TryGetValue(d.FullPath, out var ui))
            {
                if (ui.Bar != null)
                {
                    ui.Bar.Value = d.UsedFraction;
                    ui.Bar.Foreground = Theme.Brush(d.IsLowSpace ? "Danger" : "Accent");
                }
                if (ui.Text != null && ui.Text.Text != d.UsageText) ui.Text.Text = d.UsageText;
                ui.Row.ToolTip = d.Tip;
            }
    }
}
