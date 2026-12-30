using System.Windows;
using System.Windows.Controls;

namespace Fyltrix.UI;

/// <summary>The toolbar's commands in one row, whatever the width. What doesn't fit is left out from the right and listed in
/// <see cref="Left"/>, for the menu of the button <see cref="More"/>, which then stands at the end. Visibility stays what the window
/// decided: a button that is only left out for lack of room is still a visible one.</summary>
internal sealed class ToolbarRow : Panel
{
    /// <summary>Opens what is left out.</summary>
    internal FrameworkElement? More { get; set; }
    /// <summary>The user has hidden it; it comes only while something is left out.</summary>
    internal bool MoreOnlyWhenNeeded { get; set; }
    /// <summary>Always stays in the row.</summary>
    internal FrameworkElement? Kept { get; set; }
    /// <summary>The commands added in Settings: a row within the row.</summary>
    internal Panel? Extras { get; set; }

    /// <summary>The buttons without room, in their order.</summary>
    internal IReadOnlyList<Button> Left { get; private set; } = Array.Empty<Button>();
    internal event Action? LeftChanged;

    private readonly HashSet<UIElement> _shown = new();

    private static double WidthOf(UIElement e) => e.DesiredSize.Width;
    private static bool IsSeparator(UIElement e) => e is Border;

    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement c in InternalChildren) c.Measure(new Size(double.PositiveInfinity, available.Height));
        double height = InternalChildren.Cast<UIElement>().Select(c => c.DesiredSize.Height).DefaultIfEmpty().Max();
        var all = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed && !(c == More && MoreOnlyWhenNeeded)).ToList();
        double total = all.Sum(WidthOf);
        _shown.Clear();
        var left = new List<Button>();
        if (total <= available.Width + 0.5) _shown.UnionWith(all);
        else
        {
            double more = More == null ? 0 : More.Visibility == Visibility.Collapsed ? 36 : WidthOf(More);
            double room = available.Width - more - (Kept is { Visibility: Visibility.Visible } ? WidthOf(Kept) : 0);
            UIElement? separator = null; // only between two that are shown
            bool full = false;
            foreach (var c in all)
            {
                if (c == More || c == Kept) continue;
                if (IsSeparator(c)) { separator = c; continue; }
                double width = WidthOf(c) + (separator != null && _shown.Count > 0 ? WidthOf(separator) : 0);
                full |= width > room;
                if (full) { left.AddRange(c == Extras ? Extras.Children.OfType<Button>() : new[] { c }.OfType<Button>()); continue; }
                room -= width;
                if (separator != null && _shown.Count > 0) _shown.Add(separator);
                separator = null;
                _shown.Add(c);
            }
            if (Kept is { Visibility: Visibility.Visible }) _shown.Add(Kept);
            if (More != null) _shown.Add(More);
        }
        foreach (UIElement c in InternalChildren)
            foreach (var b in c == Extras ? Extras.Children.OfType<Button>() : new[] { c }.OfType<Button>()) b.Focusable = !left.Contains(b); // Tab doesn't stop where nothing is seen
        if (!left.SequenceEqual(Left))
        {
            Left = left;
            Dispatcher.BeginInvoke(() => LeftChanged?.Invoke()); // it may show or hide the button: not while measuring
        }
        return new Size(double.IsInfinity(available.Width) ? total : Math.Min(available.Width, _shown.Sum(WidthOf)), height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double x = 0;
        void Put(UIElement c) { c.Arrange(new Rect(x, 0, WidthOf(c), final.Height)); x += WidthOf(c); }
        foreach (UIElement c in InternalChildren)
        {
            if (Left.Count > 0 && c == More) continue; // at the end
            if (_shown.Contains(c)) Put(c);
            else c.Arrange(new Rect(0, 0, 0, 0));
        }
        if (Left.Count > 0 && More != null) Put(More);
        return final;
    }

    internal bool Shows(UIElement e) => _shown.Contains(e) || Extras != null && _shown.Contains(Extras) && e is Button b && Extras.Children.Contains(b);
}
