using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fyltrix.Core;
using Fyltrix.Core.Sharing;
using Fyltrix.UI;
using Fyltrix.Updates;

namespace Fyltrix.Tests;

/// <summary>Install and restart closes Fyltrix's own windows (Settings, tools) by itself, asks only about unsaved
/// settings and active shares, waits for file work, and keeps every existing safeguard. The synthetic layout never matches the test host, so a
/// request that gets past the window and work checks ends at the "running installation changed" refusal: nothing is handed
/// over, started or installed.</summary>
[Collection("UI")]
public sealed class UpdateLifecycleTests
{
    private const string PastWindowChecks = "running installation changed";

    [Fact]
    public void Install_saves_Settings_when_chosen_and_closes_the_tools() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window");
        string folder = t.Dir("start-here"); settings.StartupFolderBox.Text = folder;
        (bool Unsaved, int Shares)? asked = null; owner.AskBeforeInstallForTest = q => { asked = q; return true; };
        Install(owner);
        Assert.Equal((true, 0), asked); Assert.False(tool.IsLoaded); Assert.Equal(folder, AppSettings.Load().StartupFolder);
        Assert.True(owner.IsLoaded); Assert.Contains(PastWindowChecks, session.Message);
        Assert.False(owner.UpdateWorkerRunning); Assert.True(session.CanInstall);
        Assert.False(File.Exists(Path.Combine(session.Stage!.Directory, UpdateHandover.RequestName)));
        Assert.Same(settings, owner.SettingsTab); Assert.Contains(PastWindowChecks, settings.UpdatesStatus.Text); // it can say why
        Assert.Equal("Install and restart", settings.UpdateButton.Content); Assert.False(settings.CloseWithoutAsking);
    });

    [Fact]
    public void Install_without_saving_leaves_preferences_unchanged() => WithReady((t, owner, session) =>
    {
        owner.Settings.StartupFolder = ""; owner.Settings.Save();
        var settings = OpenSettings(owner); settings.StartupFolderBox.Text = t.Dir("not-saved");
        owner.AskBeforeInstallForTest = _ => false;
        Install(owner);
        Assert.Equal("", owner.Settings.StartupFolder); Assert.Equal("", AppSettings.Load().StartupFolder);
        Assert.Contains(PastWindowChecks, session.Message);
        Assert.NotEmpty(settings.UnsavedChanges); // nothing was installed, so what was typed is still there
        settings.CloseWithoutAsking = true; settings.Close();
    });

    [Fact]
    public void Cancelling_the_question_changes_nothing() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window"); settings.StartupFolderBox.Text = t.Dir("changed");
        int asked = 0; owner.AskBeforeInstallForTest = _ => { asked++; return null; };
        Install(owner);
        Assert.Equal(1, asked); Assert.True(settings.IsOpen); Assert.True(tool.IsLoaded); Assert.Equal("Install and restart", owner.UpdateStepNow().Label);
        settings.CloseWithoutAsking = true; settings.Close(); tool.Close();
    });

    [Fact]
    public void Settings_that_cannot_be_saved_keep_every_window_open() => WithReady((t, owner, session) =>
    {
        var settings = OpenSettings(owner); var tool = OpenTool(owner, "Tool window");
        settings.StartupFolderBox.Text = Path.Combine(t.Path, "missing-folder"); owner.AskBeforeInstallForTest = _ => true;
        Install(owner);
        Assert.True(settings.IsOpen); Assert.True(tool.IsLoaded); Assert.Contains("Settings could not be saved", session.Message);
        Assert.NotEqual(Path.Combine(t.Path, "missing-folder"), AppSettings.Load().StartupFolder);
        settings.CloseWithoutAsking = true; settings.Close(); tool.Close();
    });

    [Fact]
    public void With_nothing_to_decide_nothing_is_asked() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Compare"); var other = OpenTool(owner, "Quick View"); OpenSettings(owner);
        owner.OpenNewTab(); owner.Settings.ConfirmCloseTabs = true;
        owner.AskBeforeInstallForTest = _ => throw new InvalidOperationException("Nothing to decide.");
        Install(owner);
        Assert.False(tool.IsLoaded); Assert.False(other.IsLoaded); Assert.Contains(PastWindowChecks, session.Message);
        owner.Settings.ConfirmCloseTabs = false;
    });

    [Fact]
    public void It_waits_for_running_file_work_and_then_goes_on_by_itself() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Tool window");
        using var release = new ManualResetEventSlim(); bool cancelled = false;
        var job = JobWindow.RunAsync(owner, "Isolated short job", (_, ct) => { release.Wait(); cancelled = ct.IsCancellationRequested; });
        Task install;
        try
        {
            install = owner.InstallAndRestartAsync(); Sta.WaitUntil(() => owner.InstallWaits, "waiting"); Sta.DoEvents(100);
            Assert.True(tool.IsLoaded); Assert.Equal("Cancel", owner.UpdateStepNow().Label); Assert.Contains("as soon as", session.Message);
            Assert.False(install.IsCompleted); Assert.True(JobWindow.RunningCount > 0);
        }
        finally { release.Set(); }
        Sta.WaitUntil(() => install.IsCompleted, "install after the job"); job.GetAwaiter().GetResult();
        Assert.False(cancelled); Assert.False(tool.IsLoaded); Assert.Contains(PastWindowChecks, session.Message);
    });

    [Fact]
    public void Waiting_can_be_cancelled_and_leaves_everything_as_it_is() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Tool window"); using var work = UpdateWork.Track();
        var install = owner.InstallAndRestartAsync(); Sta.WaitUntil(() => owner.InstallWaits, "waiting");
        _ = owner.DoUpdateStepAsync(); Sta.WaitUntil(() => install.IsCompleted, "cancelled");
        Assert.True(tool.IsLoaded); Assert.True(session.CanInstall); Assert.Equal("Install and restart", owner.UpdateStepNow().Label);
        Assert.Contains("Nothing was installed", session.Message); tool.Close();
    });

    [Fact]
    public void Automation_pauses_for_the_update_and_goes_on_when_nothing_was_installed() => WithReady((t, owner, session) =>
    {
        owner.Settings.AutomationEnabled = true; owner.Settings.Save(); owner.ShowOtherCopies();
        Sta.WaitUntil(() => owner.AutomationRunsForTest, "automation runs"); var before = owner.AutomationForTest;
        Assert.Equal("Turn off automation before preparing an update.", owner.UpdateCloseProblem()); // the strict close stays as it was
        Install(owner);
        Assert.Contains(PastWindowChecks, session.Message); Assert.True(owner.Settings.AutomationEnabled);
        Assert.True(owner.AutomationRunsForTest); Assert.NotSame(before, owner.AutomationForTest);
        owner.Settings.AutomationEnabled = false; owner.Settings.Save(); owner.ShowOtherCopies();
    });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Active_shares_end_only_when_agreed(bool agreed) => WithReady((t, owner, session) =>
    {
        owner.NoTrayForTest = true; owner.CloseChoiceForTest = () => "stop";
        var share = ShareHost.Current.Start([t["file.txt"]], new ShareOptions()); (bool, int)? asked = null;
        try
        {
            owner.AskBeforeInstallForTest = q => { asked = q; return agreed ? false : null; };
            Install(owner);
            Assert.Equal((false, 1), asked); Assert.Equal(agreed ? ShareState.Stopped : ShareState.Active, share.State);
        }
        finally { ShareHost.Current.Stop(share); }
    });

    [Fact]
    public void Unsaved_image_edits_are_kept_and_explained() => WithReady((t, owner, session) =>
    {
        MediaFixtures.Png(t["pic.png"], MediaFixtures.Marker(64, 32));
        var editor = new ImageToolsWindow(owner, t["pic.png"]); Sta.ShowOffscreen(editor);
        Sta.WaitUntil(() => editor.Current != null, "image load");
        editor.Apply(b => new TransformedBitmap(b, new RotateTransform(90))); Assert.True(editor.HasUnsavedEdits);
        Install(owner);
        Assert.True(editor.IsLoaded); Assert.True(editor.HasUnsavedEdits); Assert.Contains("image editor has unsaved changes", session.Message);
        var saved = editor.SaveAsync(); Sta.WaitUntil(() => saved.IsCompleted, "image save");
        Assert.NotNull(saved.GetAwaiter().GetResult()); Assert.False(editor.HasUnsavedEdits);
        editor.Close();
    });

    [Fact]
    public void A_window_that_refuses_to_close_stops_the_update_and_main_stays_open() => WithReady((t, owner, session) =>
    {
        var stubborn = OpenTool(owner, "Stubborn tool"); CancelEventHandler veto = (_, e) => e.Cancel = true; stubborn.Closing += veto;
        Install(owner);
        Assert.True(stubborn.IsLoaded); Assert.True(owner.IsLoaded); Assert.Contains("'Stubborn tool' is still open", session.Message);
        stubborn.Closing -= veto; stubborn.Close();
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
        settings.CloseWithoutAsking = true; settings.Close();
    });

    // ------------------------------------------------------------------ several windows, and the tabs afterwards

    [Fact]
    public void Another_window_that_does_not_answer_stops_the_update_before_anything_closes() => WithReady((t, owner, session) =>
    {
        var tool = OpenTool(owner, "Tool window");
        CopyLink.OthersForTest = () => new[] { Environment.ProcessId }; // runs, but nobody answers for it
        try { Install(owner); }
        finally { CopyLink.OthersForTest = null; }
        Assert.True(tool.IsLoaded); Assert.Contains("can't be closed from here", session.Message); tool.Close();
    });

    [Fact]
    public void Another_window_is_asked_closed_and_its_tabs_come_here_when_nothing_was_installed() => WithReady((t, owner, session) =>
    {
        // a process number that no program has: for the update the copy is gone once it has closed
        const int number = int.MaxValue - 7; var there = t.Dir("in-the-other-window"); var second = t.Dir("beside");
        int before = owner.CopyStateNow().Tabs.Count; bool saved = false; var questions = new List<string>();
        var state = new CopyState { Shares = 0, UnsavedSettings = true, Tabs = { new KeptTab(there, second, false), new KeptTab(t.Path, null, false) } };
        CopyLink.OthersForTest = () => questions.Contains("update-close save") ? [] : [number];
        using var link = CopyLink.Listen(number, q => { lock (questions) questions.Add(q); return Task.FromResult((System.Text.Json.JsonSerializer.Serialize(state), (Action?)(() => saved = q.EndsWith("save")))); });
        try { owner.AskBeforeInstallForTest = q => q == (true, 0) ? true : throw new InvalidOperationException(); Install(owner); }
        finally { CopyLink.OthersForTest = null; }
        Assert.Equal("update-close save", questions[^1]); Sta.WaitUntil(() => saved, "it closes after its answer arrived");
        Assert.Contains(PastWindowChecks, session.Message);
        var tabs = owner.CopyStateNow().Tabs;
        Assert.Equal(before + 1, tabs.Count); Assert.Equal((there, second), (tabs[^1].Path, tabs[^1].Second)); // not the folder that was open here too
    });

    [Fact]
    public void A_window_answers_another_copy_and_closes_when_asked_to()
    {
        using var temp = new TempDir(); temp.File("file.txt", "fixture");
        Sta.Run(() =>
        {
            const int number = int.MaxValue - 8;
            var w = MainWindowUiTests.OpenWindow(temp, temp.Path); w.OpenNewTab(); w.Settings.ConfirmCloseTabs = true; bool closed = false; w.Closed += (_, _) => closed = true;
            w.ConfirmForTest = _ => throw new InvalidOperationException("The tabs come back, so nothing is asked.");
            w.AnswerOtherCopies(number);
            CopyState Ask(string q)
            {
                var ask = Task.Run(() => CopyLink.AskAsync(number, q)); Sta.WaitUntil(() => ask.IsCompleted, q);
                return System.Text.Json.JsonSerializer.Deserialize<CopyState>(ask.Result!)!;
            }
            try
            {
                var tool = OpenTool(w, "Tool window");
                int tabs = w.CopyStateNow().Tabs.Count;
                Assert.Equal((tabs, false, true), (Ask("update?").Tabs.Count, Ask("update?").Busy, Ask("update?").Regular)); Assert.True(tool.IsLoaded);
                Assert.NotNull(Ask("something else").Problem);
                using (UpdateWork.Track()) { Assert.True(Ask("update?").Busy); Assert.NotNull(Ask("update-close").Problem); }
                Sta.DoEvents(50); Assert.False(closed); Assert.True(tool.IsLoaded);
                var last = Ask("update-close"); Assert.Null(last.Problem); Assert.Equal(tabs, last.Tabs.Count);
                Sta.WaitUntil(() => closed, "closed for the update"); Assert.False(tool.IsLoaded);
            }
            finally { w.Settings.ConfirmCloseTabs = false; if (!closed) w.Close(); }
        });
    }

    [Fact]
    public void The_start_program_of_an_installed_copy_is_not_another_window()
    {
        using var t = new TempDir(); t.File("Fyltrix/UPDATE_PROTOCOL"); t.File("Fyltrix/current.json"); t.File("Fyltrix/app-0.1.18/Fyltrix.exe"); t.File("portable/Fyltrix.exe");
        Assert.True(CopyLink.IsLauncher(t["Fyltrix/Fyltrix.exe"])); // it waits for its window, and never answers
        Assert.False(CopyLink.IsLauncher(t["Fyltrix/app-0.1.18/Fyltrix.exe"])); Assert.False(CopyLink.IsLauncher(t["portable/Fyltrix.exe"]));
        using var own = System.Diagnostics.Process.GetCurrentProcess(); Assert.False(CopyLink.IsLauncher(own));
    }

    [Fact]
    public void Tabs_of_all_windows_come_together_once_with_pins_first()
    {
        static CopyState State(bool regular, int active, params (string Path, bool Pinned)[] tabs) => new() { Regular = regular, Active = active, Tabs = tabs.Select(x => new KeptTab(x.Path, null, x.Pinned)).ToList() };
        var normal = State(true, 1, (@"C:\Pinned", true), (@"C:\A", false)); var moved = State(false, 0, (@"C:\B", false));
        var (tabs, active) = MainWindow.TabsTogether(moved, [normal]); // the update was started in the moved window
        Assert.Equal([@"C:\Pinned", @"C:\A", @"C:\B"], tabs.Select(x => x.Path)); Assert.Equal(2, active);
        (tabs, active) = MainWindow.TabsTogether(normal, [moved, State(true, 0, (@"c:\pinned", true), (@"C:\C", true))]);
        Assert.Equal(1, tabs.Count(x => x.Pinned)); Assert.Equal(1, active); Assert.Equal(4, tabs.Count);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void After_an_update_every_tab_opens_once_even_when_tabs_are_not_kept(bool update)
    {
        using var temp = new TempDir(); temp.File("file.txt", "fixture"); string a = temp.Dir("a"), b = temp.Dir("b");
        Sta.Run(() =>
        {
            var first = MainWindowUiTests.OpenWindow(temp, temp.Path); first.Settings.ConfirmCloseTabs = false; first.Close();
            var settings = AppSettings.Load(); settings.RestoreTabs = false; settings.OpenTabs = [a, b]; settings.ActiveTab = 1; settings.StartupFolder = temp.Path; settings.TabsAfterUpdate = update; settings.Save();
            var w = new MainWindow(AppSettings.Load(), null); Sta.ShowOffscreen(w); Sta.DoEvents(100);
            try
            {
                Assert.Equal(update ? [a, b] : new[] { temp.Path }, w.CopyStateNow().Tabs.Select(x => x.Path));
                Assert.Equal(update ? 1 : 0, w.CopyStateNow().Active); Assert.False(AppSettings.Load().TabsAfterUpdate);
            }
            finally { w.Settings.ConfirmCloseTabs = false; w.Close(); }
        });
    }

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
    private static void Install(MainWindow owner)
    {
        Assert.Equal("Install and restart", owner.UpdateStepNow().Label);
        var install = owner.InstallAndRestartAsync(); Sta.WaitUntil(() => install.IsCompleted, "install request"); install.GetAwaiter().GetResult();
        Sta.DoEvents(50);
    }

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
                owner.OpenUpdates(session).Close();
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
