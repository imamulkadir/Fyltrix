using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Settings → Shortcuts: the keys of every command. A choice is a change like any other: Apply keeps it.</summary>
public sealed partial class SettingsPage
{
    /// <summary>The choices as shown, by command (<see cref="AppSettings.Shortcuts"/>).</summary>
    private Dictionary<string, string> _keys = new();
    private readonly Dictionary<string, (Button Keys, Button Reset, WrapPanel Asks)> _keyRows = new();
    private string? _asking;

    /// <summary>The keys pressed now are for a shortcut, not for Fyltrix.</summary>
    internal bool ReadsKeys => _asking != null;

    private void BuildShortcutsPage(AppSettings s, List<Func<AppSettings, bool, string?>> saves)
    {
        _keys = new(s.Shortcuts);
        var page = Page("Shortcuts");
        page.Children.Add(Dialogs.Note("Click a shortcut, then press the new keys. Menus and tooltips show what you choose. The usual Windows shortcuts, such as Ctrl+C and F2, are at the end and stay as they are."));
        foreach (var group in ShortcutMap.Commands.Where(c => !c.IsWindows).GroupBy(c => c.Group))
        {
            page.Children.Add(Spaced(Dialogs.Heading(group.Key)));
            foreach (var command in group) page.Children.Add(KeyRow(command));
        }
        page.Children.Add(Spaced(Dialogs.Heading("As in Windows")));
        foreach (var c in ShortcutMap.Commands.Where(c => c.IsWindows))
        {
            var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var keys = new TextBlock { Text = string.Join(",  ", c.Defaults.Select(g => g.Text)), Foreground = Theme.Brush("Fg2"), MinWidth = 184, TextAlignment = TextAlignment.Center };
            DockPanel.SetDock(keys, Dock.Right);
            line.Children.Add(keys);
            line.Children.Add(new TextBlock { Text = c.Title, TextTrimming = TextTrimming.CharacterEllipsis });
            page.Children.Add(line);
        }
        page.Children.Add(Spaced(Dialogs.Note("Also always the same: Enter, Esc, Tab, the arrow keys, Ctrl+A, Ctrl+Tab for the next tab and Ctrl+1 to Ctrl+9 for a tab by its number.")));
        PreviewKeyDown += OnShortcutKey;
        LostKeyboardFocus += (_, e) => { if (_asking != null && e.NewFocus is DependencyObject to && VisualTree.FindAncestor<WrapPanel>(to) != _keyRows[_asking].Asks && !ReferenceEquals(to, _keyRows[_asking].Keys)) StopAsking(); };
        saves.Add((s, _) =>
        {
            if (!s.Shortcuts.OrderBy(x => x.Key).SequenceEqual(_keys.OrderBy(x => x.Key))) s.Shortcuts = new(_keys);
            return null;
        });
        foreach (var c in ShortcutMap.Commands.Where(c => !c.IsWindows))
            Track("Shortcut: " + c.Title, () => TextOf(_keys, c.Id), true, s => TextOf(s.Shortcuts, c.Id), s =>
            {
                if (s.Shortcuts.TryGetValue(c.Id, out var keys)) _keys[c.Id] = keys;
                else _keys.Remove(c.Id);
                StopAsking();
                ShowKeys();
            });
        ShowKeys();
    }

    private static string TextOf(IReadOnlyDictionary<string, string> keys, string id) => new ShortcutMap(keys).Text(id) ?? "none";

