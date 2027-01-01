using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The order of the favourites in the sidebar: by dragging a row, one step at a time from its menu, or by name. The list is
/// saved in the order shown; nothing sorts it again later, and a new favourite goes to the end.</summary>
public sealed partial class MainWindow
{
    /// <summary>The favourite under the pressed button. While it moves the others make room, but the order only changes when it is let go.</summary>
    private sealed record PressedFavourite(ChromeRow Row, Point From) { public bool Moving; public int Index; }
    private PressedFavourite? _pressedFavourite;
    private DispatcherTimer? _favouriteScroll;

    /// <summary>So far beside the sidebar the row goes back: letting it go there changes nothing.</summary>
    private const double BesideSidebar = 50;

    private List<ChromeRow> FavouriteRows => _sidebar.Children.OfType<ChromeRow>().Where(r => r.Tag is SidebarPlace { FavouriteIndex: >= 0 }).ToList();

    private void DragsFavourite(ChromeRow row)
    {
        row.MouseLeftButtonDown += (_, e) =>
        {
            PressFavourite(row, e.GetPosition(_sidebar));
            if (_pressedFavourite != null) row.CaptureMouse(); // at once: a quick drag has left the row before it is seen to move
        };
        row.MouseMove += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) MovePressedFavourite(row, e.GetPosition(_sidebar)); };
        row.LostMouseCapture += (_, _) => DropFavourite(keep: false);
    }

    private void PressFavourite(ChromeRow row, Point at)
    {
        var rows = FavouriteRows;
        _pressedFavourite = rows.Count > 1 ? new PressedFavourite(row, at) { Index = rows.IndexOf(row) } : null;
    }

    private void MovePressedFavourite(ChromeRow row, Point at)
    {
        if (_pressedFavourite is not { } pressed || pressed.Row != row) return;
        double by = at.Y - pressed.From.Y;
        if (!pressed.Moving)
        {
            if (Math.Abs(by) < Math.Max(SystemParameters.MinimumVerticalDragDistance, 4) && Math.Abs(at.X - pressed.From.X) < Math.Max(SystemParameters.MinimumHorizontalDragDistance, 4)) return;
            pressed.Moving = true;
            Panel.SetZIndex(row, 1);
            PaintSidebarRow(row);
            // at the edge of a long sidebar it goes on scrolling while the mouse rests
            _favouriteScroll = new DispatcherTimer(TimeSpan.FromMilliseconds(40), DispatcherPriority.Input, (_, _) => { if (ReferenceEquals(Mouse.Captured, row)) MovePressedFavourite(row, Mouse.GetPosition(_sidebar)); }, Dispatcher);
        }
        double seen = at.Y + _sidebar.Margin.Top - _sidebarScroll.VerticalOffset;
        if (seen < 20) _sidebarScroll.ScrollToVerticalOffset(_sidebarScroll.VerticalOffset - 8);
        else if (seen > _sidebarScroll.ViewportHeight - 20) _sidebarScroll.ScrollToVerticalOffset(_sidebarScroll.VerticalOffset + 8);

        var rows = FavouriteRows;
        int from = rows.IndexOf(row), last = rows.Count - 1;
        double Height(int i) => rows[i].ActualHeight + rows[i].Margin.Top + rows[i].Margin.Bottom;
        double Sum(int a, int b) { double h = 0; for (int i = a; i < b; i++) h += Height(i); return h; }
        bool beside = at.X < -BesideSidebar || at.X > _sidebar.ActualWidth + BesideSidebar;
        by = beside ? 0 : Math.Clamp(by, -Sum(0, from), Sum(from + 1, last + 1));
        // it changes places with a neighbour once it covers half of it
        int to = from;
        for (double way = by; to < last && way > Height(to + 1) / 2; way -= Height(to)) to++;
        for (double way = -by; to > 0 && way > Height(to - 1) / 2; way -= Height(to)) to--;
        pressed.Index = to;
        for (int i = 0; i < rows.Count; i++)
        {
            double shift = i == from ? by : i > from && i <= to ? -Height(from) : i < from && i >= to ? Height(from) : 0;
            rows[i].RenderTransform = shift == 0 ? Transform.Identity : new TranslateTransform(0, shift);
        }
    }

    /// <summary>The button was let go (or the move was given up). True when the row was being moved, so it isn't a click.</summary>
    private bool DropFavourite(bool keep)
    {
        if (_pressedFavourite is not { } pressed) return false;
        _pressedFavourite = null; // releasing the mouse comes back here
        _favouriteScroll?.Stop();
        _favouriteScroll = null;
        pressed.Row.ReleaseMouseCapture();
        if (!pressed.Moving) return false;
        foreach (var row in FavouriteRows) row.RenderTransform = Transform.Identity;
        Panel.SetZIndex(pressed.Row, 0);
        PaintSidebarRow(pressed.Row);
        if (keep) MoveFavourite(((SidebarPlace)pressed.Row.Tag).FavouriteIndex, pressed.Index);
        return true;
    }

    private void MoveFavourite(int from, int to)
    {
        var list = Settings.Favourites;
        if (from == to || from < 0 || to < 0 || from >= list.Count || to >= list.Count) return;
        var path = list[from];
        list.RemoveAt(from);
        list.Insert(to, path);
        Settings.Save();
        RebuildSidebar();
    }

    private List<string> FavouritesByName() => Settings.Favourites
        .OrderBy(FolderView.NameOf, Comparer<string>.Create(Native.StrCmpLogicalW)).ThenBy(f => f, StringComparer.OrdinalIgnoreCase).ToList(); // as File Explorer orders names

    /// <summary>Once: from here on the order can be changed by hand again.</summary>
    internal void SortFavourites()
    {
        Settings.Favourites = FavouritesByName();
        Settings.Save();
        RebuildSidebar();
        SetStatus("Favourites sorted by name.");
    }

    // ---------- test hooks ----------
    internal double[] FavouriteShifts => FavouriteRows.Select(r => (r.RenderTransform as TranslateTransform)?.Y ?? 0).ToArray();
    internal void DragFavouriteForTest(int index, double x, params double[] by)
    {
        var row = FavouriteRows[index];
        var from = row.TranslatePoint(new Point(20, 8), _sidebar);
        PressFavourite(row, from);
        foreach (var y in by) MovePressedFavourite(row, new Point(x, from.Y + y));
    }
}
