using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Fyltrix.UI;

/// <summary>One icon button of the context menu's top row.</summary>
/// <param name="Run">Invoked after the menu has closed; the argument says whether Shift was held at the click.</param>
internal sealed record ContextAction(string Id, string Name, string Glyph, string Tooltip, bool Enabled, Action<bool> Run);

/// <summary>
/// The Windows 11-style row of icon buttons at the top of a context menu (Cut, Copy, Paste, Rename, Delete; Paste only
/// on a folder's background). Buttons run the same commands as the keyboard shortcuts and the rest of the menu. The row
/// is a non-highlighting menu entry whose header holds focusable buttons: Tab, Left/Right and Enter/Space work, and each
/// button has an accessible name and tooltip.
/// </summary>
internal static class ContextActionBar
{
    internal const string AutomationName = "File actions";
    /// <summary>The keyboard modifiers at the moment of a click (tests substitute them).</summary>
    internal static Func<ModifierKeys> Modifiers = () => Keyboard.Modifiers;

    /// <summary>The row as a menu entry, or null when no action is to be shown.</summary>
    internal static MenuItem? Create(ContextMenu menu, IEnumerable<ContextAction> actions)
    {
        var list = actions.ToList();
        if (list.Count == 0) return null;
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 3, 6, 3) };
        foreach (var action in list)
        {
            var button = new Button
            {
                Content = Theme.Icon(action.Glyph, 16),
                Width = 40, Height = 34, Margin = new Thickness(1, 0, 1, 0), Padding = new Thickness(0),
                ToolTip = action.Tooltip, IsEnabled = action.Enabled, Focusable = true, IsTabStop = true, Tag = action.Id,
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(button, action.Name);
            AutomationProperties.SetHelpText(button, action.Tooltip);
            ToolTipService.SetShowOnDisabled(button, true);
            button.Click += (_, _) =>
            {
                // The modifier is read at the moment of the click (not when the menu opened), so a stale Shift can't
                // turn an ordinary delete into a permanent one.
                bool shift = (Modifiers() & ModifierKeys.Shift) != 0;
                menu.IsOpen = false;
                action.Run(shift);
            };
            row.Children.Add(button);
        }
        // Left/Right move between the buttons (the menu would otherwise treat them as submenu keys).
        row.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Right)) return;
            var buttons = row.Children.OfType<Button>().Where(b => b.IsEnabled).ToList();
            int at = buttons.FindIndex(b => b.IsKeyboardFocused);
            if (at < 0 || buttons.Count == 0) return;
            buttons[(at + (e.Key == Key.Right ? 1 : buttons.Count - 1)) % buttons.Count].Focus();
            e.Handled = true;
        };

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.ContentSourceProperty, "Header");
        var host = new MenuItem
        {
            Header = row, StaysOpenOnClick = true, Focusable = true, Tag = AutomationName,
            Template = new ControlTemplate(typeof(MenuItem)) { VisualTree = presenter }, // no highlight, no icon column
        };
        AutomationProperties.SetName(host, AutomationName);
        // Reaching the row with the arrow keys puts the focus on its first available button.
        host.GotKeyboardFocus += (_, e) =>
        {
            if (e.NewFocus == host && row.Children.OfType<Button>().FirstOrDefault(b => b.IsEnabled) is { } first) first.Focus();
        };
        return host;
    }

    /// <summary>The row's buttons in a built menu (tests and keyboard handling).</summary>
    internal static IReadOnlyList<Button> Buttons(ItemsControl menu) =>
        menu.Items.OfType<MenuItem>().Where(m => Equals(m.Tag, AutomationName)).SelectMany(m => ((Panel)m.Header).Children.OfType<Button>()).ToList();
}
