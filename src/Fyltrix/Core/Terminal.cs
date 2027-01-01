using System.Diagnostics;

namespace Fyltrix.Core;

public enum TerminalShell { Default, CommandPrompt, PowerShell }

/// <summary>Opens a command line in a folder: in Windows Terminal when it is installed, otherwise in a window of its own. Programs are
/// started by their full path: a bare name could also find a file of that name in the folder being opened.</summary>
public static class Terminal
{
    /// <summary>Tests: what is installed (program name → path or null).</summary>
    internal static Func<string, string?>? FindForTest;

    private static string System32(string file) => Path.Combine(Environment.SystemDirectory, file);
    internal static string CommandPrompt => System32("cmd.exe");
    internal static string WindowsPowerShell => System32(@"WindowsPowerShell\v1.0\powershell.exe");

    /// <summary>The Command Prompt can't work in a network folder (\\server\share).</summary>
    public static bool CanOpen(TerminalShell shell, string folder) => shell != TerminalShell.CommandPrompt || !folder.StartsWith(@"\\", StringComparison.Ordinal);

    public static ProcessStartInfo StartInfo(TerminalShell shell, string folder)
    {
        var program = shell switch
        {
            TerminalShell.CommandPrompt => CommandPrompt,
            _ => Find("pwsh.exe") ?? WindowsPowerShell, // PowerShell 7 when the user installed it, as Windows Terminal prefers it
        };
        if (Find("wt.exe") is not { } terminal) return new ProcessStartInfo(program) { WorkingDirectory = folder, UseShellExecute = true };
        var info = new ProcessStartInfo(terminal) { UseShellExecute = false };
        info.ArgumentList.Add("-d");
        info.ArgumentList.Add(folder.Replace(";", "\\;")); // a bare semicolon would begin another command of Windows Terminal
        if (shell != TerminalShell.Default) info.ArgumentList.Add(program); // otherwise the profile chosen in Windows Terminal
        return info;
    }

    /// <summary>On the PATH, which has the folder with the Microsoft Store's programs, too.</summary>
    private static string? Find(string name)
    {
        if (FindForTest is { } test) return test(name);
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps")))
        {
            var path = Environment.ExpandEnvironmentVariables(folder.Trim().Trim('"'));
            if (!Path.IsPathFullyQualified(path)) continue; // "." would be whatever folder is current
            path = Path.Combine(path, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }
}
