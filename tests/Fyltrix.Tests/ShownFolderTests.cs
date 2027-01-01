using System.Windows.Interop;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>"Show in folder" of other programs: Windows opens the folder and hands over the files afterwards. The request is the real one, made
/// like a browser makes it, but only once Windows is known to have found the test's own window: nothing is opened on the desktop.</summary>
[Collection("UI")]
public sealed class ShownFolderTests(Xunit.Abstractions.ITestOutputHelper output)
{
    /// <summary>From another program, as a browser does it: within one program Windows doesn't take its own window.</summary>
    private static string Ask(string folder, params string[] files) => AskBy("shown", folder, files);
    /// <param name="way">How the program names folder and files to Windows: each has its own way.</param>
    private static string AskBy(string way, string folder, params string[] files)
    {
        using var process = Start(way, folder, files);
        return Answer(process);
    }
    private static System.Diagnostics.Process Start(string way, string folder, params string[] files)
    {
        const string script = """
            Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class S {
              [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr c, out IntPtr l, uint a, out uint b);
              [DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr f, uint n, IntPtr[] i, uint o);
              [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ILCreateFromPathW(string p);
              [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "#162")] static extern IntPtr Simple(string p);
              static IntPtr L(string p) { var w = Environment.GetEnvironmentVariable("FYLTRIX_TEST_WAY"); if (w == "disk") return ILCreateFromPathW(p); if (w == "simple") return Simple(p); IntPtr l; uint b; SHParseDisplayName(p, IntPtr.Zero, out l, 0, out b); return l; }
              public static int Ask(string[] p) { var i = new IntPtr[p.Length - 1]; for (int k = 1; k < p.Length; k++) i[k - 1] = L(p[k]); return SHOpenFolderAndSelectItems(L(p[0]), (uint)i.Length, i, 0); } }'
            'result ' + [S]::Ask($env:FYLTRIX_TEST_FILES.Split('|'))
            """;
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Sta", "-Command", script }) start.ArgumentList.Add(a);
        start.Environment["FYLTRIX_TEST_WAY"] = way;
        start.Environment["FYLTRIX_TEST_FILES"] = string.Join('|', files.Select(f => Path.Combine(folder, f)).Prepend(folder));
        return System.Diagnostics.Process.Start(start)!;
    }
    private static string Answer(System.Diagnostics.Process process)
    {
        var said = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
        Sta.WaitUntil(() => process.HasExited && said.IsCompleted && errors.IsCompleted, "answered", 60000);
        return said.Result.Trim() + errors.Result;
    }

