using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fyltrix.Core;
using Fyltrix.UI;
using Fyltrix.Updates;

namespace Fyltrix.Tests;

/// <summary>Install and restart closes Fyltrix's own windows (Settings, tools) after the user's confirmation, honours the
/// Settings Save/Cancel contract, and keeps every existing safeguard. The synthetic layout never matches the test host, so a
/// request that gets past the window and work checks ends at the "running installation changed" refusal: nothing is handed
/// over, started or installed.</summary>
[Collection("UI")]
public sealed class UpdateLifecycleTests
{
    private const string PastWindowChecks = "running installation changed";

    [Fact]
    public void Install_with_Settings_open_saves_when_chosen_and_closes_the_other_windows() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window");
        string folder = t.Dir("start-here"); settings.StartupFolderBox.Text = folder;
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallWithSettingsForTest = () => true;
        Assert.Equal("Close other Fyltrix dialogs and tool windows first.", owner.UpdateCloseProblem()); // the reported refusal

        Install(dialog);

        Assert.False(settings.IsLoaded); Assert.False(tool.IsLoaded); Assert.False(dialog.IsLoaded);
        Assert.Equal(folder, AppSettings.Load().StartupFolder);
        Assert.True(owner.IsLoaded); Assert.Contains(PastWindowChecks, session.Message);
        Assert.False(owner.UpdateWorkerRunning); Assert.True(session.CanInstall);
        Assert.False(File.Exists(Path.Combine(session.Stage!.Directory, UpdateHandover.RequestName)));
        CloseUpdates(owner);
    });

    [Fact]
    public void Install_without_saving_closes_Settings_and_leaves_preferences_unchanged() => WithReady((t, owner, session) =>
    {
        owner.Settings.StartupFolder = ""; owner.Settings.Save();
        var settings = OpenSettings(owner); settings.StartupFolderBox.Text = t.Dir("not-saved");
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallWithSettingsForTest = () => false;

        Install(dialog);

        Assert.False(settings.IsLoaded);
        Assert.Equal("", owner.Settings.StartupFolder); Assert.Equal("", AppSettings.Load().StartupFolder);
        Assert.Contains(PastWindowChecks, session.Message);
        CloseUpdates(owner);
    });

    [Fact]
    public void Cancelling_the_Settings_question_changes_nothing() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window");
        settings.StartupFolderBox.Text = t.Dir("changed");
        var dialog = OpenUpdates(owner, session); string before = session.Message; int asked = 0;
        dialog.ConfirmInstallWithSettingsForTest = () => { asked++; return null; };
        dialog.ConfirmInstallForTest = () => throw new InvalidOperationException("With unsaved settings, the Settings question is the confirmation.");

        Install(dialog);

        Assert.Equal(1, asked); Assert.True(settings.IsLoaded); Assert.True(tool.IsLoaded); Assert.True(dialog.IsLoaded);
        Assert.True(dialog.InstallButton.IsEnabled); Assert.Equal(before, session.Message);
        settings.CloseWithoutAsking = true; settings.Close(); tool.Close(); dialog.Close();
    });

    [Fact]
    public void Settings_that_cannot_be_saved_keep_every_window_open() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window");
        settings.StartupFolderBox.Text = Path.Combine(t.Path, "missing-folder");
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallWithSettingsForTest = () => true;

        Install(dialog);

        Assert.True(settings.IsLoaded); Assert.True(tool.IsLoaded); Assert.True(dialog.IsLoaded); Assert.True(dialog.InstallButton.IsEnabled);
        Assert.Contains("Settings could not be saved", session.Message);
        Assert.NotEqual(Path.Combine(t.Path, "missing-folder"), AppSettings.Load().StartupFolder);
        settings.CloseWithoutAsking = true; settings.Close(); tool.Close(); dialog.Close();
    });

    [Fact]
    public void Without_Settings_the_existing_confirmation_closes_tool_windows() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Compare"); var other = OpenTool(owner, "Quick View");
        var dialog = OpenUpdates(owner, session); int confirmed = 0;
        dialog.ConfirmInstallForTest = () => { confirmed++; return true; };
        dialog.ConfirmInstallWithSettingsForTest = () => throw new InvalidOperationException("Settings is not open.");

        Install(dialog);

        Assert.Equal(1, confirmed); Assert.False(tool.IsLoaded); Assert.False(other.IsLoaded);
        Assert.Contains(PastWindowChecks, session.Message);
        CloseUpdates(owner);
    });

    [Fact]
    public void Declining_the_confirmation_closes_nothing() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Compare");
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallForTest = () => false;
        Install(dialog);
        Assert.True(tool.IsLoaded); Assert.True(dialog.IsLoaded); Assert.True(dialog.InstallButton.IsEnabled);
        tool.Close(); dialog.Close();
    });

    [Fact]
    public void Active_work_is_explained_and_no_window_is_closed() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); settings.StartupFolderBox.Text = t.Dir("changed"); var tool = OpenTool(owner, "Tool window");
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallWithSettingsForTest = () => true;
        using var release = new ManualResetEventSlim(); bool cancelled = false;
        var job = JobWindow.RunAsync(owner, "Isolated short job", (_, ct) => { release.Wait(); cancelled = ct.IsCancellationRequested; });
        try
        {
            Install(dialog);
            Assert.Equal("Wait for file operations to finish.", session.Message);
            Assert.True(settings.IsLoaded); Assert.True(tool.IsLoaded); Assert.True(dialog.IsLoaded); Assert.True(JobWindow.RunningCount > 0);
        }
        finally { release.Set(); }
        Sta.WaitUntil(() => job.IsCompleted, "job completion"); job.GetAwaiter().GetResult(); Assert.False(cancelled);

        owner.Settings.AutomationEnabled = true;
        Install(dialog);
        Assert.Equal("Turn off automation before preparing an update.", session.Message);
        Assert.True(owner.Settings.AutomationEnabled); Assert.True(settings.IsLoaded); Assert.True(tool.IsLoaded);
        owner.Settings.AutomationEnabled = false;
        settings.CloseWithoutAsking = true; settings.Close(); tool.Close(); dialog.Close();
    });

    [Fact]
    public void Unsaved_image_edits_are_kept_and_explained() => WithReady((t, owner, session) =>
    {
        MediaFixtures.Png(t["pic.png"], MediaFixtures.Marker(64, 32));
        var editor = new ImageToolsWindow(owner, t["pic.png"]); Sta.ShowOffscreen(editor);
        Sta.WaitUntil(() => editor.Current != null, "image load");
        Assert.False(editor.HasUnsavedEdits);
        editor.Apply(b => new TransformedBitmap(b, new RotateTransform(90)));
        Assert.True(editor.HasUnsavedEdits);
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallForTest = () => true;

        Install(dialog);

        Assert.True(editor.IsLoaded); Assert.True(editor.HasUnsavedEdits); Assert.True(dialog.IsLoaded);
        Assert.Contains("image editor has unsaved changes", session.Message);
        var saved = editor.SaveAsync(); Sta.WaitUntil(() => saved.IsCompleted, "image save");
        Assert.NotNull(saved.GetAwaiter().GetResult()); Assert.False(editor.HasUnsavedEdits);
        editor.Close(); dialog.Close();
    });

    [Fact]
    public void A_window_that_refuses_to_close_stops_the_update_and_main_stays_open() => WithReady((t, owner, session) =>
    {
        var stubborn = OpenTool(owner, "Stubborn tool"); CancelEventHandler veto = (_, e) => e.Cancel = true; stubborn.Closing += veto;
        var dialog = OpenUpdates(owner, session); dialog.ConfirmInstallForTest = () => true;

        Install(dialog);

        Assert.True(stubborn.IsLoaded); Assert.True(owner.IsLoaded); Assert.True(dialog.IsLoaded);
        Assert.Contains("'Stubborn tool' is still open", session.Message);
        stubborn.Closing -= veto; stubborn.Close(); dialog.Close();
    });

    [Fact]
    public void Coordinated_close_does_not_weaken_the_strict_update_close() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Tool window");
        Assert.False(owner.TryCloseForUpdate()); Assert.True(tool.IsLoaded); Assert.True(owner.IsLoaded); // unchanged contract
        var close = owner.CloseWindowsForUpdateAsync(null, null); Sta.WaitUntil(() => close.IsCompleted, "close windows");
        Assert.True(close.Result == null, close.Result); Assert.False(tool.IsLoaded);
        var settings = OpenSettings(owner); settings.StartupFolderBox.Text = t.Dir("changed");
        close = owner.CloseWindowsForUpdateAsync(null, null); Sta.WaitUntil(() => close.IsCompleted, "close windows");
        Assert.Contains("unsaved changes", close.Result); Assert.True(settings.IsOpen); // no choice, no silent discard
        settings.StartupFolderBox.Text = "Desktop";
        close = owner.CloseWindowsForUpdateAsync(null, null); Sta.WaitUntil(() => close.IsCompleted, "close windows");
        Assert.True(close.Result == null, close.Result); Assert.False(settings.IsOpen); // nothing to lose: closed without a question
    });

    private static SettingsPage OpenSettings(MainWindow owner)
    {
        var settings = owner.OpenSettings("Navigation"); Sta.DoEvents(50);
        return settings;
    }
    private static Window OpenTool(MainWindow owner, string title)
    {
        var tool = new Window { Owner = owner, Title = title, Width = 200, Height = 120 }; Sta.ShowOffscreen(tool);
        return tool;
    }
    private static UpdateWindow OpenUpdates(MainWindow owner, ManualUpdateSession session)
    {
        owner.PresentUpdatesForTest = Sta.ShowOffscreen;
        var dialog = owner.OpenUpdates(session); Assert.True(dialog.InstallButton.IsEnabled, $"{session.CanInstall} {owner.UpdateWorkerRunning} {session.Message} {owner.UpdateWorkProblem()} jobs={JobWindow.RunningCount} work={UpdateWork.RunningCount}");
        return dialog;
    }
    private static void Install(UpdateWindow dialog)
    {
        var install = dialog.InstallAsync(); Sta.WaitUntil(() => install.IsCompleted, "install request"); install.GetAwaiter().GetResult();
        Sta.DoEvents(50);
    }
    private static void CloseUpdates(MainWindow owner)
    { foreach (var w in owner.OwnedWindows.OfType<UpdateWindow>().ToList()) w.Close(); }

    private static void WithReady(Action<TempDir, MainWindow, ManualUpdateSession> check)
    {
        using var temp = new TempDir(); temp.File("file.txt", "fixture"); using var feed = new AutomaticDownloadTests.Feed(temp);
        Sta.Run(() =>
        {
            var owner = MainWindowUiTests.OpenWindow(temp, temp.Path); owner.Settings.ConfirmCloseTabs = false;
            using var session = feed.Session();
            try
            {
                owner.Settings.UpdateMode = UpdateMode.ManualOnly;
                var checkTask = session.CheckAsync(); Sta.WaitUntil(() => checkTask.IsCompleted, "update check");
                var download = session.DownloadAsync(); Sta.WaitUntil(() => download.IsCompleted && session.CanInstall, "verified ready package");
                // The main window keeps one update session (Settings' Updates page uses it too): make it this ready one.
                owner.PresentUpdatesForTest = Sta.ShowOffscreen; owner.OpenUpdates(session).Close();
                check(temp, owner, session);
            }
            finally
            {
                foreach (var w in owner.OwnedWindows.OfType<Window>().ToList()) w.Close();
                owner.Settings.AutomationEnabled = false;
                if (owner.IsLoaded) owner.Close();
            }
        });
    }
}
