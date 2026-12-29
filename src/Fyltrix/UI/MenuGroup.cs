using System.Windows;
using System.Windows.Controls;

namespace Fyltrix.UI;

/// <summary>
/// The submenus that keep the file menu short (Open in, Send to, Tags and labels, Tools). They are only places: what is in them
/// keeps its own command, <see cref="CommandId"/> and availability, and can be hidden in Settings as if it stood in the menu itself.
/// </summary>
internal static class MenuGroup
{
    private static readonly DependencyProperty IsGroupProperty = DependencyProperty.RegisterAttached("IsGroup", typeof(bool), typeof(MenuGroup));
    private static readonly DependencyProperty AloneProperty = DependencyProperty.RegisterAttached("Alone", typeof(string), typeof(MenuGroup));

    /// <param name="id">Starts with "group-". A group is not a command and can't be hidden itself.</param>
    /// <param name="items">Entries and separators; null for what doesn't apply to the selection.</param>
    public static MenuItem Create(string header, string glyph, string id, params object?[] items)
    {
        var group = Theme.SubMenu(header, glyph, items.OfType<object>()).Id(id);
        group.SetValue(IsGroupProperty, true);
        return group;
    }

    /// <summary>The caption when the entry stands in the menu itself, where "Terminal" alone would say too little.</summary>
    public static MenuItem Alone(this MenuItem item, string caption)
    {
        item.SetValue(AloneProperty, caption);
        return item;
    }

    public static bool IsGroup(MenuItem item) => (bool)item.GetValue(IsGroupProperty);

    /// <summary>Takes out the hidden actions, also in groups, and tidies up: an empty group goes, a single entry takes the place
    /// of its group, and no separator is first, last or doubled.</summary>
    public static void Settle(ItemsControl menu, IReadOnlySet<string> hidden)
    {
        foreach (var item in menu.Items.OfType<MenuItem>().ToList())
        {
            if (ContextMenuActions.IdFor(item) is { } id && hidden.Contains(id)) { menu.Items.Remove(item); continue; }
            if (!IsGroup(item)) continue;
            Settle(item, hidden);
            if (item.Items.Count > 1) continue;
            int at = menu.Items.IndexOf(item);
            menu.Items.RemoveAt(at);
            if (item.Items.Count == 0) continue;
            var single = (MenuItem)item.Items[0];
            item.Items.Clear();
            if (single.GetValue(AloneProperty) is string caption) single.Header = caption;
            menu.Items.Insert(at, single);
        }
        object? previous = null;
        foreach (var item in menu.Items.Cast<object>().ToList())
        {
            if (item is Separator && (previous is null or Separator)) menu.Items.Remove(item);
            else previous = item;
        }
        while (menu.Items.Count > 0 && menu.Items[^1] is Separator) menu.Items.RemoveAt(menu.Items.Count - 1);
    }
}
