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
    private static string Ask(string folder, params string[] files)
    {
        const string script = """
            Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class S {
              [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr c, out IntPtr l, uint a, out uint b);
              [DllImport("shell32.dll")] static extern int SHOpenFolderAndSelectItems(IntPtr f, uint n, IntPtr[] i, uint o);
              static IntPtr L(string p) { IntPtr l; uint b; SHParseDisplayName(p, IntPtr.Zero, out l, 0, out b); return l; }
              public static int Ask(string[] p) { var i = new IntPtr[p.Length - 1]; for (int k = 1; k < p.Length; k++) i[k - 1] = L(p[k]); return SHOpenFolderAndSelectItems(L(p[0]), (uint)i.Length, i, 0); } }'
            'result ' + [S]::Ask($env:FYLTRIX_TEST_FILES.Split('|'))
            """;
        var start = new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Sta", "-Command", script }) start.ArgumentList.Add(a);
        start.Environment["FYLTRIX_TEST_FILES"] = string.Join('|', files.Select(f => Path.Combine(folder, f)).Prepend(folder));
        using var process = System.Diagnostics.Process.Start(start)!;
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
