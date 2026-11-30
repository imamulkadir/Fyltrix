using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.UI;
using Microsoft.Win32;

namespace Fyltrix.Tests;

/// <summary>
/// "Open Git Bash here": discovery of an existing Git for Windows installation, safe launch arguments and where the
/// action appears. Processes are captured, never started; no Git Bash window opens during tests.
/// </summary>
[Collection("UI")]
public class GitBashTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\Git\\git-bash.exe\" \"--cd=%v.\"", "C:\\Program Files\\Git\\git-bash.exe")]
    [InlineData("\"D:\\Tools (x86)\\Git\\git-bash.exe\" \"--cd=%1\"", "D:\\Tools (x86)\\Git\\git-bash.exe")]
    [InlineData("C:\\Git\\git-bash.exe --cd=%1", "C:\\Git\\git-bash.exe")]
    [InlineData("  ", null)]
    [InlineData("\"unterminated", null)]
    public void Registered_shell_command_yields_its_executable(string command, string? expected) =>
        Assert.Equal(expected, GitBash.CommandExecutable(command));

    [Fact]
    public void Git_on_PATH_maps_back_to_its_installation_root_only_for_Git_for_Windows_layouts()
    {
        using var t = new TempDir();
        t.File("Git/cmd/git.exe", "x");
        t.File("Git Portable ü/mingw64/bin/git.exe", "x");
        t.File("Other/tools/git.exe", "x");
        Assert.Equal(t["Git"], GitBash.InstallRootFromGitDirectory(t["Git/cmd"]));
        Assert.Equal(t["Git Portable ü"], GitBash.InstallRootFromGitDirectory(t["Git Portable ü/mingw64/bin"]));
        Assert.Null(GitBash.InstallRootFromGitDirectory(t["Other/tools"]));   // git.exe elsewhere: not a Git Bash install
        Assert.Null(GitBash.InstallRootFromGitDirectory(t["Git"]));           // no git.exe there
    }

    [Fact]
    public void Discovery_on_this_PC_finds_a_real_git_bash_when_Git_for_Windows_is_registered()
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hklm.OpenSubKey(@"SOFTWARE\GitForWindows");
        var found = GitBash.Locate();
        if (key?.GetValue("InstallPath") is string root && File.Exists(Path.Combine(root, GitBash.LauncherName)))
        {
            Assert.NotNull(found);
            Assert.Equal(GitBash.LauncherName, Path.GetFileName(found), ignoreCase: true);
            Assert.True(File.Exists(found));
        }
        else if (found != null) Assert.True(File.Exists(found)); // found some other way: still a real launcher
    }

    [Fact]
    public void Only_ordinary_drive_folders_qualify()
    {
        using var t = new TempDir();
        Assert.True(GitBash.IsSupportedFolder(t.Path));
        Assert.True(GitBash.IsSupportedFolder(Path.GetPathRoot(t.Path)!));
        Assert.False(GitBash.IsSupportedFolder(t["missing"]));
        Assert.False(GitBash.IsSupportedFolder(@"\\server\share\repo"));
        Assert.False(GitBash.IsSupportedFolder(@"\\?\C:\Windows"));
        Assert.False(GitBash.IsSupportedFolder("relative\\folder"));
        Assert.False(GitBash.IsSupportedFolder(t.File("file.txt", "x")));
        Assert.False(GitBash.IsSupportedFolder(""));
    }

    [Theory]
    [InlineData("repo with spaces")]
    [InlineData("répertoire ü 日本")]
    [InlineData("build (x64)")]
    [InlineData("R&D; 100% ^caret")]
    public void Launch_passes_the_folder_as_one_structured_argument(string name)
    {
        using var t = new TempDir();
        var folder = t.Dir(name);
        var info = GitBash.StartInfo(@"C:\Git\git-bash.exe", folder);
        Assert.Equal(@"C:\Git\git-bash.exe", info.FileName);
        Assert.False(info.UseShellExecute);                       // no shell, no command interpreter in between
        Assert.Equal(folder, info.WorkingDirectory);
        Assert.Equal(new[] { "--cd=" + folder }, info.ArgumentList);
        Assert.True(string.IsNullOrEmpty(info.Arguments));        // nothing concatenated into a command line
        // A drive root gets "." so its backslash can't escape the closing quote (as Git's own "%v." registration).
        Assert.Equal(new[] { @"--cd=C:\." }, GitBash.StartInfo(@"C:\Git\git-bash.exe", @"C:\").ArgumentList);
    }

    [Fact]
    public void Menus_offer_it_for_folders_and_the_background_only_when_Git_Bash_is_installed()
    {
        using var t = new TempDir();
        var launcher = t.File("Git/git-bash.exe", "stand-in launcher");
        var browse = t.Dir("work");
        var repo = t.Dir("work/my repo (ü) & co");
        t.File("work/notes.txt", "x");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, browse);
            var started = new List<ProcessStartInfo>();
            try
            {
                GitBash.LocateForTest = () => launcher;
                w.StartProcessForTest = started.Add;
                var view = w.View!;
                List<FileItem> Items(params string[] names) => view.Items.Where(i => names.Contains(i.Name)).ToList();
                MenuItem? Find(IList<FileItem> sel) => MainWindowUiTests.AllItems(w.BuildContextMenu(view, sel)).FirstOrDefault(m => m.Header as string == "Open Git Bash here");

                // Background: opens the folder being shown.
                var background = Find(new List<FileItem>());
                Assert.NotNull(background);
                background!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                var one = Assert.Single(started);                                     // one click, one Git Bash
                Assert.Equal(launcher, one.FileName);
                Assert.Equal(new[] { "--cd=" + browse }, one.ArgumentList);

                // A folder item: opens that folder.
                started.Clear();
                Find(Items("my repo (ü) & co"))!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.Equal(new[] { "--cd=" + repo }, Assert.Single(started).ArgumentList);

                // Not for files or several folders.
                Assert.Null(Find(Items("notes.txt")));
                // Customizable like the other actions.
                w.Settings.HiddenMenuActions.Add("gitbash");
                Assert.Null(Find(new List<FileItem>()));
                w.Settings.HiddenMenuActions.Remove("gitbash");

                // Git Bash not installed: no broken entry anywhere.
                GitBash.LocateForTest = () => null;
                Assert.Null(Find(new List<FileItem>()));
                Assert.Null(Find(Items("my repo (ü) & co")));
                // The existing terminal action is unchanged.
                Assert.Contains(MainWindowUiTests.AllItems(w.BuildContextMenu(view, new List<FileItem>())), m => m.Header as string == "Open terminal here");
            }
            finally { GitBash.LocateForTest = null; w.StartProcessForTest = null; w.Close(); }
        });
    }
}