    [Fact]
    [Trait("Desktop", "Real")] // File Explorer only lists windows of its own desktop; this one is off-screen
    public void Files_shown_by_another_program_are_selected_and_the_window_leaves_the_list_again()
    {
        using var t = new TempDir(); t.File("start/x.txt"); foreach (var f in new[] { "a.txt", "b #1 100%41.txt", "c.txt" }) t.File("there/" + f);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["start"]); w.Settings.ConfirmCloseTabs = false; WindowPlacement.OffscreenForTest = true;
            try
            {
                nint me = new WindowInteropHelper(w).Handle;
                w.OpenedByWindows(t["there"]); Assert.Equal(t["there"], w.View!.CurrentPath);
                var listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed", 30000);
                if (!listed.Result) { output.WriteLine("no File Explorer here to ask"); return; }
                Assert.Equal(me, ShownFolder.WindowFor(t["there"]));
                Assert.Equal("result 0", Ask(t["there"], "b #1 100%41.txt"));
                Sta.WaitUntil(() => w.View!.SelectedItems.Select(i => i.Name).SequenceEqual(new[] { "b #1 100%41.txt" }), "one file selected");
                // other programs name the same folder in another way; below the user's own folder Windows takes that for another one
                foreach (var (way, file) in new[] { ("disk", "a.txt"), ("simple", "c.txt") })
                {
                    w.OpenedByWindows(t["there"]); listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed for " + way, 30000);
                    Assert.All(ShownFolder.NamesOf(t["there"]), name => Assert.Equal(me, ShownFolder.WindowFor(name))); // or the request would open a window on the desktop
                    Assert.Equal("result 0", AskBy(way, t["there"], file));
                    Sta.WaitUntil(() => w.View!.SelectedItems.Select(i => i.Name).SequenceEqual(new[] { file }), "selected, asked for by " + way);
                }
                // the usual order: the other program has asked already, and waits for the window while Fyltrix opens the folder
                foreach (var (way, file) in new[] { ("shown", "c.txt"), ("disk", "a.txt"), ("simple", "c.txt") })
                {
                    System.Diagnostics.Process? waiting = null; bool waited = false;
                    ShownFolder.AnnouncedForTest = () => { waiting = Start(way, t["there"], file); waited = !waiting.WaitForExit(6000); }; // PowerShell takes some seconds to start
                    try { w.OpenedByWindows(t["there"]); listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed while asked for", 40000); }
                    finally { ShownFolder.AnnouncedForTest = null; }
                    Assert.True(waited, way + ": the request waits for the window"); Assert.Equal("result 0", Answer(waiting!)); waiting!.Dispose();
                    Sta.WaitUntil(() => w.View!.SelectedItems.Select(i => i.Name).SequenceEqual(new[] { file }), "selected for the waiting one, asked for by " + way);
                }
                // and the folders Windows knows by name: nothing is asked there, only whether the window would be found
                foreach (var folder in new[] { AppSettings.DownloadsFolder, Environment.GetFolderPath(Environment.SpecialFolder.Desktop), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }.Where(Directory.Exists))
                {
                    w.TakeFilesToSelect(folder); listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed for " + folder, 30000);
                    var names = ShownFolder.NamesOf(folder); Assert.True(names.Count >= 2, folder); Assert.All(names, name => Assert.Equal(me, ShownFolder.WindowFor(name)));
                    w.StopTakingFiles(); Sta.DoEvents(500); Assert.All(names, name => Assert.Equal(0, ShownFolder.WindowFor(name)));
                }
                // the folder was left meanwhile, and several files are asked for
                w.OpenedByWindows(t["there"]); listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed again", 30000);
                int tabs = w.TabCountForTest; w.View!.Navigate(t["start"]); Sta.DoEvents(200);
                Assert.Equal("result 0", Ask(t["there"], "a.txt", "c.txt"));
                Sta.WaitUntil(() => w.View!.CurrentPath == t["there"] && w.View.SelectedItems.Select(i => i.Name).Order().SequenceEqual(new[] { "a.txt", "c.txt" }), "both files selected"); Assert.Equal(tabs + 1, w.TabCountForTest);
                Sta.DoEvents(1500); Assert.Equal(0, ShownFolder.WindowFor(t["there"])); // only as long as it is needed
                w.OpenedByWindows(t["there"]); listed = w.ShownFolderForTest!.Listed; Sta.WaitUntil(() => listed.IsCompleted, "listed a third time", 30000); w.StopTakingFiles(); Sta.DoEvents(500); Assert.Equal(0, ShownFolder.WindowFor(t["there"]));
            }
            finally { WindowPlacement.OffscreenForTest = false; w.Close(); }
        });
    }

    [Fact]
    public void A_file_is_selected_once_it_is_listed_and_not_when_the_user_went_on()
    {
        using var t = new TempDir(); t.File("one/a.txt"); t.File("one/b.txt"); t.File("two/x.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["one"]); w.Settings.ConfirmCloseTabs = false;
            try
            {
                var view = w.View!; string[] Selected() => view.SelectedItems.Select(i => i.Name).ToArray();
                view.Navigate(t["two"]); view.Navigate(t["one"]); view.SelectWhenListed(new[] { t["one/b.txt"] }); // still being read
                Sta.WaitUntil(() => Selected().SequenceEqual(new[] { "b.txt" }), "selected after reading");
                t.File("one/new.txt"); view.SelectWhenListed(new[] { t["one/new.txt"] });                           // just downloaded
                Sta.WaitUntil(() => Selected().SequenceEqual(new[] { "new.txt" }), "the new one");
                view.SelectWhenListed(new[] { t["one/gone.txt"] }); Sta.DoEvents(600);                                // moved away since
                view.Navigate(t["two"]); view.SelectWhenListed(new[] { t["one/a.txt"] }); view.Navigate(t["one"]); Sta.DoEvents(800);
                Assert.DoesNotContain("x.txt", Selected());
            }
            finally { w.Close(); }
        });
    }
}
