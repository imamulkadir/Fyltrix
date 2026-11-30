using System.Diagnostics;
using Microsoft.Win32;

namespace Fyltrix.Core;

/// <summary>
/// "Open Git Bash here" using the user's existing Git for Windows installation (never installed or configured by
/// Fyltrix). The launcher is found the way Git for Windows registers itself, and only a real <c>git-bash.exe</c>
/// counts (git.exe alone doesn't mean Git Bash is installed). It starts with <c>--cd=&lt;folder&gt;</c>, exactly as
/// Git's own File Explorer entry does, as one structured argument: no shell, no command-line concatenation.
/// </summary>
public static class GitBash
{
    public const string LauncherName = "git-bash.exe";
    /// <summary>Installs and uninstalls are noticed within this time; the lookup is cheap but needn't run per menu.</summary>
    internal static TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);
    /// <summary>Tests: replaces discovery (null = Git Bash not installed).</summary>
    internal static Func<string?>? LocateForTest;
    private static (string? Path, DateTime At)? _cache;
    private static readonly object Gate = new();

    /// <summary>The installed Git Bash launcher, or null when Git Bash isn't installed.</summary>
    public static string? Launcher
    {
        get
        {
            if (LocateForTest is { } test) return test();
            lock (Gate)
            {
                if (_cache is { } c && DateTime.UtcNow - c.At < CacheLifetime) return c.Path;
                var found = Locate();
                _cache = (found, DateTime.UtcNow);
                return found;
            }
        }
    }

    /// <summary>True when Git Bash is installed and <paramref name="folder"/> is an ordinary local folder it can start in.</summary>
    public static bool CanOpenIn(string folder) => IsSupportedFolder(folder) && Launcher != null;

    /// <summary>Ordinary existing folders on a drive letter (local or mapped). UNC paths, device paths, virtual shell
    /// locations and archive contents are excluded (Git Bash's start-up in UNC folders isn't verified).</summary>
    internal static bool IsSupportedFolder(string folder)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal)) return false;
            if (folder.Length < 3 || !char.IsAsciiLetter(folder[0]) || folder[1] != ':' || folder[2] != '\\') return false;
            return Directory.Exists(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    /// <summary>The process to start: the launcher with <c>--cd=&lt;folder&gt;</c> as a single argument (a drive root gets
    /// a trailing "." so its backslash never escapes the closing quote, as Git's own registration does with "%v.").</summary>
    public static ProcessStartInfo StartInfo(string launcher, string folder)
    {
        var target = folder.EndsWith('\\') ? folder + "." : folder;
        var info = new ProcessStartInfo(launcher) { UseShellExecute = false, WorkingDirectory = folder };
        info.ArgumentList.Add("--cd=" + target);
        return info;
    }

    /// <summary>Finds git-bash.exe: Git for Windows' install registration (machine-wide 64/32-bit, then per-user), its
    /// Explorer "Git Bash Here" registration, git.exe on PATH mapped back to its installation, then the standard folders.</summary>
    internal static string? Locate()
    {
        foreach (var candidate in Candidates())
        {
            try
            {
                if (string.IsNullOrWhiteSpace(candidate)) continue;
                var path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(candidate.Trim()));
                if (Path.GetFileName(path).Equals(LauncherName, StringComparison.OrdinalIgnoreCase) && File.Exists(path)) return path;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or System.Security.SecurityException) { }
        }
        return null;
    }

    private static IEnumerable<string?> Candidates()
    {
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
            if (ReadValue(hive, view, @"SOFTWARE\GitForWindows", "InstallPath") is { } root) yield return Path.Combine(root, LauncherName);
        foreach (var key in new[] { @"Directory\Background\shell\git_shell\command", @"Directory\shell\git_shell\command" })
            if (ReadValue(RegistryHive.ClassesRoot, RegistryView.Default, key, "") is { } command) yield return CommandExecutable(command);
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (InstallRootFromGitDirectory(dir) is { } root) yield return Path.Combine(root, LauncherName);
        foreach (var root in new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Git"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Git"), // per-user installer default
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "apps", "git", "current"),
        })
            yield return Path.Combine(root, LauncherName);
    }

    private static string? ReadValue(RegistryHive hive, RegistryView view, string key, string name)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var sub = baseKey.OpenSubKey(key);
            return sub?.GetValue(name) as string;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    /// <summary>The executable of a registered shell command such as <c>"C:\Git\git-bash.exe" "--cd=%v."</c>.</summary>
    internal static string? CommandExecutable(string command)
    {
        command = command.Trim();
        if (command.Length == 0) return null;
        if (command[0] == '"')
        {
            int end = command.IndexOf('"', 1);
            return end > 1 ? command[1..end] : null;
        }
        int space = command.IndexOf(' ');
        return space < 0 ? command : command[..space];
    }

    /// <summary>The Git for Windows root for a PATH folder holding git.exe (…\Git\cmd, …\Git\bin, …\Git\mingw64\bin).</summary>
    internal static string? InstallRootFromGitDirectory(string directory)
    {
        try
        {
            if (!File.Exists(Path.Combine(directory, "git.exe"))) return null;
            var dir = new DirectoryInfo(directory.TrimEnd('\\'));
            if (dir.Name.Equals("bin", StringComparison.OrdinalIgnoreCase) && dir.Parent is { } p
                && p.Name.Equals("mingw64", StringComparison.OrdinalIgnoreCase)) return p.Parent?.FullName;
            return dir.Name.Equals("cmd", StringComparison.OrdinalIgnoreCase) || dir.Name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                ? dir.Parent?.FullName : null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.Security.SecurityException) { return null; }
    }
}
