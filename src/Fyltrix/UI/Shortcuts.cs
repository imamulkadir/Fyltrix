using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Fyltrix.UI;

/// <summary>A key with its modifiers. Saved by the key's name, which is the same for every keyboard and language.</summary>
internal readonly record struct Gesture(Key Key, ModifierKeys Mods = ModifierKeys.None)
{
    private bool Has(ModifierKeys m) => (Mods & m) != 0;
    private string Prefix => (Has(ModifierKeys.Control) ? "Ctrl+" : "") + (Has(ModifierKeys.Alt) ? "Alt+" : "") + (Has(ModifierKeys.Shift) ? "Shift+" : "");

    public string Saved => Prefix + Key;

    /// <summary>As menus show it, with the character this keyboard has on the key.</summary>
    public string Text => Prefix + Key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (Key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (Key - Key.NumPad0),
        Key.Add => "Num +", Key.Subtract => "Num -", Key.Multiply => "Num *", Key.Divide => "Num /", Key.Decimal => "Num .",
        Key.Delete => "Del", Key.Insert => "Ins", Key.Prior => "PgUp", Key.Next => "PgDn", Key.Back => "Backspace", Key.Return => "Enter", Key.Escape => "Esc",
        >= Key.Oem1 and <= Key.Oem102 => OnKeyboard(Key),
        _ => Key.ToString(),
    };

    private static string OnKeyboard(Key key)
    {
        uint c = MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0x7FFF; // the high bit marks a dead key
        return c > 32 ? char.ToUpperInvariant((char)c).ToString() : key.ToString();
    }

    public static Gesture? Parse(string saved)
    {
        var mods = ModifierKeys.None;
        var parts = saved.Split('+', StringSplitOptions.TrimEntries);
        foreach (var part in parts[..^1])
            switch (part.ToUpperInvariant())
            {
                case "CTRL": mods |= ModifierKeys.Control; break;
                case "ALT": mods |= ModifierKeys.Alt; break;
                case "SHIFT": mods |= ModifierKeys.Shift; break;
                default: return null;
            }
        return parts[^1].Length > 0 && !char.IsDigit(parts[^1][0]) && Enum.TryParse<Key>(parts[^1], true, out var key) && key != Key.None ? new Gesture(key, mods) : null;
    }

    private static bool IsFunctionKey(Key k) => k is >= Key.F1 and <= Key.F24;
    private static bool IsBrowserKey(Key k) => k is >= Key.BrowserBack and <= Key.LaunchApplication2;

    /// <summary>What a text box, or a page or document in the preview, needs for itself: never taken from it.</summary>
    public bool IsForText
    {
        get
        {
            if (Key == Key.Back) return true;
            if (!Has(ModifierKeys.Control) && !Has(ModifierKeys.Alt)) return !IsFunctionKey(Key) && !IsBrowserKey(Key);
            if (Has(ModifierKeys.Alt)) return false;
            return Key is Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.Delete or Key.Insert;
        }
    }

    /// <summary>Why this can't be a shortcut, or null.</summary>
    public string? NotAllowed()
    {
        bool ctrl = Has(ModifierKeys.Control), alt = Has(ModifierKeys.Alt), shift = Has(ModifierKeys.Shift);
        if (Has(ModifierKeys.Windows)) return "Shortcuts with the Windows key belong to Windows.";
        if (ctrl && alt) return "Ctrl+Alt types characters on many keyboards (it is the same as AltGr).";
        if (alt && Key is (Key.F4 or Key.Tab or Key.Space or Key.Escape)) return $"{Text} is used by Windows.";
        if (Key is Key.PrintScreen or Key.F10 or Key.Apps) return $"{Text} is used by Windows.";
        if (Key is Key.Escape or Key.Tab || (Key == Key.Return && !alt)) return $"{Text} is needed in lists, tabs and dialogs.";
        if (!alt && Key is (Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.Prior or Key.Next)) return $"{Text} moves and selects in lists and text.";
        if (ctrl && !shift && Key is >= Key.D1 and <= Key.D9) return $"{Text} goes to a tab by its number.";
        if (ctrl && Key == Key.A) return $"{Text} selects everything.";
        if (ctrl && Key == Key.Space) return $"{Text} selects in lists.";
        if (ctrl || alt || IsFunctionKey(Key) || IsBrowserKey(Key) || Key is Key.Delete or Key.Insert or Key.Back or Key.Space) return null;
        return "Add Ctrl or Alt: a character by itself finds files by their name.";
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint MapVirtualKey(uint code, uint type);
}

/// <summary>Where a shortcut works.</summary>
internal enum ShortcutScope
{
    /// <summary>In every tab, also in Settings and while typing.</summary>
    Everywhere,
    /// <summary>With a folder, also while typing in the address or the search box.</summary>
    Folder,
    /// <summary>With a folder, but not while typing.</summary>
    FolderNotTyping,
    /// <summary>With the file list: these act on files, and never while the preview or a text box has the keyboard.</summary>
    Files,
}

/// <summary>A command that can have a shortcut. The ID is the palette's (see <see cref="CommandId"/>) and is saved: never change one.</summary>
internal sealed record ShortcutCommand(string Id, string Title, string Group, ShortcutScope Scope, params Gesture[] Defaults)
{
    /// <summary>As in Windows and File Explorer: these keys always do this, and nothing else (the owner's decision).</summary>
    public bool IsWindows { get; init; }
}

/// <summary>Which keys run which command: the defaults, and what the user chose instead.</summary>
internal sealed class ShortcutMap
{
    private const ModifierKeys C = ModifierKeys.Control, S = ModifierKeys.Shift, A = ModifierKeys.Alt;
    private static ShortcutCommand Cmd(string group, ShortcutScope scope, string id, params Gesture[] defaults) => new(id, id.Replace(" (this folder)", "").TrimEnd('…'), group, scope, defaults);

    private static ShortcutCommand Windows(string group, ShortcutScope scope, string id, params Gesture[] defaults) => Cmd(group, scope, id, defaults) with { IsWindows = true };

    public static readonly IReadOnlyList<ShortcutCommand> Commands = new[]
    {
        Windows("Files", ShortcutScope.Files, "Copy", new Gesture(Key.C, C)),
        Windows("Files", ShortcutScope.Files, "Cut", new Gesture(Key.X, C)),
        Windows("Files", ShortcutScope.Files, "Paste", new Gesture(Key.V, C)),
        Windows("Files", ShortcutScope.Files, "Rename", new Gesture(Key.F2)),
        Cmd("Files", ShortcutScope.Files, "Batch rename…"),
        Windows("Files", ShortcutScope.Files, "Delete to Recycle Bin", new Gesture(Key.Delete)),
        Windows("Files", ShortcutScope.Files, "Delete permanently", new Gesture(Key.Delete, S)),
        Windows("Files", ShortcutScope.Files, "Undo", new Gesture(Key.Z, C)),
        Windows("Files", ShortcutScope.Files, "New folder", new Gesture(Key.N, C | S)),
        Windows("Files", ShortcutScope.Files, "Copy path", new Gesture(Key.C, C | S)),
        Cmd("Files", ShortcutScope.Files, "Tags…"),
        Windows("Files", ShortcutScope.Files, "Properties", new Gesture(Key.Return, A)),
        Cmd("Files", ShortcutScope.Files, "Quick view", new Gesture(Key.Space)),

        Windows("Navigation", ShortcutScope.Folder, "Back", new Gesture(Key.Left, A)),
        Windows("Navigation", ShortcutScope.Folder, "Forward", new Gesture(Key.Right, A)),
        Windows("Navigation", ShortcutScope.Folder, "Up one level", new Gesture(Key.Up, A), new Gesture(Key.Back)),
        Windows("Navigation", ShortcutScope.Folder, "Refresh", new Gesture(Key.F5)),
        Windows("Navigation", ShortcutScope.Folder, "Focus address bar", new Gesture(Key.L, C), new Gesture(Key.D, A), new Gesture(Key.F4)),
        Windows("Navigation", ShortcutScope.Folder, "Search this folder", new Gesture(Key.F, C), new Gesture(Key.F3), new Gesture(Key.E, C)),
        Cmd("Navigation", ShortcutScope.Folder, "Advanced search…", new Gesture(Key.F, C | S)),
        Cmd("Navigation", ShortcutScope.Files, "Add this folder to Favourites"),

        Windows("Tabs and windows", ShortcutScope.Everywhere, "New tab", new Gesture(Key.T, C)),
        Windows("Tabs and windows", ShortcutScope.Everywhere, "Close tab", new Gesture(Key.W, C)),
        Cmd("Tabs and windows", ShortcutScope.Everywhere, "Reopen closed tab", new Gesture(Key.T, C | S)),
        Cmd("Tabs and windows", ShortcutScope.Folder, "Pin tab"),
        Cmd("Tabs and windows", ShortcutScope.Folder, "Move tab to new window"),
        Cmd("Tabs and windows", ShortcutScope.Everywhere, "Move tab left"),
        Cmd("Tabs and windows", ShortcutScope.Everywhere, "Move tab right"),
        Cmd("Tabs and windows", ShortcutScope.Folder, "Two folders side by side", new Gesture(Key.D, C | S)),
        Cmd("Tabs and windows", ShortcutScope.Folder, "Go to the other side", new Gesture(Key.F6)),
        Cmd("Tabs and windows", ShortcutScope.Everywhere, "Command palette", new Gesture(Key.P, C | S)),
        Cmd("Tabs and windows", ShortcutScope.Everywhere, "Settings…"),

        Cmd("View", ShortcutScope.Folder, "Show preview pane", new Gesture(Key.P, C)) with { Title = "Show or hide the preview pane" },
        Cmd("View", ShortcutScope.Folder, "Collapse sidebar") with { Title = "Collapse or expand the sidebar" },
        Cmd("View", ShortcutScope.Files, "Show hidden files", new Gesture(Key.H, C)) with { Title = "Show or hide hidden files" },
        Windows("View", ShortcutScope.FolderNotTyping, "Extra large icons (this folder)", new Gesture(Key.D1, C | S)),
        Windows("View", ShortcutScope.FolderNotTyping, "Large icons (this folder)", new Gesture(Key.D2, C | S)),
        Windows("View", ShortcutScope.FolderNotTyping, "Medium icons (this folder)", new Gesture(Key.D3, C | S)),
        Windows("View", ShortcutScope.FolderNotTyping, "Small icons (this folder)", new Gesture(Key.D4, C | S)),
        Windows("View", ShortcutScope.FolderNotTyping, "Details (this folder)", new Gesture(Key.D6, C | S)),
        Cmd("View", ShortcutScope.FolderNotTyping, "Reset this folder's view"),

        Cmd("Tools", ShortcutScope.Files, "Compare files", new Gesture(Key.D, C)),
        Cmd("Tools", ShortcutScope.Files, "Compare folders…"),
        Cmd("Tools", ShortcutScope.Files, "Find duplicate files…"),
        Cmd("Tools", ShortcutScope.Files, "Folder sizes…"),
        Cmd("Tools", ShortcutScope.Files, "Checksums…"),
        Cmd("Tools", ShortcutScope.Files, "Convert…"),
        Cmd("Tools", ShortcutScope.Files, "PDF tools…"),
        Cmd("Tools", ShortcutScope.Files, "Compress…"),
        Cmd("Tools", ShortcutScope.Files, "Extract to…"),
        Cmd("Tools", ShortcutScope.Files, "Share on this network…"),
        Cmd("Tools", ShortcutScope.Folder, "Active shares…"),
        Cmd("Tools", ShortcutScope.Folder, "Automation rules…"),
        Cmd("Tools", ShortcutScope.Everywhere, "Download manager"),
        Cmd("Tools", ShortcutScope.Files, "Open terminal here"),
        Cmd("Tools", ShortcutScope.Files, "Open Git Bash here"),
        Cmd("Tools", ShortcutScope.Files, "Open in File Explorer"),
    };

    private static readonly Dictionary<string, ShortcutCommand> ById = Commands.ToDictionary(c => c.Id);
    public static ShortcutCommand? Command(string id) => ById.GetValueOrDefault(id);

    private static readonly HashSet<Gesture> OfWindows = Commands.Where(c => c.IsWindows).SelectMany(c => c.Defaults).ToHashSet();
    /// <summary>These keys belong to a standard Windows shortcut.</summary>
    public static bool IsOfWindows(Gesture g) => OfWindows.Contains(g);

    public static readonly ShortcutMap Default = new(new Dictionary<string, string>());

    private readonly Dictionary<string, Gesture[]> _gestures = new();
    private readonly Dictionary<Gesture, string> _commands = new();
    private readonly HashSet<string> _changed = new();

    /// <param name="chosen">The user's choices (<see cref="Core.AppSettings.Shortcuts"/>): by command, the keys, or "" for none. What
    /// can't be read counts as not chosen.</param>
    public ShortcutMap(IReadOnlyDictionary<string, string> chosen)
    {
        foreach (var (id, saved) in chosen)
        {
            if (!ById.TryGetValue(id, out var command) || command.IsWindows) continue; // of another version, or not to be changed
            var gestures = Array.Empty<Gesture>();
            if (saved.Length > 0)
            {
                if (Gesture.Parse(saved) is not { } g || g.NotAllowed() != null || IsOfWindows(g) || _commands.ContainsKey(g)) continue;
                gestures = new[] { g };
                _commands[g] = id;
            }
            _gestures[id] = gestures;
            _changed.Add(id);
        }
        // a default whose keys the user gave to something else stays without them, also when a later version adds that default
        foreach (var c in Commands.Where(c => !_changed.Contains(c.Id)))
        {
            _gestures[c.Id] = c.Defaults.Where(g => !_commands.ContainsKey(g)).ToArray();
            foreach (var g in _gestures[c.Id]) _commands[g] = c.Id;
        }
    }

    public IReadOnlyList<Gesture> Of(string id) => _gestures[id];
    public bool IsChanged(string id) => _changed.Contains(id);

    /// <summary>The first shortcut of a command for menus and tooltips, or null.</summary>
    public string? Text(string id) => _gestures.TryGetValue(id, out var g) && g.Length > 0 ? g[0].Text : null;

    /// <summary>The command with exactly these keys.</summary>
    public string? Exact(Gesture g) => _commands.GetValueOrDefault(g);

    /// <summary>The command for what was pressed. As before there were choices, a shortcut also works with a Shift or Ctrl too many
    /// (Ctrl+Shift+X cuts, Ctrl+F5 refreshes), as long as those keys have no command of their own and the user didn't choose them.</summary>
    public string? Find(Key key, ModifierKeys mods)
    {
        if ((mods & C) != 0 && (mods & A) != 0) return null; // AltGr: a character
        if (key == Key.BrowserBack) return "Back";
        if (key == Key.BrowserForward) return "Forward";
        if (Exact(new(key, mods)) is { } exact) return exact;
        var less = key switch
        {
            Key.F2 or Key.F3 or Key.F5 => ModifierKeys.None,
            Key.F6 => mods & ~S,
            Key.F4 => mods & A,
            Key.Delete => mods & S,
            Key.Space => mods & C,
            Key.Back => ModifierKeys.None,
            Key.D or Key.Left or Key.Right or Key.Up or Key.Return when (mods & A) != 0 => A,
            _ when (mods & C) != 0 => mods & ~S,
            _ => mods,
        };
        return less != mods && Exact(new(key, less)) is { } near && !_changed.Contains(near) ? near : null;
    }
}
