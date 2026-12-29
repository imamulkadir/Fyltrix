using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Everything about updates, with one button that always does the next step: check, download, install and restart, or cancel.</summary>
public sealed partial class SettingsPage
{
    internal ComboBox UpdateModeChoice { get; private set; } = null!;
    internal Button UpdateButton { get; private set; } = null!;
    internal ProgressBar UpdateProgress { get; private set; } = null!;
    internal TextBlock UpdatesStatus { get; private set; } = null!;
    internal TextBox UpdateNotes { get; private set; } = null!;

    private void BuildUpdatesPage(AppSettings settings, SettingsHost? host, List<Func<AppSettings, bool, string?>> saves)
    {
        var page = Page("Updates");
        page.Children.Add(Dialogs.Heading("Application updates"));
        page.Children.Add(Dialogs.Note($"Current version: {Diagnostics.Version}"));
        UpdatesStatus = Dialogs.Note("");
        AutomationProperties.SetLiveSetting(UpdatesStatus, AutomationLiveSetting.Polite);
        page.Children.Add(UpdatesStatus);
        UpdateProgress = new ProgressBar { Height = 6, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 4, 0, 8), Visibility = Visibility.Collapsed };
        page.Children.Add(UpdateProgress);
        UpdateButton = Dialogs.Button("Check for updates");
        UpdateButton.HorizontalAlignment = HorizontalAlignment.Left;
        UpdateButton.Margin = new Thickness(0, 4, 0, 8);
        UpdateButton.MinWidth = 160;
        UpdateButton.Click += (_, _) => { if (host?.DoUpdateStep is { } next) _ = next(); };
        page.Children.Add(UpdateButton);
        page.Children.Add(Dialogs.Note(host is { CanInstallUpdates: false }
            ? "This copy can't update itself. When there is a new version, the button opens the page where you can download it."
            : "Install and restart waits for running file operations, closes Fyltrix's windows for you and brings your tabs back."));

        var notesTitle = Dialogs.Label("");
        UpdateNotes = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 8) };
        AutomationProperties.SetLabeledBy(UpdateNotes, notesTitle);
        var notes = new StackPanel { Visibility = Visibility.Collapsed };
        notes.Children.Add(notesTitle);
        notes.Children.Add(UpdateNotes);
        page.Children.Add(notes);

        UpdateModeChoice = new ComboBox { HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 310, Margin = new Thickness(0, 8, 0, 8) };
        foreach (var (label, mode) in new[] {
            ("Manual only", UpdateMode.ManualOnly), ("Notify only (recommended)", UpdateMode.NotifyOnly),
            ("Automatic download, manual installation", UpdateMode.DownloadAutomatically), ("Automatic download and install on exit", UpdateMode.InstallOnExit) })
            UpdateModeChoice.Items.Add(new ComboBoxItem { Content = label, Tag = mode });
        var selected = Enum.IsDefined(settings.UpdateMode) ? settings.UpdateMode : ApplicationDefaults.Updates;
        UpdateModeChoice.SelectedItem = UpdateModeChoice.Items.OfType<ComboBoxItem>().Single(item => (UpdateMode)item.Tag == selected);
        page.Children.Add(Dialogs.Field("Update mode", UpdateModeChoice));
        page.Children.Add(Dialogs.Note("Checks run shortly after startup, then every six hours. Automatic downloads need an update-enabled installation. Install on exit applies a verified download only when you close the last Fyltrix window, without restarting. Busy work, tools, sharing or automation postpone it."));

        void Refresh()
        {
            if (!Dispatcher.CheckAccess()) { _ = Dispatcher.InvokeAsync(Refresh); return; }
            UpdatesStatus.Text = host?.ReadUpdateStatus?.Invoke() ?? "No update check has been performed in this window.";
            var step = host?.ReadUpdateStep?.Invoke() ?? new UpdateStep("Check for updates", Enabled: false);
            UpdateButton.Content = step.Label;
            UpdateButton.IsEnabled = step.Enabled;
            UpdateButton.Background = Theme.Brush(step.Primary ? "Sel" : "Bg3");
            UpdateProgress.Visibility = step.Running ? Visibility.Visible : Visibility.Collapsed;
            UpdateProgress.IsIndeterminate = step.Running && step.Progress == null;
            UpdateProgress.Value = step.Progress ?? 0;
            var (version, text) = host?.ReadUpdateNotes?.Invoke() ?? (null, "");
            notes.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            notesTitle.Text = $"What's new in {version}";
            if (UpdateNotes.Text != text) UpdateNotes.Text = text; // keeps the place while a download reports its progress
        }
        host?.SubscribeUpdateStatus?.Invoke(Refresh);
        Closed += () => host?.UnsubscribeUpdateStatus?.Invoke(Refresh);
        Refresh();
        Track("Update mode", UpdateModeChoice, s => Enum.IsDefined(s.UpdateMode) ? s.UpdateMode : ApplicationDefaults.Updates);
        saves.Add((s, _) => { s.UpdateMode = (UpdateMode)((ComboBoxItem)UpdateModeChoice.SelectedItem).Tag; return null; });
    }
}
