using System.ComponentModel;
using System.Windows;
using Fyltrix.Core;
using Fyltrix.Core.Sharing;
using WinForms = System.Windows.Forms;

namespace Fyltrix.UI;

/// <summary>
/// Share lifecycle around the main window. Shares belong to the Fyltrix process: closing the main window while
/// something is shared asks whether to keep sharing in the background. If so, the window hides and a notification
/// area icon stays until the last share ends (then Fyltrix exits) or the user stops sharing from it. Sharing never
/// continues without that icon, and never after the process has exited.
/// </summary>
public sealed partial class MainWindow
{
    private WinForms.NotifyIcon? _tray;
    private SharesWindow? _sharesWindow;
    private bool _exitForReal, _inBackground;

    /// <summary>Tests answer the "still sharing" question here ("keep" / "stop" / "cancel") instead of a modal dialog.</summary>
    internal Func<string>? CloseChoiceForTest;
    /// <summary>Tests don't put an icon in the real notification area.</summary>
    internal bool NoTrayForTest;
    internal bool InBackground => _inBackground;

    internal void OpenShares()
    {
        if (_sharesWindow is { IsLoaded: true }) { _sharesWindow.Activate(); return; }
        _sharesWindow = new SharesWindow(IsVisible ? this : null);
        _sharesWindow.Closed += (_, _) => _sharesWindow = null;
        _sharesWindow.Show();
    }

    private void ShareWith(IEnumerable<string> paths) => new ShareWindow(this, paths).Show();

    private void InitSharing()
    {
        var host = ShareHost.Current;
        host.Changed += (_, _) => Dispatcher.BeginInvoke(OnSharesChanged);
        int paused = host.Sessions.Count(s => s.State == ShareState.Interrupted);
        if (paused > 0 && _moved == null)
            SetStatus($"{paused} share{(paused == 1 ? " was" : "s were")} paused when {ProductBranding.Name} closed. Tools → Active shares… to resume or stop {(paused == 1 ? "it" : "them")}.");
    }

    /// <summary>Shares and downloads can go on without the window. Returns true when the close was turned into that, or called off.</summary>
    private bool KeepWorkingInsteadOfClosing(CancelEventArgs e)
    {
        if (_exitForReal) return false;
        var shares = ShareHost.Current.ActiveSessions;
        int downloads = _systemShutdown ? 0 : Downloads.Working; // when Windows shuts down nobody can answer; they go on at the next start
        if (shares.Count == 0 && downloads == 0) return false;

        string choice = "cancel";
        if (CloseChoiceForTest != null) choice = CloseChoiceForTest();
        else
        {
            var sharing = shares.Count == 0 ? "" : shares.Count == 1 ? $"'{shares[0].Title}' is still being shared." : $"{shares.Count} shares are still active.";
            var loading = downloads == 0 ? "" : downloads == 1 ? "A download isn't finished." : $"{downloads} downloads aren't finished.";
            var d = new DialogWindow(this, shares.Count == 0 ? "Downloads are still running" : downloads == 0 ? "Sharing is still on" : "Fyltrix is still working", 500);
            d.AddContent(Dialogs.Heading((sharing + " " + loading).Trim()));
            d.AddContent(Dialogs.Note($"In the background: {ProductBranding.Name} closes its window but stays in the notification area (next to the clock) until " +
                (shares.Count == 0 ? "the downloads are finished." : downloads == 0 ? "the shares end. You can stop them from that icon at any time." : "both are done. You can stop them from that icon at any time.") +
                (shares.Count > 0 ? "\n\nStop sharing: the links stop working now." : "") +
                (downloads > 0 ? "\n\nStop downloading: they go on when you open " + ProductBranding.Name + " again. Nothing that has arrived is lost." : "")));
            d.AddButton(shares.Count == 0 ? "Continue in the background" : downloads == 0 ? "Keep sharing in the background" : "Continue both in the background", () => { choice = "keep"; d.DialogResult = true; }, primary: true);
            d.AddButton(shares.Count == 0 ? "Stop for now and exit" : downloads == 0 ? "Stop sharing and exit" : "Stop both and exit", () => { choice = "stop"; d.DialogResult = true; });
            d.AddButton("Cancel", () => d.DialogResult = false, cancel: true);
            d.ShowDialog();
        }

        switch (choice)
        {
            case "keep":
                e.Cancel = true;
                SaveSettings();
                foreach (var w in OwnedWindows.OfType<Window>().ToList()) w.Close();
                Hide();
                ShowTray();
                OnBackgroundWorkChanged(); // finished while the question was open
                return true;
            case "stop":
                ShareHost.Current.StopAll();
                return false;
            default:
                e.Cancel = true;
                return true;
        }
    }

