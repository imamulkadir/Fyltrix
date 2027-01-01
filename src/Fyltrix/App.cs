using System.Windows;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.UI;
using Fyltrix.Launcher;
using Fyltrix.Updates;

namespace Fyltrix;

public sealed class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] is UpdateWorker.ApplyArgument or UpdateWorker.RecoverArgument)
        {
            if (!TryWorkerOptions(args, out bool notify, out bool restart)) { Environment.ExitCode = 2; return; }
            Environment.ExitCode = UpdateWorker.RunAsync(args[1], args[2], args[0] == UpdateWorker.RecoverArgument, restart).GetAwaiter().GetResult();
            if (notify && Environment.ExitCode != 0)
            {
                try
                {
                    string stage = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(args[1]))!;
                    if (ApprovedUpdateNotification(stage, args[2]))
                        MessageBox.Show("The update was not completed. Your saved settings were not reset. Restart Fyltrix normally; if startup requests recovery, follow docs/APPLY_AND_RECOVERY.md.\n\nUpdate details: " + stage,
                            "Fyltrix update", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { }
            }
            return;
        }
        // Started by a browser for its add-on: answers through standard input and output, and has no window.
        if (Core.Browser.BrowserHost.IsStart(args)) { Core.Browser.BrowserHost.Run(); return; }
        // Before WPF creates any HWND; helper worker modes above never become the desktop application.
        TaskbarIdentity.InitializeProcess();
        TrialConnection? trial;
        IDisposable? startup = null;
        try
        {
            trial = TrialConnection.Connect(AppContext.BaseDirectory);
            if (trial == null && UpdateProtocol.PayloadRoot(AppContext.BaseDirectory) is { } root)
            {
                startup = UpdateProtocol.EnterShared(root);
                if (UpdateProtocol.Supported(root) && ReleaseLayout.Resolve(root)?.Executable.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) != true)
                    throw new System.IO.IOException("This payload is not the selected version.");
            }
            if (trial != null)
            {
                var core = trial.Version.Split('-')[0].Split('.').Select(int.Parse).ToArray();
                var binary = typeof(App).Assembly.GetName().Version!;
                if (binary.Major != core[0] || binary.Minor != core[1] || binary.Build != core[2]) throw new System.IO.IOException("Trial binary version mismatch.");
                AppSettings.Folder = trial.Profile;
                Preview.PreviewPane.WebDataFolder = System.IO.Path.Combine(trial.Cache, "WebView2");
                Core.Media.ThumbnailService.DiskCacheFolder = System.IO.Path.Combine(trial.Cache, "Thumbs");
                Core.Archives.ArchiveBrowser.SetTrialCache(System.IO.Path.Combine(trial.Cache, "Archives"));
                UI.MainWindow.ClipboardFactory = () => new TrialClipboard();
            }
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException)
        { startup?.Dispose(); Environment.ExitCode = 4; return; }
        using var startupLease = startup;
        using var trialLease = trial;
        // a tab that another window hands over; when it is gone, that window kept it
        MovedTab? moved = null;
        if (trial == null && args is [MovedTab.Argument, var movedFile] && (moved = MovedTab.Read(movedFile)) == null) return;
        // A folder opened by Windows or another program: an open window takes it.
        string? opened = null;
        if (trial == null && FolderApp.IsRequest(args, out var asked, out bool chosen))
        {
            opened = asked;
            if (!chosen && ExplorerWindow.Keeps(asked)) return; // double-clicked inside File Explorer
            if (Fyltrix.UI.MainWindow.GiveToOpenWindow(asked)) return;
            args = new[] { asked };
        }
        else if (trial == null && args.Length == 0 && Fyltrix.UI.MainWindow.BringBackDownloading()) return;
        // One-time copy of settings from the former %AppData%\FileLens folder into %AppData%\Fyltrix. Only for a normal start
        // on the default profile: never for update trials (they run on a snapshot) or when a test/hook chose another folder.
        if (trial == null && string.Equals(AppSettings.Folder, DataFolders.Roaming, StringComparison.OrdinalIgnoreCase))
        {
            var notes = new List<string>();
            AppSettings.Folder = DataFolders.MigrateRoaming(DataFolders.Roaming, DataFolders.LegacyRoaming, notes.Add);
            foreach (var note in notes) Diagnostics.Info("Profile", note);
        }
        // Anything that would end the process is written to a crash report first (native faults included,
        // when the runtime surfaces them as SEHException on the way out).
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) Diagnostics.Crash(e.IsTerminating ? "Unhandled (fatal)" : "Unhandled", ex);
        };
        // A faulted fire-and-forget task must not go unnoticed (or, with stricter settings, end the process).
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Diagnostics.Log("Background task", e.Exception);
            e.SetObserved();
        };

        // The window is built before app.Run() starts the message loop; awaits during construction (folder listings, the
        // preview) must come back to the UI thread, so WPF's synchronisation context goes in first. (It used to be installed
        // as a side effect of creating a WinForms control in the preview pane, which is now made only when needed.)
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var app = new App { ShutdownMode = ShutdownMode.OnMainWindowClose };
        if (trial == null) app.DispatcherUnhandledException += OnUnhandled;
        else app.DispatcherUnhandledException += (_, e) => { e.Handled = true; app.Shutdown(4); };
        AppSettings settings;
        try { settings = trial == null ? AppSettings.Load() : AppSettings.LoadForUpdateTrial(); }
        catch { Environment.ExitCode = 4; return; }
        if (trial != null) { settings.AutomationEnabled = false; settings.ConfirmCloseTabs = false; }
        Metrics.Use(settings.Density, settings.TextSize);
        Theme.Use(settings.Theme, settings.Colour);
        Theme.Apply(app);
        var window = new MainWindow(settings, moved == null && args.Length > 0 ? args[0] : null, moved);
        app.MainWindow = window;
        if (trial == null && !Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests && !TaskbarIdentity.Current.Id.Contains(".Development."))
        {
            window.FolderApp = new FolderApp(TaskbarIdentity.Current.Launcher);
            try { if (window.FolderApp.Repair()) Diagnostics.Info("Default file manager", "the entries follow this copy"); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException) { Diagnostics.Log("Default file manager", ex); }
        }
        app.SessionEnding += (_, _) => window.SuppressExitUpdateForShutdown();
        if (trial != null)
        {
            window.ShowActivated = false; window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.Manual; window.WindowState = WindowState.Normal;
            window.Left = -32000; window.Top = -32000;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            bool sent = false;
            timer.Tick += async (_, _) =>
            {
                if (sent || window.View?.StartupListingReady != true) return;
                sent = true; timer.Stop();
                try
                {
                    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(75));
                    await trial.ConfirmAndWaitForCloseAsync(deadline.Token);
                    window.Close();
                }
                catch { app.Shutdown(4); }
            };
            timer.Start();
        }
        if (moved != null && !window.WaitUntilLetGo(moved)) return; // the tab stayed where it was
        window.Show();
        moved?.Arrived();
        if (opened != null) window.TakeFilesToSelect(opened);
        if (trial == null) { window.FollowOtherCopies(); window.AnswerOtherCopies(); if (!Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests) { window.KeepDownloads(); window.FollowBrowsers(); } if (!Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests) window.StartSearchIndex(TimeSpan.FromSeconds(3)); }
        if (trial == null) window.MakeStandIn();
        if (startup != null && !Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests) window.RemoveOldVersions(TimeSpan.FromSeconds(45));
        if (trial == null && settings.LoadProblem is { } settingsProblem)
            _ = window.Dispatcher.BeginInvoke(() => Dialogs.Error(window, "Settings", settingsProblem));
        if (trial == null && moved == null && !Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests) window.StartUpdateNotifications(); // the window it came from does
        if (trial == null && !Fyltrix.UI.MainWindow.SuppressAutomaticChecksForTests) TaskbarIdentity.KeepLogoCurrent(window);
        app.Run();
    }

    internal static bool TryWorkerOptions(string[] args, out bool notify, out bool restart)
    {
        notify = false; restart = true;
        if (args.Length is < 3 or > 5 || args[0] is not (UpdateWorker.ApplyArgument or UpdateWorker.RecoverArgument)) return false;
        var flags = args.Skip(3).ToHashSet(StringComparer.Ordinal);
        if (flags.Count != args.Length - 3 || flags.Any(flag => flag is not ("--notify" or "--no-restart"))) return false;
        notify = flags.Contains("--notify"); restart = !flags.Contains("--no-restart"); return true;
    }
    internal static bool ApprovedUpdateNotification(string stage, string token)
    {
        if (!Guid.TryParseExact(token, "N", out _)) return false;
        try
        {
            using var file = System.IO.File.OpenRead(System.IO.Path.Combine(stage, "close-approved"));
            Span<byte> data = stackalloc byte[33]; int count = file.ReadAtLeast(data, data.Length, false);
            return count == 32 && System.Text.Encoding.ASCII.GetString(data[..count]) == token;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private sealed class TrialClipboard : IFileClipboard
    {
        public IDataObject? Read() => null;
        public System.Windows.Media.Imaging.BitmapSource? ReadImage() => null;
        public void Write(IDataObject data) => throw new InvalidOperationException("Clipboard is disabled during update health checks.");
        public void Clear() => throw new InvalidOperationException("Clipboard is disabled during update health checks.");
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Diagnostics.Log("UI", e.Exception);
        try
        {
            MessageBox.Show(e.Exception.Message + $"\n\n(Details were saved to {Diagnostics.LogPath})", $"{ProductBranding.Name} – something went wrong",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (InvalidOperationException) { /* no message loop any more (shutting down) */ }
        e.Handled = true;
    }
}