    private FrameworkElement KeyRow(ShortcutCommand command)
    {
        var name = new TextBlock { Text = command.Title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var keys = Dialogs.Button("");
        keys.MinWidth = 150;
        keys.HorizontalContentAlignment = HorizontalAlignment.Center;
        keys.Click += (_, _) => Ask(command.Id);
        var reset = Theme.SmallButton("\uE7A7", "", "Back to the default");
        System.Windows.Automation.AutomationProperties.SetName(reset, "Back to the default: " + command.Title);
        reset.Focusable = true;
        reset.Width = 34;
        reset.Click += (_, _) => { StopAsking(); Choose(command.Id, null); };
        var line = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        DockPanel.SetDock(reset, Dock.Right);
        DockPanel.SetDock(keys, Dock.Right);
        line.Children.Add(reset);
        line.Children.Add(keys);
        line.Children.Add(name);
        var asks = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 34, 6) };
        _keyRows[command.Id] = (keys, reset, asks);
        return new StackPanel { Children = { line, asks } };
    }

    private void ShowKeys()
    {
        var map = new ShortcutMap(_keys);
        foreach (var (id, row) in _keyRows)
        {
            row.Keys.Content = map.Text(id) is null ? "–" : string.Join(",  ", map.Of(id).Select(g => g.Text));
            System.Windows.Automation.AutomationProperties.SetName(row.Keys, $"{ShortcutMap.Command(id)!.Title}: {map.Text(id) ?? "no shortcut"}. Change");
            row.Reset.Visibility = map.IsChanged(id) || map.Of(id).Count < ShortcutMap.Command(id)!.Defaults.Length ? Visibility.Visible : Visibility.Hidden;
        }
        OnChanged();
    }

    /// <summary>Waits for the new keys of a command.</summary>
    private void Ask(string id)
    {
        StopAsking();
        _asking = id;
        var row = _keyRows[id];
        row.Keys.Content = "Press the new keys…";
        Say(row, "Esc cancels.", ("No shortcut", () => { StopAsking(); Choose(id, ""); }));
        row.Keys.Focus();
    }

    private void Say((Button Keys, Button Reset, WrapPanel Asks) row, string text, params (string Text, Action Do)[] buttons)
    {
        row.Asks.Children.Clear();
        row.Asks.Children.Add(new TextBlock { Text = text, Foreground = Theme.Brush("Fg2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 420 });
        foreach (var (caption, act) in buttons)
        {
            var b = Dialogs.Button(caption);
            b.Margin = new Thickness(0, 2, 6, 2);
            b.Click += (_, _) => act();
            row.Asks.Children.Add(b);
        }
        row.Asks.Visibility = Visibility.Visible;
    }

    private void StopAsking()
    {
        if (_asking is not { } id) return;
        _asking = null;
        _keyRows[id].Asks.Visibility = Visibility.Collapsed;
        ShowKeys();
    }

    private void OnShortcutKey(object sender, KeyEventArgs e)
    {
        if (_asking == null) return;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, _ => e.Key };
        var mods = MainWindow.KeyModifiersForTest ?? Keyboard.Modifiers;
        // the buttons below the row can be reached and pressed with the keyboard
        if (key == Key.Tab || (key is Key.Enter or Key.Space && mods == ModifierKeys.None && e.OriginalSource is Button b && b != _keyRows[_asking].Keys)) return;
        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.CapsLock or Key.NumLock) return; // more to come
        if (key == Key.Escape && mods == ModifierKeys.None) { StopAsking(); return; }
        Press(new Gesture(key, mods));
    }

    /// <summary>These keys were pressed for the command that waits for them.</summary>
    private void Press(Gesture g)
    {
        var id = _asking!;
        var row = _keyRows[id];
        var command = ShortcutMap.Command(id)!;
        if (g.NotAllowed() is { } reason && !command.Defaults.Contains(g)) { Say(row, reason + " Press other keys."); return; }
        if (ShortcutMap.IsOfWindows(g))
        {
            Say(row, $"{g.Text} is the Windows shortcut for \u201C{ShortcutMap.Command(ShortcutMap.Default.Exact(g)!)!.Title}\u201D and stays that way. Press other keys.");
            return;
        }
        if (g.IsForText && command.Scope != ShortcutScope.Files && !command.Defaults.Contains(g))
        {
            Say(row, $"{g.Text} is for text, and this command also works while you type. Press other keys.");
            return;
        }
        var map = new ShortcutMap(_keys);
        if (map.Exact(g) is { } other && other != id)
        {
            var name = ShortcutMap.Command(other)!.Title;
            Say(row, $"{g.Text} is used by \u201C{name}\u201D.", ("Use it here", () =>
            {
                StopAsking();
                if (map.IsChanged(other)) _keys[other] = ""; // a default gives way by itself, and comes back when these keys are free again
                Choose(id, g.Saved);
            }), ("Cancel", StopAsking));
            row.Keys.Content = g.Text;
            return;
        }
        StopAsking();
        Choose(id, g.Saved);
    }

    /// <summary>Null: the default again. Whoever has its keys now gives them back.</summary>
    private void Choose(string id, string? saved)
    {
        var defaults = ShortcutMap.Command(id)!.Defaults;
        if (saved == null)
        {
            _keys.Remove(id);
            foreach (var (other, keys) in _keys.ToList())
                if (keys.Length > 0 && Gesture.Parse(keys) is { } g && defaults.Contains(g)) _keys.Remove(other);
        }
        else if (defaults.Length == 1 && defaults[0].Saved == saved || (saved == "" && defaults.Length == 0)) _keys.Remove(id);
        else _keys[id] = saved;
        ShowKeys();
    }

    internal void AskForTest(string id) => Ask(id);
    internal void PressForTest(Key key, ModifierKeys mods) => Press(new Gesture(key, mods));
    internal string KeysShown(string id) => (string)_keyRows[id].Keys.Content;
    internal WrapPanel KeyQuestion(string id) => _keyRows[id].Asks;
    internal bool CanResetKeys(string id) => _keyRows[id].Reset.Visibility == Visibility.Visible;
    internal void ResetKeysForTest(string id) => Choose(id, null);
}
