using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Fyltrix.Core;

/// <summary>Fyltrix as the program that opens folders, and that Win+E starts. Windows has no setting for either. Folders: the command a
/// double-click runs on a folder or drive is a documented per-user choice. Win+E: Windows runs a command of its own that a user's entry
/// can replace; that isn't documented, but other file managers use it as well. Everything is written for this user only, without
/// administrator rights; what was there before is kept beside it and put back. File Explorer itself is not changed: right-click > Open,
/// its icon on the taskbar and "explorer" still open it.</summary>
internal sealed class FolderApp
{
    /// <summary>Fyltrix's own command for folders. The uninstaller (Fyltrix.iss) knows these names, too.</summary>
    internal const string Verb = "Fyltrix.Open", Argument = "--open";
    private const string Before = "Fyltrix.Before", BeforeDelegate = "Fyltrix.BeforeDelegate", Ours = "Fyltrix";
    private const string WinE = @"CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command";
    private static readonly string[] Kinds = { "Directory", "Drive" };

    private readonly RegistryKey _user;
    private readonly string _classes;
    private readonly bool _tellWindows;
    /// <summary>The program that is started: for an installed copy the one that stays the same through updates.</summary>
    internal string Program { get; }

    internal FolderApp(string program) : this(program, @"Software\Classes", true) { }
    /// <summary>Tests use a place of their own in the registry.</summary>
    internal FolderApp(string program, string classes, bool tellWindows) => (Program, _user, _classes, _tellWindows) = (program, Registry.CurrentUser, classes, tellWindows);

    private string FolderCommand => $"\"{Program}\" {Argument} \"%1\"";
    private string WinECommand => $"\"{Program}\" {Argument}";

    /// <summary>Folders open in this copy of Fyltrix.</summary>
    internal bool OpensFolders => Kinds.All(k => Value($@"{k}\shell", "") == Verb && Value($@"{k}\shell\{Verb}\command", "") == FolderCommand);
    internal bool OpensWinE => Value(WinE, Ours) != null && Value(WinE, "") == WinECommand;

    /// <summary>Another copy of Fyltrix that has one of them now, or null.</summary>
    internal string? OtherCopy
    {
        get
        {
            var folders = Value(@"Directory\shell", "") == Verb ? ProgramOf(Value($@"Directory\shell\{Verb}\command", "")) : null;
            var keys = Value(WinE, Ours) != null ? ProgramOf(Value(WinE, "")) : null;
            return new[] { folders, keys }.FirstOrDefault(p => p != null && !string.Equals(p, Program, StringComparison.OrdinalIgnoreCase));
        }
    }

    internal void SetFolders(bool on)
    {
        foreach (var kind in Kinds)
        {
            string shell = $@"{kind}\shell", verb = $@"{shell}\{Verb}";
            if (on)
            {
                var before = Value(shell, "");
                using (var key = Create(verb))
                {
                    key.SetValue("", "Open in Fyltrix");
                    key.SetValue("Icon", $"\"{Program}\",0");
                    if (before == null) key.DeleteValue(Before, false);
                    else if (before != Verb) key.SetValue(Before, before);
                }
                using (var command = Create($@"{verb}\command")) command.SetValue("", FolderCommand);
                using (var key = Create(shell)) key.SetValue("", Verb); // last: from here on it is used
            }
            else
            {
                using (var key = Open(shell))
                    if (key?.GetValue("") as string == Verb) // someone else's choice since then stays
                    {
                        if (Value(verb, Before) is { } before) key.SetValue("", before);
                        else key.DeleteValue("", false);
                    }
                _user.DeleteSubKeyTree($@"{_classes}\{verb}", false);
                RemoveEmpty(shell);
            }
        }
        Tell();
    }

    internal void SetWinE(bool on)
    {
        if (on)
        {
            using var key = Create(WinE);
            if (key.GetValue(Ours) == null)
            {
                if (key.GetValue("") is string command) key.SetValue(Before, command);
                if (key.GetValue("DelegateExecute") is string handler) key.SetValue(BeforeDelegate, handler);
            }
            key.SetValue(Ours, "1");
            key.SetValue("DelegateExecute", ""); // or Windows asks File Explorer's own handler instead of running the command
            key.SetValue("", WinECommand);
        }
        else
        {
            using (var key = Open(WinE))
                if (key?.GetValue(Ours) != null)
                {
                    Restore(key, Before, "");
                    Restore(key, BeforeDelegate, "DelegateExecute");
                    key.DeleteValue(Ours, false);
                }
            RemoveEmpty(WinE);
        }
        Tell();
        static void Restore(RegistryKey key, string kept, string name)
        {
            if (key.GetValue(kept) is string value) key.SetValue(name, value);
            else key.DeleteValue(name, false);
            key.DeleteValue(kept, false);
        }
    }

    /// <summary>A portable copy was moved: the entries follow, or folders would no longer open. Only when the program they name is
    /// gone; a choice for another copy stays.</summary>
    internal bool Repair()
    {
        static bool Gone(string? command) => ProgramOf(command) is { } p && !File.Exists(p);
        bool folders = Value(@"Directory\shell", "") == Verb && Gone(Value($@"Directory\shell\{Verb}\command", ""));
        bool keys = Value(WinE, Ours) != null && Gone(Value(WinE, ""));
        if (folders) SetFolders(true);
        if (keys) SetWinE(true);
        return folders || keys;
    }

    internal static string? ProgramOf(string? command) =>
        command is ['"', ..] && command.IndexOf('"', 1) is > 1 and var end ? command[1..end] : null;

    /// <summary>The folder after <see cref="Argument"/>. Windows writes a drive as "C:\", which arrives as C:" because of the backslash.</summary>
    internal static bool IsRequest(string[] args, out string? folder)
    {
        folder = args.Length > 1 ? args[1].Trim().TrimEnd('"') : null;
        if (folder is { Length: 2 } && folder[1] == ':') folder += "\\";
        if (string.IsNullOrEmpty(folder)) folder = null;
        return args.Length is 1 or 2 && args[0] == Argument;
    }

    private string? Value(string key, string name) { using var k = _user.OpenSubKey($@"{_classes}\{key}"); return k?.GetValue(name) as string; }
    private RegistryKey? Open(string key) => _user.OpenSubKey($@"{_classes}\{key}", writable: true);
    private RegistryKey Create(string key) => _user.CreateSubKey($@"{_classes}\{key}");

    /// <summary>Removes this key and those above it as long as nothing is in them.</summary>
    private void RemoveEmpty(string key)
    {
        for (var at = key; !string.IsNullOrEmpty(at); at = Path.GetDirectoryName(at))
        {
            using (var k = _user.OpenSubKey($@"{_classes}\{at}")) { if (k != null && (k.SubKeyCount > 0 || k.ValueCount > 0)) return; }
            _user.DeleteSubKey($@"{_classes}\{at}", false);
        }
    }

    private void Tell() { if (_tellWindows) SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero); }
    [DllImport("shell32.dll")] private static extern void SHChangeNotify(int what, uint flags, IntPtr item, IntPtr other);
}