    private void ShowTray()
    {
        _inBackground = true;
        if (NoTrayForTest) return;
        if (_tray == null)
        {
            _tray = new WinForms.NotifyIcon { Icon = AppIcon.ForTray(), Text = ProductBranding.Name };
            var menu = new WinForms.ContextMenuStrip();
            var shares = menu.Items.Add("Active shares…", null, (_, _) => Dispatcher.BeginInvoke(OpenShares));
            var downloads = menu.Items.Add("Downloads…", null, (_, _) => Dispatcher.BeginInvoke(() => { RestoreFromTray(); OpenDownloads(); }));
            menu.Opening += (_, _) => { shares.Visible = ShareHost.Current.ActiveSessions.Count > 0; downloads.Visible = Downloads.Unfinished > 0; };
            menu.Items.Add($"Open {ProductBranding.Name}", null, (_, _) => Dispatcher.BeginInvoke(RestoreFromTray));
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Stop and exit", null, (_, _) => Dispatcher.BeginInvoke(() => { ShareHost.Current.StopAll(); ExitFromTray(); }));
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(() => { if (ShareHost.Current.ActiveSessions.Count > 0 && Downloads.Unfinished == 0) OpenShares(); else RestoreFromTray(); });
        }
        UpdateTrayText();
        _tray.Visible = true;
        if (ShareHost.Current.ActiveSessions.Count == 0) _tray.ShowBalloonTip(5000, $"{ProductBranding.Name} is still downloading", $"It closes by itself when the downloads are finished. Open {ProductBranding.Name} to see them.", WinForms.ToolTipIcon.Info);
        else _tray.ShowBalloonTip(5000, $"{ProductBranding.Name} is still sharing", "Your shares stay available until they end. Right-click this icon to see or stop them.", WinForms.ToolTipIcon.Info);
    }

    private void UpdateTrayText()
    {
        if (_tray == null) return;
        var active = ShareHost.Current.ActiveSessions;
        var next = active.OrderBy(s => s.ExpiresUtc).FirstOrDefault();
        int downloads = Downloads.Working;
        var text = active.Count == 0 ? ProductBranding.Name + (downloads > 0 ? $" · {downloads} download{(downloads == 1 ? "" : "s")}" : "") : $"{ProductBranding.Name} · sharing {active.Count} item set{(active.Count == 1 ? "" : "s")}" + (next != null ? $" · next ends {next.ExpiresUtc.ToLocalTime():t}" : "");
        _tray.Text = text.Length > 63 ? text[..63] : text; // NotifyIcon limit
    }

    private void OnSharesChanged()
    {
        UpdateTrayText();
        // in the background only for sharing and downloads: when the last one ends, Fyltrix exits
        if (_inBackground && !IsVisible && ShareHost.Current.ActiveSessions.Count == 0 && Downloads.Working == 0)
        {
            _tray?.ShowBalloonTip(3000, "Sharing has ended", $"{ProductBranding.Name} has closed.", WinForms.ToolTipIcon.Info);
            ExitFromTray();
        }
    }

    private bool _ending;
    /// <summary>A download ended. What failed or is paused is there again at the next start.</summary>
    private async void OnBackgroundWorkChanged()
    {
        if (!_inBackground || IsVisible) return;
        UpdateTrayText();
        if (_ending || !Done()) return;
        _ending = true;
        if (_tray != null)
        {
            int failed = Downloads.Jobs.Count(j => j.State == Core.Web.DownloadState.Failed);
            _tray.ShowBalloonTip(5000, failed == 0 ? "Downloads are finished" : $"{failed} download{(failed == 1 ? "" : "s")} failed", failed == 0 ? $"{ProductBranding.Name} closes now." : $"Open {ProductBranding.Name} to try again.", WinForms.ToolTipIcon.Info);
            await Task.Delay(6000); // the message goes with the icon
        }
        _ending = false;
        if (_inBackground && !IsVisible && !_windowClosed && Done()) ExitFromTray();
        bool Done() => Downloads.Working == 0 && ShareHost.Current.ActiveSessions.Count == 0;
    }

    private void RestoreFromTray()
    {
        _inBackground = false;
        if (_tray != null) _tray.Visible = false;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitFromTray()
    {
        _exitForReal = true;
        _sharesWindow?.Close();
        Close();
    }

    private void DisposeSharing()
    {
        if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
        ShareHost.Current.Dispose();
    }
}
