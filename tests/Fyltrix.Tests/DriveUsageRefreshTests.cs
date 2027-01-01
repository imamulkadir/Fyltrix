using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The sidebar's drive usage follows file changes: gathered requests, one query at a time, in-place updates,
/// drives arriving and leaving, drives that don't answer, and a slow reconciliation. The drives are simulated (the
/// query is replaced), so no real volume is touched beyond the temporary test folders.</summary>
[Collection("UI")]
public sealed class DriveUsageRefreshTests
{
    private const long GB = 1L << 30;

    private sealed class FakeDrives
    {
        public readonly Dictionary<string, (string Name, long Total, long Free, bool Answered)> Drives = new(StringComparer.OrdinalIgnoreCase);
        public ManualResetEventSlim? Block;
        public List<FileItem> Query()
        {
            Block?.Wait(10000);
            lock (Drives)
                return Drives.OrderBy(d => d.Key).Select(d => new FileItem(d.Key, true, -1, DateTime.MinValue, false, d.Value.Name)
                {
                    IsDrive = true, DriveTotal = d.Value.Answered ? d.Value.Total : -1, DriveFree = d.Value.Answered ? d.Value.Free : -1,
                    DriveAnswered = d.Value.Answered,
                }).ToList();
        }
        public void Set(string root, string name, long total, long free, bool answered = true) { lock (Drives) Drives[root] = (name, total, free, answered); }
        public void Remove(string root) { lock (Drives) Drives.Remove(root); }
    }

