using System.Diagnostics;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Command Prompt and PowerShell in a folder. Nothing is started: the tests look at what would be.</summary>
[Collection("UI")]
public sealed class TerminalTests
{
    private const string Wt = @"C:\Apps\wt.exe", Pwsh = @"C:\Program Files\PowerShell\7\pwsh.exe";

    private static ProcessStartInfo Info(TerminalShell shell, string folder, params string[] installed)
    {
        Terminal.FindForTest = name => installed.FirstOrDefault(i => Path.GetFileName(i) == name);
        try { return Terminal.StartInfo(shell, folder); } finally { Terminal.FindForTest = null; }
    }

    [Fact]
    public void Each_opens_in_the_folder_with_and_without_Windows_Terminal()
    {
        const string folder = @"D:\My files\50% & more";
        Assert.Equal(new[] { "-d", folder, Terminal.CommandPrompt }, Info(TerminalShell.CommandPrompt, folder, Wt).ArgumentList);
        Assert.Equal(new[] { "-d", folder, Terminal.WindowsPowerShell }, Info(TerminalShell.PowerShell, folder, Wt).ArgumentList);
        Assert.Equal(new[] { "-d", folder, Pwsh }, Info(TerminalShell.PowerShell, folder, Wt, Pwsh).ArgumentList);
        Assert.Equal(new[] { "-d", folder }, Info(TerminalShell.Default, folder, Wt, Pwsh).ArgumentList);                 // its own profile, as always
        Assert.Equal(@"D:\a\;b", Info(TerminalShell.CommandPrompt, @"D:\a;b", Wt).ArgumentList[1]);                       // not a second command
        foreach (var (shell, program) in new[] { (TerminalShell.CommandPrompt, Terminal.CommandPrompt), (TerminalShell.PowerShell, Terminal.WindowsPowerShell) })
        {
            var info = Info(shell, folder);
            Assert.Equal((program, folder, 0), (info.FileName, info.WorkingDirectory, info.ArgumentList.Count)); Assert.True(File.Exists(program));
        }
        Assert.False(Terminal.CanOpen(TerminalShell.CommandPrompt, @"\\server\share")); Assert.True(Terminal.CanOpen(TerminalShell.PowerShell, @"\\server\share"));
        Assert.True(Path.IsPathFullyQualified(Terminal.StartInfo(TerminalShell.PowerShell, folder).FileName));             // also on this computer
    }

    [Fact]
    public void Both_are_in_the_right_click_menu_of_the_folder_and_of_folders_in_it()
    {
        using var t = new TempDir(); t.Dir("sub"); t.File("a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path); var started = new List<ProcessStartInfo>(); w.StartProcessForTest = started.Add;
            Terminal.FindForTest = name => name == "wt.exe" ? Wt : null;
            try
            {
                var sub = w.View!.Items.Where(i => i.Name == "sub").ToList();
                foreach (var (items, folder) in new[] { (new List<FileItem>(), t.Path), (sub, t["sub"]) })
                    foreach (var (name, program) in new[] { ("Command Prompt", Terminal.CommandPrompt), ("PowerShell", Terminal.WindowsPowerShell) })
                    {
                        var entry = MainWindowUiTests.Item(w.BuildContextMenu(w.View!, items), name); Assert.NotNull(entry.Icon);
                        MainWindowUiTests.Click(entry); Assert.Equal(new[] { "-d", folder, program }, started[^1].ArgumentList);
                    }
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(w.View!, w.View!.Items.Where(i => i.Name == "a.txt").ToList())), i => i.Header as string == "PowerShell");
                w.RunCommand("Open Command Prompt here"); Assert.Equal(Terminal.CommandPrompt, started[^1].ArgumentList[2]);
                w.RunCommand("Open terminal here"); Assert.Equal(new[] { "-d", t.Path }, started[^1].ArgumentList);        // the toolbar button's
                w.Settings.HiddenMenuActions = new() { "terminal" };                                                      // hidden before: both stay hidden
                Assert.DoesNotContain(MainWindowUiTests.AllItems(w.BuildContextMenu(w.View!, new List<FileItem>())), i => i.Header as string is "Command Prompt" or "PowerShell");
                w.Settings.HiddenMenuActions = new();
                var menu = w.BuildContextMenu(w.View!, sub); menu.PlacementTarget = w; menu.IsOpen = true; Sta.DoEvents(80);
                var group = MainWindowUiTests.Item(menu, "Open in"); group.IsSubmenuOpen = true; Sta.DoEvents(150);
                System.Windows.DependencyObject top = MainWindowUiTests.Item(menu, "PowerShell"); while (System.Windows.Media.VisualTreeHelper.GetParent(top) is { } up) top = up;
                Sta.Render((System.Windows.FrameworkElement)top, "terminal-menu", 2); menu.IsOpen = false;
            }
            finally { Terminal.FindForTest = null; w.Close(); }
        });
    }
}
