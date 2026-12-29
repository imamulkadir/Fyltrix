using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Tools;

namespace Fyltrix.UI;

/// <summary>Fyltrix can run several times at once. What another copy saves (theme, favourites, views, tags…) shows here at once; tabs,
/// window, sidebar and preview pane stay this window's own.</summary>
public sealed partial class MainWindow
{
    private FileSystemWatcher? _otherCopies;
    private DispatcherTimer? _otherCopiesTimer;

    /// <summary>From now on, shows what other copies save. Not for update trials, which have a profile of their own.</summary>
    internal void FollowOtherCopies()
    {
        if (_otherCopies != null) return;
        _otherCopiesTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; // several events come for each save
        _otherCopiesTimer.Tick += (_, _) => { if (!BusyForOtherCopies()) ShowOtherCopies(); };
        try
        {
            Directory.CreateDirectory(AppSettings.Folder);
            var watcher = new FileSystemWatcher(AppSettings.Folder, "*.json") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
            void Saved(object? sender, FileSystemEventArgs e)
            {
                if (e.Name is "settings.json" or "tags.json") Dispatcher.BeginInvoke(() => _otherCopiesTimer?.Start());
            }
            watcher.Changed += Saved;
            watcher.Created += Saved;
            watcher.Renamed += Saved;
            watcher.Error += (_, _) => Dispatcher.BeginInvoke(() => _otherCopiesTimer?.Start()); // events were missed: look
            watcher.EnableRaisingEvents = true;
            _otherCopies = watcher;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { Diagnostics.Log("Settings", ex, "watch"); }
        _otherCopiesTimer.Start(); // something may have been saved while this window was starting
    }

    internal bool AutomationRunsForTest => _automation != null;

    private void StopFollowingOtherCopies()
    {
        _otherCopiesTimer?.Stop();
        _otherCopiesTimer = null;
        _otherCopies?.Dispose();
        _otherCopies = null;
    }

    /// <summary>Nothing may change under a dialog, an open menu, a selection being dragged, or a name being typed.</summary>
    private bool BusyForOtherCopies() => ComponentDispatcher.IsThreadModal || Mouse.Captured != null || FolderTabs.Any(t => t.View.IsRenaming);

    internal void ShowOtherCopies()
    {
        _otherCopiesTimer?.Stop();
        _shown = ShownSettings();
        var mode = Settings.UpdateMode;
        var grouped = FolderTabs.Select(t => (t.View, On: Settings.IsGroupedByDate(t.View.CurrentPath))).ToList();
        if (Settings.TakeOver())
        {
            SettingsTab?.Sync();
            ShowSettings(applied: false);
            if (Settings.UpdateMode != mode) ApplyUpdatePreferences();
            foreach (var (view, on) in grouped) if (Settings.IsGroupedByDate(view.CurrentPath) != on) view.RefreshGrouping();
            UpdateFavouriteButton();
            // switched off there: rules stop here too. Switched on there: they run there, not twice.
            if (!Settings.AutomationEnabled && _automation != null) RestartAutomation();
        }
        TagStore.Shared.Refresh();
    }
}
