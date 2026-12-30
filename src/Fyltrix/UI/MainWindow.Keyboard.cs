using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Tabs and the sidebar with the keyboard. Tab reaches each as one stop, arrows move inside, Enter opens, the menu key shows
/// the menu and Esc goes back to the files. While one of them has the keyboard, no key acts on the files selected in the list.</summary>
public sealed partial class MainWindow
{
    private static ChromeRow? RowWithKeyboard => Keyboard.FocusedElement as ChromeRow;

    private List<ChromeRow> RowsBeside(ChromeRow row) =>
        (_sidebar.Children.Contains(row) ? _sidebar.Children.OfType<ChromeRow>() : _tabs.Select(t => t.Header).OfType<ChromeRow>()).ToList();

    /// <summary>One stop for the Tab key each; it comes back to the row that had the keyboard last.</summary>
    private void OneStopEach()
    {
        foreach (var panel in new[] { _sidebar, _tabStrip })
        {
            KeyboardNavigation.SetTabNavigation(panel, KeyboardNavigationMode.Once);
            KeyboardNavigation.SetDirectionalNavigation(panel, KeyboardNavigationMode.None);
        }
    }

    /// <summary>A key while a tab or a row of the sidebar has the keyboard. False: it isn't for them.</summary>
    internal bool RowKey(ChromeRow row, Key key, ModifierKeys mods)
    {
        bool tabs = !_sidebar.Children.Contains(row);
        if (key == Key.Apps || (key == Key.F10 && mods == ModifierKeys.Shift))
        {
            if (row.Menu?.Invoke() is not { } menu) return true;
            menu.PlacementTarget = row;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
            return true;
        }
        if (key == Key.Enter && mods == ModifierKeys.Control && row.Tag is SidebarPlace { Path: { } path }) { AddTab(path, activate: true); return true; } // as a middle click
        if (mods != ModifierKeys.None) return false;
        switch (key)
        {
            case Key.Enter or Key.Space:
                row.Press?.Invoke();
                return true;
            case Key.Escape:
                BackToFiles();
                return true;
            case Key.Delete when tabs:
                CloseTabWithKeyboard(row);
                return true;
            case Key.Down when tabs:
                BackToFiles();
                return true;
            case Key.Left when tabs: Step(-1); return true;
            case Key.Right when tabs: Step(+1); return true;
            case Key.Up when !tabs: Step(-1); return true;
            case Key.Down when !tabs: Step(+1); return true;
            case Key.Left or Key.Right when row.Tag is SidebarSection section:
                bool open = !Settings.CollapsedSections.Contains(section.Name, StringComparer.OrdinalIgnoreCase);
                if (open == (key == Key.Left)) row.Press?.Invoke();
                return true;
            case Key.Left when !tabs:
                var rows = RowsBeside(row);
                rows.Take(rows.IndexOf(row)).LastOrDefault(r => r.Tag is SidebarSection)?.Focus();
                return true;
            case Key.Home: Focus(RowsBeside(row).FirstOrDefault()); return true;
            case Key.End: Focus(RowsBeside(row).LastOrDefault()); return true;
        }
        return false;

        void Step(int by)
        {
            var all = RowsBeside(row);
            Focus(all.ElementAtOrDefault(Math.Clamp(all.IndexOf(row) + by, 0, all.Count - 1)));
        }
        static void Focus(ChromeRow? to) { to?.Focus(); to?.BringIntoView(); }
    }

    private void BackToFiles()
    {
        if (View is { } view) view.FocusList();
        else if (DownloadsTab is { IsVisible: true } downloads) downloads.FocusList();
        else SettingsTab?.FocusSearch();
    }

    private void CloseTabWithKeyboard(ChromeRow header)
    {
        int index = _tabs.FindIndex(t => t.Header == header), count = _tabs.Count;
        if (index < 0) return;
        CloseTab(_tabs[index]);
        // on to the tab that took its place, after the newly opened one has asked for the keyboard
        if (_tabs.Count < count) Dispatcher.BeginInvoke(() => _tabs[Math.Min(index, _tabs.Count - 1)].Header.Focus(), DispatcherPriority.ContextIdle);
    }

    /// <summary>What a row of the sidebar stands for, to find it again after the sidebar was drawn anew.</summary>
    private static string? RowKey(object? tag) => tag switch
    {
        SidebarSection s => "section " + s.Name,
        SidebarPlace p => (p.IsRecent ? "recent " : p.FavouriteIndex >= 0 ? "favourite " : "place ") + (p.Path ?? p.Text),
        _ => null,
    };

    internal List<ChromeRow> SidebarStops => _sidebar.Children.OfType<ChromeRow>().ToList();
    internal static string RowName(ChromeRow row) => row.Tag switch { SidebarSection s => "[" + s.Name + "]", SidebarPlace p => p.Text, _ => System.Windows.Automation.AutomationProperties.GetName(row) };
}
