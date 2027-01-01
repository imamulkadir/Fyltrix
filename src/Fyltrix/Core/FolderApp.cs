using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Fyltrix.Core;

/// <summary>Fyltrix as the program that opens folders. The command a double-click runs on a folder or drive is a documented per-user
/// choice. Everything is written for this user only, without administrator rights; what was there before is kept beside it and put back.
/// File Explorer itself is not changed: right-click > Open, its icon on the taskbar, Win+E and "explorer" still open it.</summary>
internal sealed class FolderApp
{
    /// <summary>Fyltrix's own command for folders. The uninstaller (Fyltrix.iss) knows these names, too.</summary>
    internal const string Verb = "Fyltrix.Open", Argument = "--open";
    /// <summary>The entry "Open in Fyltrix" of the right-click menu. Apart from <see cref="Verb"/>, because a double-click inside File Explorer
    /// stays there (<see cref="ExplorerWindow"/>), and this one never does. The folder comes first: a version without it opens that.</summary>
    internal const string MenuVerb = "Fyltrix.Here", MenuArgument = "--in-fyltrix";
    private const string Before = "Fyltrix.Before";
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
    private string MenuCommand => $"\"{Program}\" \"%1\" {MenuArgument}";

    /// <summary>Folders open in this copy of Fyltrix.</summary>
    internal bool OpensFolders => Kinds.All(k => Value($@"{k}\shell", "") == Verb && Value($@"{k}\shell\{Verb}\command", "") == FolderCommand);

    /// <summary>Another copy of Fyltrix that has them now, or null.</summary>
    internal string? OtherCopy
    {
        get
        {
            var now = Value(@"Directory\shell", "") == Verb ? ProgramOf(Value($@"Directory\shell\{Verb}\command", "")) : null;
            return string.Equals(now, Program, StringComparison.OrdinalIgnoreCase) ? null : now;
        }
    }

    internal void SetFolders(bool on)
    {
        foreach (var kind in Kinds)
        {
            string shell = $@"{kind}\shell", verb = $@"{shell}\{Verb}", menu = $@"{shell}\{MenuVerb}";
            if (on)
            {
                var before = Value(shell, "");
                using (var key = Create(verb))
                {
                    key.SetValue("", "Open (as with a double-click)");
                    key.DeleteValue("Icon", false); // until 0.1.21 this was the menu's entry
                    if (before == null) key.DeleteValue(Before, false);
                    else if (before != Verb) key.SetValue(Before, before);
                }
                using (var command = Create($@"{verb}\command")) command.SetValue("", FolderCommand);
                using (var key = Create(menu)) { key.SetValue("", "Open in Fyltrix"); key.SetValue("Icon", $"\"{Program}\",0"); }
                using (var command = Create($@"{menu}\command")) command.SetValue("", MenuCommand);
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
                _user.DeleteSubKeyTree($@"{_classes}\{menu}", false);
                RemoveEmpty(shell);
            }
        }
        Tell();
    }

    /// <summary>A portable copy was moved: the entries follow, or folders would no longer open. Only when the program they name is
    /// gone; a choice for another copy stays. Entries of a version before this one are brought up to date.</summary>
    internal bool Repair()
    {
        if (OpensFolders && Kinds.Any(k => Value($@"{k}\shell\{MenuVerb}\command", "") != MenuCommand)) { SetFolders(true); return true; }
        if (OtherCopy is not { } other || File.Exists(other)) return false;
        SetFolders(true);
        return true;
    }

    internal static string? ProgramOf(string? command) =>
        command is ['"', ..] && command.IndexOf('"', 1) is > 1 and var end ? command[1..end] : null;

    /// <summary>The folder Windows asks for. It writes a drive as "C:\", which arrives as C:" because of the backslash.</summary>
    /// <param name="chosen">"Open in Fyltrix" in the menu: nobody else is asked.</param>
    internal static bool IsRequest(string[] args, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? folder, out bool chosen)
    {
        // "C:\" --in-fyltrix arrives as one argument, for the same reason
        if (args is [var joined] && joined.EndsWith("\" " + MenuArgument, StringComparison.Ordinal)) args = [joined[..^(MenuArgument.Length + 1)], MenuArgument];
        chosen = args is [_, MenuArgument];
        folder = chosen ? args[0] : args is [Argument, _] ? args[1] : null;
        folder = folder?.Trim().TrimEnd('"');
        if (folder is { Length: 2 } && folder[1] == ':') folder += "\\";
        if (string.IsNullOrEmpty(folder)) folder = null;
        return folder != null;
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
