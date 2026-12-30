using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;

namespace Fyltrix.UI;

/// <summary>The right-click menu of every text box: Undo, Cut, Copy, Paste, Delete, Select all, looking like Fyltrix's other menus. The one WPF
/// makes by itself is of an internal type that no theme style reaches. The commands are WPF's own, so the keyboard, undo and
/// what is possible at the moment (a selection, text on the clipboard, a read-only box) stay WPF's business.</summary>
internal static class TextMenu
{
    private static bool _registered;

    /// <summary>For all text boxes without a menu of their own, once per process.</summary>
    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(TextBox), FrameworkElement.ContextMenuOpeningEvent, new ContextMenuEventHandler(OnOpening));
    }

    private static void OnOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not TextBox box || box.ContextMenu != null) return;
        e.Handled = true; // not WPF's menu
        Open(box, byKeyboard: e.CursorLeft < 0);
    }

    internal static ContextMenu Build(TextBox box)
    {
        MenuItem Item(string text, string glyph, string gesture, RoutedUICommand command)
        {
            var item = Theme.MenuItem(text, glyph, () => { }, gesture);
            item.CommandTarget = box; // the menu has the keyboard, the text box does the work
            item.Command = command;
            return item;
        }
        var menu = new ContextMenu { PlacementTarget = box };
        if (!box.IsReadOnly)
        {
            menu.Items.Add(Item("Undo", "\uE7A7", "Ctrl+Z", ApplicationCommands.Undo));
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(Item("Cut", "\uE8C6", "Ctrl+X", ApplicationCommands.Cut));
        menu.Items.Add(Item("Copy", "\uE8C8", "Ctrl+C", ApplicationCommands.Copy));
        menu.Items.Add(Item("Paste", "\uE77F", "Ctrl+V", ApplicationCommands.Paste));
        if (!box.IsReadOnly)
        {
            var delete = Item("Delete", "\uE74D", "Del", EditingCommands.Delete);
            delete.IsEnabled = box.SelectionLength > 0; // the command itself would take the next letter
            menu.Items.Add(delete);
        }
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Select all", "\uE8B3", "Ctrl+A", ApplicationCommands.SelectAll));
        return menu;
    }

    internal static ContextMenu Open(TextBox box, bool byKeyboard)
    {
        if (!box.IsKeyboardFocused) box.Focus();
        var menu = Build(box);
        if (byKeyboard)
        {
            // Menu key, Shift+F10: under the caret
            var caret = box.GetRectFromCharacterIndex(box.CaretIndex);
            menu.PlacementRectangle = caret.IsEmpty ? new Rect(0, 0, 1, box.ActualHeight) : caret;
            menu.Placement = PlacementMode.Bottom;
        }
        else menu.Placement = PlacementMode.MousePoint;
        // what Cut and Copy are about stays visible while the menu has the keyboard
        var highlight = box.ReadLocalValue(TextBoxBase.IsInactiveSelectionHighlightEnabledProperty);
        box.IsInactiveSelectionHighlightEnabled = true;
        menu.Closed += (_, _) =>
        {
            if (highlight == DependencyProperty.UnsetValue) box.ClearValue(TextBoxBase.IsInactiveSelectionHighlightEnabledProperty);
            else box.SetValue(TextBoxBase.IsInactiveSelectionHighlightEnabledProperty, highlight);
        };
        menu.IsOpen = true;
        return menu;
    }

    /// <summary>The menu the keyboard went to, if it is one that belongs to <paramref name="box"/>.</summary>
    internal static ContextMenu? Of(TextBox box, object? focus)
    {
        var menu = focus as ContextMenu ?? (focus is DependencyObject d ? ItemsControl.ItemsControlFromItemContainer(d) as ContextMenu : null);
        return menu?.PlacementTarget == box ? menu : null;
    }

    /// <summary>Runs when the menu is closed and the keyboard is where it goes next.</summary>
    internal static void AfterClosing(ContextMenu menu, Action then)
    {
        RoutedEventHandler? closed = null;
        closed = (_, _) => { menu.Closed -= closed; menu.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, then); };
        menu.Closed += closed;
    }
}
