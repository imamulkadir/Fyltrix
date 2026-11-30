using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>
/// "Run as administrator" appears exactly where Windows supports it (file types registering the runas verb, and
/// shortcuts to them) and launches through the injected hook. No UAC prompt is ever shown by these tests.
/// </summary>
[Collection("UI")]
public class RunAsAdministratorTests
{
    /// <summary>A real .lnk file (Windows Script Host), pointing at <paramref name="target"/>.</summary>
    private static string Shortcut(string path, string target)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")!;
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = target;
            link.Arguments = "--flag \"quoted arg\"";
            link.Save();
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
        }
        finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
        return path;
    }

    [Theory]
    // A document type no machine registers: real types such as .pdf can carry "runas" where a reader (e.g. Acrobat) adds it,
    // and File Explorer then offers it too, so they are not a reliable "never" case (the release runner has such a reader).
    [InlineData(".exe", true)] [InlineData(".bat", true)] [InlineData(".cmd", true)]
    [InlineData(".fyltrixdoc", false)] [InlineData(".txt", false)] [InlineData(".zip", false)] [InlineData(".png", false)]
    public void Only_file_types_registering_the_runas_verb_qualify(string extension, bool expected)
    {
        Assert.Equal(expected, Elevation.HasRunAsVerb(extension));
    }

    [Fact]
    public void Programs_and_shortcuts_to_programs_qualify_but_documents_folders_and_broken_shortcuts_do_not()
    {
        using var t = new TempDir();
        var program = t.File("Tool ü (x64) & co.exe", "not a real program; only its type matters");
        var document = t.File("readme.fyltrixdoc", "%PDF");
        var folder = t.Dir("Some folder");
        Assert.True(Elevation.CanRunAsAdministrator(program));
        Assert.False(Elevation.CanRunAsAdministrator(document));
        Assert.False(Elevation.CanRunAsAdministrator(folder));
        Assert.False(Elevation.CanRunAsAdministrator(t["missing.exe"]));

        var toProgram = Shortcut(t["Tool.lnk"], program);
        Assert.Equal(program, Elevation.ShortcutTarget(toProgram), ignoreCase: true);
        Assert.True(Elevation.CanRunAsAdministrator(toProgram));
        Assert.False(Elevation.CanRunAsAdministrator(Shortcut(t["Readme.lnk"], document)));
        Assert.False(Elevation.CanRunAsAdministrator(Shortcut(t["Folder.lnk"], folder)));
        var gone = t.File("gone.exe", "x");
        var broken = Shortcut(t["Broken.lnk"], gone);
        File.Delete(gone);
        Assert.False(Elevation.CanRunAsAdministrator(broken));
        File.WriteAllText(t["corrupt.lnk"], "not a shortcut");
        Assert.False(Elevation.CanRunAsAdministrator(t["corrupt.lnk"]));
    }

    [Fact]
    public void Context_menu_offers_it_for_one_program_and_launches_through_Windows_with_quiet_cancellation()
    {
        using var t = new TempDir();
        var program = t.File("Setup tool.exe", "x");
        var document = t.File("notes.fyltrixdoc", "%PDF");
        Shortcut(t["Setup tool.lnk"], program);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var view = w.View!;
                List<FileItem> Items(params string[] names) => view.Items.Where(i => names.Contains(i.Name)).ToList();
                bool Has(IList<FileItem> sel) => MainWindowUiTests.AllItems(w.BuildContextMenu(view, sel)).Any(m => m.Header as string == "Run as administrator");

                Assert.True(Has(Items("Setup tool.exe")));
                Assert.True(Has(Items("Setup tool.lnk")));
                Assert.False(Has(Items("notes.fyltrixdoc")));
                Assert.False(Has(Items("Setup tool.exe", "notes.fyltrixdoc"))); // one item only, as in Explorer
                Assert.False(Has(new List<FileItem>()));                  // not on the folder background

                // The item sits right after "Open with…", and the existing Open actions are unchanged.
                var headers = MainWindowUiTests.AllItems(w.BuildContextMenu(view, Items("Setup tool.exe"))).Select(m => m.Header as string).ToList();
                Assert.Equal(headers.IndexOf("Open with…") + 1, headers.IndexOf("Run as administrator"));
                Assert.Contains("Open", headers);

                // Clicking launches exactly that file through Windows; success, a declined prompt and a failure each
                // report in the status bar (never an alarming dialog for a declined prompt).
                var launched = new List<string>();
                foreach (var (code, expected) in new[] { (0, "as administrator"), (Elevation.ErrorCancelled, "declined"), (2, "can't be found") })
                {
                    w.RunAsAdministratorForTest = (path, owner) => { launched.Add(path); Assert.NotEqual(IntPtr.Zero, owner); return code; };
                    var item = MainWindowUiTests.Item(w.BuildContextMenu(view, Items("Setup tool.lnk")), "Run as administrator");
                    item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Sta.WaitUntil(() => w.RunAsTask.IsCompleted, "launch finished");
                    Assert.Contains(expected, w.OperationStatusForTest);
                }
                Assert.All(launched, p => Assert.Equal(t["Setup tool.lnk"], p)); // the shortcut itself: Windows applies its arguments

                // It can be hidden like the other context-menu actions.
                w.Settings.HiddenMenuActions.Add("runas");
                Assert.False(Has(Items("Setup tool.exe")));
            }
            finally { w.RunAsAdministratorForTest = null; w.Settings.HiddenMenuActions.Remove("runas"); w.Close(); }
        });
    }
}
