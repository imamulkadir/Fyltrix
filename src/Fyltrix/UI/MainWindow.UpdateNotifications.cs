using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

public sealed partial class MainWindow
{
    internal static bool SuppressAutomaticChecksForTests;
    internal static Func<ManualUpdateSession, UpdateNotifications>? NotificationsFactoryForTests;
    private UpdateNotifications? notifications;
    private bool notificationsStarted;
    private Action? updateStatusChanged;
    private Border? updateBanner;
    private TextBlock? updateBannerText;
    private Button? updateBannerButton;
    internal Button UpdateBannerButton => updateBannerButton!;
    internal Visibility UpdateBannerVisibility => updateBanner?.Visibility ?? Visibility.Collapsed;
    internal string UpdateBannerText => updateBannerText?.Text ?? "";

    private ManualUpdateSession UpdatesSession => manualUpdates ??= ManualUpdateSession.Create();
    private UpdateNotifications Notifications
    {
        get
        {
            if (notifications == null)
            {
                notifications = NotificationsFactoryForTests?.Invoke(UpdatesSession) ?? new UpdateNotifications(UpdatesSession, new UpdateNotificationStore());
                if (!ReferenceEquals(manualUpdates, notifications.Session))
                { manualUpdates?.Dispose(); manualUpdates = notifications.Session; }
                AttachUpdateStatus();
            }
            return notifications;
        }
    }
    private void AttachUpdateStatus()
    {
        notifications!.Changed += RefreshUpdateStatus;
        UpdatesSession.Changed += RefreshUpdateStatus;
    }
    internal void StartUpdateNotifications(UpdateNotifications? model = null)
    {
        if (model != null)
        {
            if (notifications != null) throw new InvalidOperationException("Update notifications already initialized.");
            notifications = model; manualUpdates = model.Session; AttachUpdateStatus();
        }
        notificationsStarted = true;
        Notifications.Configure(Settings.UpdateMode);
    }
    internal void ApplyUpdatePreferences()
    {
        if (notificationsStarted) Notifications.Configure(Settings.UpdateMode);
        RefreshUpdateStatus();
    }
    private UIElement BuildUpdateBanner()
    {
        var row = new DockPanel { Margin = new Thickness(10, 5, 10, 5) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        updateBannerButton = Dialogs.Button("", primary: true); updateBannerButton.Click += (_, _) => _ = DoUpdateStepAsync();
        var later = Dialogs.Button("Later"); later.Click += (_, _) => Notifications.Dismiss();
        var options = Dialogs.Button("Details"); options.Click += (_, _) => OpenUpdates();
        actions.Children.Add(updateBannerButton); actions.Children.Add(later); actions.Children.Add(options);
        DockPanel.SetDock(actions, Dock.Right); row.Children.Add(actions);
        updateBannerText = Dialogs.Note(""); updateBannerText.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(updateBannerText);
        updateBanner = new Border { Child = row, Background = Theme.Brush("Bg2"), BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(1), CornerRadius = Metrics.Now.RadiusField, Margin = new Thickness(Metrics.Now.BarInset, 8, Metrics.Now.BarInset, 0), Visibility = Visibility.Collapsed };
        return updateBanner;
    }
    private void RefreshUpdateStatus()
    {
        if (!Dispatcher.CheckAccess()) { _ = Dispatcher.InvokeAsync(RefreshUpdateStatus); return; }
        string? version = notifications?.BannerVersion;
        if (updateBanner != null)
        {
            updateBanner.Visibility = version == null || _fullScreen != null ? Visibility.Collapsed : Visibility.Visible;
            var step = version == null ? null : UpdateStepNow();
            updateBannerButton!.Content = step?.Label; updateBannerButton.IsEnabled = step?.Enabled == true;
            updateBannerText!.Text = version == null ? "" : _installWaits ? $"Fyltrix {version} installs when the file operations are finished."
                : UpdatesSession.Stage != null
                ? Settings.UpdateMode == UpdateMode.InstallOnExit ? $"Fyltrix {version} is ready to install on safe exit." : $"Fyltrix {version} is ready to install."
                : UpdatesSession.Downloading ? $"Downloading Fyltrix {version}…" : $"Fyltrix {version} is available.";
        }
        updateStatusChanged?.Invoke();
    }
    private string ReadUpdatesStatus()
    {
        var model = Notifications;
        string checkedAt = model.History.LastChecked?.ToLocalTime().ToString("g") ?? "Never";
        string available = model.History.LastAvailableVersion ?? "None recorded";
        return $"Last checked: {checkedAt}\nLast verified available version: {available}\n{UpdatesSession.Message}";
    }
}