    private static void WithWindow(Action<TempDir, MainWindow, FakeDrives> test, TimeSpan? poll = null)
    {
        using var t = new TempDir(); t.File("shown/a.txt", "a");
        var (delay, interval, activation) = (MainWindow.DriveRefreshDelay, MainWindow.DrivePollInterval, MainWindow.DriveActivationInterval);
        Sta.Run(() =>
        {
            MainWindow.DriveRefreshDelay = TimeSpan.FromMilliseconds(60);
            MainWindow.DrivePollInterval = poll ?? TimeSpan.FromHours(1);
            var fake = new FakeDrives();
            fake.Set(@"P:\", "Data (P:)", 100 * GB, 40 * GB); fake.Set(@"Q:\", "Backup (Q:)", 200 * GB, 150 * GB);
            var w = MainWindowUiTests.OpenWindow(t, t["shown"], s => s.DriveLook = DriveLook.Details);
            try
            {
                w.DriveQueryForTest = fake.Query;
                // A real activation (other tests' windows closing) would add its own query and upset exact counts:
                // use up the activation refresh now and throttle it for the rest of the test.
                MainWindow.DriveActivationInterval = TimeSpan.FromHours(1); w.ActivatedForTest();
                var first = w.RefreshSidebarDrivesForTest(); Sta.WaitUntil(() => first.IsCompleted, "first simulated query");
                Sta.WaitUntil(() => w.SidebarDriveUsage("Data (P:)") != null, "simulated drives in the sidebar");
                Settle(w);
                test(t, w, fake);
            }
            finally
            {
                if (fake.Block != null) fake.Block.Set();
                if (w.IsLoaded) w.Close();
                MainWindow.DriveRefreshDelay = delay; MainWindow.DrivePollInterval = interval; MainWindow.DriveActivationInterval = activation;
            }
        });
    }
    /// <summary>Lets pending requests (window startup, folder watcher) finish so counts start from a quiet state.</summary>
    private static void Settle(MainWindow w)
    {
        Sta.WaitUntil(() => !w.DriveRefreshPending, "pending drive refresh");
        Sta.DoEvents(300);
        Sta.WaitUntil(() => !w.DriveRefreshPending, "pending drive refresh");
    }
    private static string Usage(MainWindow w, string name) => w.SidebarDriveUsage(name)?.Text ?? "(none)";

    [Fact]
    public void A_burst_of_requests_is_one_query_and_updates_the_figures_in_place() => WithWindow((t, w, fake) =>
    {
        var before = w.SidebarDriveUsage("Data (P:)")!.Value; int queries = w.DriveQueryCount, rebuilds = w.DriveSidebarRebuilds;
        Assert.Equal("40 GB free of 100 GB", before.Text);

        fake.Set(@"P:\", "Data (P:)", 100 * GB, 5 * GB);
        for (int i = 0; i < 10; i++) w.RequestDriveRefresh();
        Sta.WaitUntil(() => Usage(w, "Data (P:)") == "5.0 GB free of 100 GB", "new free space");
        Sta.DoEvents(300);

        Assert.Equal(queries + 1, w.DriveQueryCount);
        Assert.Equal(rebuilds, w.DriveSidebarRebuilds); // same drives: no sidebar rebuild
        var after = w.SidebarDriveUsage("Data (P:)")!.Value;
        Assert.Same(before.Bar, after.Bar);
        Assert.Equal(0.95, after.Bar.Value, 3);
        Assert.Equal(Hex(Theme.Brush("Danger")), Hex(after.Bar.Foreground)); // now low on space
        Assert.Contains($"{5 * GB:N0} bytes", after.Tip as string);
        Assert.Equal("150 GB free of 200 GB", Usage(w, "Backup (Q:)"));
    });

    [Fact]
    public void Drives_arriving_and_leaving_rebuild_the_list() => WithWindow((t, w, fake) =>
    {
        fake.Set(@"R:\", "USB (R:)", 32 * GB, 30 * GB);
        w.RequestDriveRefresh();
        Sta.WaitUntil(() => w.SidebarDriveUsage("USB (R:)") != null, "new drive listed");
        Assert.Equal(new[] { "This PC", "Data (P:)", "Backup (Q:)", "USB (R:)" }, w.SidebarRows("This PC").Select(r => r.Text));

        fake.Remove(@"R:\");
        w.RequestDriveRefresh();
        Sta.WaitUntil(() => !w.SidebarRows("This PC").Any(r => r.Text == "USB (R:)"), "drive removed");
        Assert.NotNull(w.SidebarDriveUsage("Data (P:)"));
    });

    [Fact]
    public void A_drive_that_does_not_answer_keeps_its_last_figures_and_an_unavailable_one_shows_none() => WithWindow((t, w, fake) =>
    {
        fake.Set(@"Q:\", "Backup (Q:)", -1, -1, answered: false); // still listed, didn't answer in time
        fake.Set(@"P:\", "Data (P:)", 100 * GB, 30 * GB);
        int queries = w.DriveQueryCount;
        w.RequestDriveRefresh();
        Sta.WaitUntil(() => Usage(w, "Data (P:)") == "30 GB free of 100 GB", "answering drive updated");
        Assert.Equal(queries + 1, w.DriveQueryCount);
        Assert.Equal("150 GB free of 200 GB", Usage(w, "Backup (Q:)"));

        fake.Set(@"Q:\", "Backup (Q:)", -1, -1, answered: true); // answered: no medium / not ready
        w.RequestDriveRefresh();
        Sta.WaitUntil(() => w.SidebarDriveUsage("Backup (Q:)") == null, "unavailable drive shows no usage");
        Assert.Contains("Backup (Q:)", w.SidebarRows("This PC").Select(r => r.Text));
    });

    [Fact]
    public void Only_one_query_runs_at_a_time_and_requests_meanwhile_are_answered_once_afterwards() => WithWindow((t, w, fake) =>
    {
        using var block = new ManualResetEventSlim(); fake.Block = block;
        int queries = w.DriveQueryCount;
        w.RequestDriveRefresh();
        Sta.WaitUntil(() => w.DriveQueryCount == queries + 1, "first query started");
        fake.Set(@"P:\", "Data (P:)", 100 * GB, 10 * GB);
        for (int i = 0; i < 5; i++) { w.RequestDriveRefresh(); Sta.DoEvents(100); }
        Assert.Equal(queries + 1, w.DriveQueryCount); // still answering: no second query
        Assert.True(w.IsEnabled); // the UI thread never waited

        block.Set(); fake.Block = null;
        Sta.WaitUntil(() => Usage(w, "Data (P:)") == "10 GB free of 100 GB", "figures after the slow query");
        Sta.DoEvents(300);
        Assert.Equal(queries + 2, w.DriveQueryCount);
    });

    [Fact]
    public void A_completed_move_refreshes_immediately_even_when_neither_folder_is_shown() => WithWindow((t, w, fake) =>
    {
        var source = t.File("elsewhere/source/big.bin", new string('x', 4096)); var target = t.Dir("elsewhere/target");
        Settle(w);
        MainWindow.DriveRefreshDelay = TimeSpan.FromHours(1); // only an immediate refresh can answer in time
        int queries = w.DriveQueryCount;
        fake.Set(@"P:\", "Data (P:)", 100 * GB, 39 * GB);
        var previous = w.DropTask;
        w.DropFiles(w.View!, new[] { source }, target, DragDropEffects.Move);
        Sta.WaitUntil(() => !ReferenceEquals(previous, w.DropTask) && w.DropTask.IsCompleted && w.ActiveTransferCount == 0, "move finished");
        w.DropTask.GetAwaiter().GetResult();
        Assert.True(File.Exists(Path.Combine(target, "big.bin"))); Assert.False(File.Exists(source));
        Sta.WaitUntil(() => w.DriveQueryCount > queries && Usage(w, "Data (P:)") == "39 GB free of 100 GB", "refresh after the move");
    });

    [Fact]
    public void Delete_refreshes_immediately() => WithWindow((t, w, fake) =>
    {
        MainWindow.DriveRefreshDelay = TimeSpan.FromHours(1); // only an immediate refresh can answer in time
        var deleted = new List<string>();
        w.DeleteFilesForTest = (paths, permanent, _) => { deleted.AddRange(paths); return true; }; // no real Recycle Bin
        var view = w.View!; view.SelectPaths(view.Items.Where(i => i.Name == "a.txt").Select(i => i.FullPath));
        int queries = w.DriveQueryCount;
        fake.Set(@"P:\", "Data (P:)", 100 * GB, 41 * GB);
        MainWindowUiTests.Press(MainWindowUiTests.Action(w.BuildContextMenu(view, view.SelectedItems), "Delete"));
        Assert.Single(deleted);
        Sta.WaitUntil(() => Usage(w, "Data (P:)") == "41 GB free of 100 GB", "refresh right after the delete", 8000); // the debounce is 1 h: only an immediate refresh gets here
        Assert.Equal(queries + 1, w.DriveQueryCount);
        w.DeleteFilesForTest = null;
    });

    [Fact]
    public void Switching_back_to_Fyltrix_refreshes_at_most_once_per_interval() => WithWindow((t, w, fake) =>
    {
        // e.g. a program was uninstalled in Windows Settings meanwhile
        int queries = w.DriveQueryCount;
        fake.Set(@"Q:\", "Backup (Q:)", 200 * GB, 170 * GB);
        MainWindow.DriveActivationInterval = TimeSpan.Zero; w.ActivatedForTest();
        MainWindow.DriveActivationInterval = TimeSpan.FromHours(1); // the next activations come within the interval
        Sta.WaitUntil(() => Usage(w, "Backup (Q:)") == "170 GB free of 200 GB", "refresh on activation", 8000);
        w.ActivatedForTest(); w.ActivatedForTest(); Sta.DoEvents(300);
        Assert.Equal(queries + 1, w.DriveQueryCount);
    });

    [Fact]
    public void A_change_in_a_shown_folder_refreshes() => WithWindow((t, w, fake) =>
    {
        int queries = w.DriveQueryCount;
        File.WriteAllText(t["shown/new.txt"], "new");
        Sta.WaitUntil(() => w.DriveQueryCount > queries, "refresh after a change in the shown folder");
    });

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [Fact]
    public void A_volume_arriving_refreshes_and_unrelated_device_messages_do_not() => WithWindow((t, w, fake) =>
    {
        var hwnd = new WindowInteropHelper(w).Handle; int queries = w.DriveQueryCount;
        SendMessage(hwnd, 0x0219, 0x0007, IntPtr.Zero); // DBT_DEVNODES_CHANGED: not a volume arrival or removal
        Sta.DoEvents(300); Assert.Equal(queries, w.DriveQueryCount);
        fake.Set(@"S:\", "Card (S:)", 64 * GB, 60 * GB);
        SendMessage(hwnd, 0x0219, 0x8000, IntPtr.Zero); // DBT_DEVICEARRIVAL
        Sta.WaitUntil(() => w.SidebarDriveUsage("Card (S:)") != null, "arrived drive listed");
        fake.Remove(@"S:\");
        SendMessage(hwnd, 0x0219, 0x8004, IntPtr.Zero); // DBT_DEVICEREMOVECOMPLETE
        Sta.WaitUntil(() => !w.SidebarRows("This PC").Any(r => r.Text == "Card (S:)"), "removed drive gone");
    });

    [Fact]
    public void The_slow_reconciliation_catches_changes_made_elsewhere_and_stops_when_closed() => WithWindow((t, w, fake) =>
    {
        fake.Set(@"Q:\", "Backup (Q:)", 200 * GB, 120 * GB); // changed by another program; nothing requested
        Sta.WaitUntil(() => Usage(w, "Backup (Q:)") == "120 GB free of 200 GB", "reconciled figures");
        w.Close();
        int queries = w.DriveQueryCount;
        w.RequestDriveRefresh(); Sta.DoEvents(600);
        Assert.Equal(queries, w.DriveQueryCount);
    }, poll: TimeSpan.FromMilliseconds(250));

    private static string Hex(System.Windows.Media.Brush b) => ((System.Windows.Media.SolidColorBrush)b).Color.ToString();
}
