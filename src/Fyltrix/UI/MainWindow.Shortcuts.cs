using System.Windows.Input;

namespace Fyltrix.UI;

/// <summary>Keys to commands. Every shortcut goes through one table (<see cref="ShortcutMap"/>), which menus, tooltips and the palette
/// read as well, so they always show what works.</summary>
public sealed partial class MainWindow
{
    private ShortcutMap _shortcuts = ShortcutMap.Default;
    private Dictionary<string, string>? _shortcutsFrom;
    /// <summary>What to write again when shortcuts change: tooltips that name one.</summary>
    private readonly List<Action> _shortcutTexts = new();

    internal ShortcutMap Shortcuts
    {
        get
        {
            // a change in Settings, or taken over from another window, comes as another dictionary
            if (!ReferenceEquals(_shortcutsFrom, Settings.Shortcuts)) (_shortcutsFrom, _shortcuts) = (Settings.Shortcuts, new(Settings.Shortcuts));
            return _shortcuts;
        }
    }

    /// <summary>The keys of a command for its menu item, or null when it has none.</summary>
    private string? Keys(string command) => Shortcuts.Text(command);
    /// <summary>"Cut (Ctrl+X)", or just "Cut".</summary>
    private string WithKeys(string text, string command) => Keys(command) is { } keys ? $"{text} ({keys})" : text;
    private string UndoHint => Keys("Undo") is { } keys ? $"  {keys} to undo." : "";

    /// <summary>A toolbar button's tooltip, with the keys that do the same.</summary>
    private string ToolbarTip(string button, string text) => button switch
    {
        "delete" => WithKeys(text, "Delete to Recycle Bin") + (Keys("Delete permanently") is { } keys ? $". {keys} deletes permanently." : ""),
        "sides" => WithKeys(text, "Two folders side by side") + (Keys("Go to the other side") is { } keys ? $". {keys} goes to the other side." : ""),
        "newfolder" => WithKeys(text, "New folder"), "cut" => WithKeys(text, "Cut"), "copy" => WithKeys(text, "Copy"), "paste" => WithKeys(text, "Paste"),
        "rename" => WithKeys(text, "Rename"), "undo" => WithKeys(text, "Undo"), "quickview" => WithKeys(text, "Quick view"),
        "compare" => WithKeys(text, "Compare files"), "preview" => WithKeys(text, "Show preview pane"), _ => text,
    };

    private void ShowsKeys(Action write) { write(); _shortcutTexts.Add(write); }

    private void RefreshShortcutTexts()
    {
        foreach (var write in _shortcutTexts) write();
        foreach (var tab in _tabs) tab.Close.ToolTip = WithKeys("Close tab", "Close tab");
    }

    /// <summary>Runs the command of the keys pressed. False when there is none, or it doesn't apply here: the keys then do what they do
    /// without Fyltrix.</summary>
    /// <param name="typing">A text box or something in the preview has the keyboard.</param>
    /// <param name="files">The file list has it.</param>
    private bool RunShortcut(Key key, ModifierKeys mods, bool typing, bool files)
    {
        if (Shortcuts.Find(key, mods) is not { } id) return false;
        if (typing && new Gesture(key, mods).IsForText) return false;
        bool settings = View == null; // Settings or Downloads
        switch (ShortcutMap.Command(id)!.Scope)
        {
            case ShortcutScope.Folder when settings:
                if (id != "Search this folder" || SettingsTab is not { IsVisible: true } page) return false;
                page.FocusSearch();
                return true;
            case ShortcutScope.FolderNotTyping when settings || typing: return false;
            case ShortcutScope.Files when settings || !files: return false;
        }
        if (id == "Go to the other side" && !TwoSides) return false;
        RunShortcutCommand(id);
        return true;
    }

    private void RunShortcutCommand(string id)
    {
        switch (id)
        {
            case "Copy": CopySelection(false); break;
            case "Cut": CopySelection(true); break;
            case "Paste": Paste(); break;
            case "Rename": RenameSelection(); break;
            case "Delete to Recycle Bin": DeleteSelection(false); break;
            case "Delete permanently": DeleteSelection(true); break; // always asks first
            case "Undo": Undo(); break;
            case "New folder": NewFolder(); break;
            case "Copy path":
                if (View == null) break;
                SetClipboardText(string.Join(Environment.NewLine, View.SelectedItems.Select(s => s.FullPath)));
                SetStatus("Path copied.");
                break;
            case "Properties": if (View?.FocusedItem is { IsVirtual: false } item) Shell.Properties(item.FullPath, this); break;
            case "Quick view": ToggleQuickView(null); break;
            case "Back": View?.GoBack(); break;
            case "Forward": View?.GoForward(); break;
            case "Up one level": View?.GoUp(); break;
            case "Refresh": RefreshActive(); break;
            case "Focus address bar": EditAddress(); break;
            case "Search this folder": _search.Focus(); _search.SelectAll(); break;
            case "Advanced search…": AdvancedSearch(); break;
            case "New tab": OpenNewTab(); break;
            case "Close tab": if (_active != null) CloseTab(_active); break;
            case "Reopen closed tab": ReopenTab(); break;
            case "Two folders side by side": ToggleSides(); break;
            case "Go to the other side": SwitchSide(); break;
            case "Command palette": ShowPalette(); break;
            case "Settings…": OpenSettings(); break;
            case "Show preview pane": SetPreviewVisible(!Settings.PreviewVisible); break;
            case "Show hidden files": ToggleHidden(); break;
            case "Compare files": CompareSelection(); break;
            default:
                if (ViewChoices.FirstOrDefault(v => v.name + " (this folder)" == id) is { name: not null } choice) SetView(choice.size);
                else RunCommand(id); // as from the palette: says so when it isn't available
                break;
        }
    }
}
