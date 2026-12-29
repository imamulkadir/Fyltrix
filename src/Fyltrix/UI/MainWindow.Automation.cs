using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Automation;

namespace Fyltrix.UI;

/// <summary>Automation engine lifetime: runs only when switched on in Settings/Automation, stops with the window. When Fyltrix runs
/// several times, one copy runs the rules; when that one closes, another takes over.</summary>
public sealed partial class MainWindow
{
    private AutomationEngine? _automation;
    private IDisposable? _automationTurn;
    private DispatcherTimer? _automationWait;
    /// <summary>The rules file as it was when the rules were started; another copy may have changed it since.</summary>
    private (DateTime, long) _automationRules;
    internal static TimeSpan AutomationWait = TimeSpan.FromSeconds(5);

    private void RestartAutomation()
    {
        _automation?.Dispose();
        _automation = null;
        if (!Settings.AutomationEnabled) { StopAutomation(); return; }
        _automationTurn ??= SharedFile.TryHold(AutomationStore.FilePath + ".run");
        if (_automationTurn == null)
        {
            _automationWait ??= new DispatcherTimer(AutomationWait, DispatcherPriority.Background, (_, _) => RestartAutomation(), Dispatcher);
            _automationWait.Start();
            return;
        }
        _automationWait?.Stop();
        var engine = new AutomationEngine(Settings.ArchiveLimits());
        engine.Logged += (_, e) => Dispatcher.BeginInvoke(() =>
        {
            if (!e.DryRun) SetStatus($"Automation · {e.Rule}: {System.IO.Path.GetFileName(e.File)} — {e.Outcome}");
        });
        _automation = engine;
        _automationRules = AutomationRulesNow();
        var rules = AutomationStore.Load();
        // watchers and the initial folder listing happen off the UI thread
        Task.Run(() => engine.Start(rules));
    }

    private static (DateTime, long) AutomationRulesNow() => new FileInfo(AutomationStore.FilePath) is { Exists: true } f ? (f.LastWriteTimeUtc, f.Length) : default;

    /// <summary>Another copy switched automation on or off, or changed the rules this one runs.</summary>
    private void FollowAutomation()
    {
        bool on = _automation != null || _automationWait is { IsEnabled: true };
        if (Settings.AutomationEnabled != on || (_automation != null && _automationRules != AutomationRulesNow())) RestartAutomation();
    }

    private void StopAutomation()
    {
        _automationWait?.Stop();
        _automation?.Dispose();
        _automation = null;
        _automationTurn?.Dispose();
        _automationTurn = null;
    }

    private void OpenAutomation() => new AutomationWindow(this, Settings, () => _automation, RestartAutomation).Show();
}
