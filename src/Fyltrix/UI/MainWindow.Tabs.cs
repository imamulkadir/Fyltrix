using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>What tabs can do beyond opening and closing: be put in another order, be pinned at the left, and come back after they
/// were closed.</summary>
public sealed partial class MainWindow
{
    private const string PinGlyph = "\uE718";

    private void FillTabMenu(ContextMenu m, Tab tab)
    {
        if (tab.IsFolder)
        {
            m.Items.Add(Theme.MenuItem("Duplicate tab", "\uE8C8", () => DuplicateTab(tab)).Id("tab-duplicate"));
            m.Items.Add(Theme.MenuItem("Move to new window", "\uE8A7", () => { var (x, y) = WindowPlacement.Pointer(); MoveOut(tab, x + 40, y + 40); }, enabled: CanMoveOut(tab)).Id("tab-move-out"));
            m.Items.Add(Theme.MenuItem(tab.Pinned ? "Unpin tab" : "Pin tab", tab.Pinned ? "\uE77A" : PinGlyph, () => PinTab(tab, !tab.Pinned)).Id("tab-pin"));
        }
        m.Items.Add(Theme.MenuItem("Reopen closed tab", "\uE7A7", ReopenTab, Keys("Reopen closed tab"), _closedTabs.Count > 0).Id("tab-reopen"));
        m.Items.Add(new Separator());
        m.Items.Add(Theme.MenuItem("Close tab", "\uE711", () => CloseTab(tab, alsoPinned: true), tab.Pinned ? null : Keys("Close tab")).Id("tab-close"));
        m.Items.Add(Theme.MenuItem("Close other tabs", null, () => CloseOtherTabs(tab), enabled: _tabs.Any(t => t != tab && !t.Pinned)).Id("tab-close-others"));
    }

    /// <summary>The tabs of the last session, or only the pinned ones and the start folder (Settings → Navigation). The start after an
    /// update always brings back everything. True when all tabs were restored.</summary>
    private bool RestoreTabs()
    {
        if (_moved != null) { OpenMovedTab(_moved); return Settings.RestoreTabs; }
        bool all = Settings.RestoreTabs || Settings.TabsAfterUpdate;
        int pinned = Math.Clamp(Settings.PinnedTabs, 0, Settings.OpenTabs.Count);
        for (int i = 0; i < (all ? Settings.OpenTabs.Count : pinned); i++)
        {
            var path = Settings.OpenTabs[i];
            bool there = FolderView.Exists(path);
            if (!there && i >= pinned) continue;
            var tab = AddTab(there ? path : FolderView.ThisPC, activate: false);
            if (!there) tab.Unavailable = path;
            if (i < pinned) { tab.Pinned = true; UpdateTabHeader(tab); }
            if (there && i < Settings.SecondFolders.Count && Settings.SecondFolders[i] is { } second && FolderView.Exists(second)) AddSecond(tab, second);
        }
        if (_tabs.Count == 0 || !all) AddTab(StartupFolder(), activate: false);
        if (Settings.TabsAfterUpdate) { Settings.TabsAfterUpdate = false; Settings.Save(); } // once
        return all;
    }

    // ------------------------------------------------------------------ order

    /// <summary>Puts a tab in another place. Pinned tabs stay together at the left.</summary>
    private void MoveTab(Tab tab, int index)
    {
        int pinned = _tabs.Count(t => t.Pinned);
        index = tab.Pinned ? Math.Clamp(index, 0, pinned - 1) : Math.Clamp(index, pinned, _tabs.Count - 1);
        int from = _tabs.IndexOf(tab);
        if (from < 0 || index == from) return;
        _tabs.RemoveAt(from);
        _tabs.Insert(index, tab);
        _tabStrip.Children.RemoveAt(from);
        _tabStrip.Children.Insert(index, tab.Header);
        PaintTabs();
        Dispatcher.BeginInvoke(new Action(() => tab.Header.BringIntoView()), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>The tab under the pressed button. While it moves the others make room, but the order only changes when it is let go.</summary>
    private sealed record PressedTab(Tab Tab, double From) { public bool Moving, Out; public int Index; /* the other window whose tabs it is over */ public int? Over; }
    private PressedTab? _pressedTab;

    private void PressTab(Tab tab, double x) { LookForOthers(); _pressedTab = _tabs.Count > 1 || tab.IsFolder ? new PressedTab(tab, x) { Index = _tabs.IndexOf(tab) } : null; } // the only tab can go to another window

    /// <summary>So far above or below the row, a tab is on its way to a window of its own.</summary>
    private const double OutOfRow = 50;
    /// <summary>From here on its window is being prepared, in case.</summary>
    private const double LeavingRow = 12;

    private void MovePressedTab(Tab tab, double x, double y = 0)
    {
        if (_pressedTab is not { } pressed || pressed.Tab != tab) return;
        double by = x - pressed.From;
        if (pressed.Over == null && (y < -LeavingRow || y > tab.Header.Height + LeavingRow)) Prepare(tab);
        if (!pressed.Moving)
        {
            if (Math.Abs(by) < Math.Max(SystemParameters.MinimumHorizontalDragDistance, 4) && y > -OutOfRow && y < tab.Header.Height + OutOfRow) return;
            pressed.Moving = true;
            PaintTabs();
        }
        bool wasOut = pressed.Out;
        var (atX, atY) = WindowPlacement.Pointer();
        pressed.Over = RowUnder(tab, atX, atY);
        pressed.Out = pressed.Over != null || (y < -OutOfRow || y > tab.Header.Height + OutOfRow) && (CanMoveOut(tab) || CanJoin(tab));
        ShowInOther(pressed.Over, atX, atY);
        // the new window itself follows the pointer; the label is for everything else
        bool window = pressed.Out && pressed.Over == null && CanMoveOut(tab);
        ShowStandIn(window ? tab : null, atX, atY);
        ShowTabGhost(pressed.Out && !window ? tab : null, _tabStrip.TranslatePoint(new Point(x, y), this), joins: pressed.Over != null);
        if (pressed.Out)
        {
            if (!wasOut) foreach (var t in _tabs) t.Header.RenderTransform = Transform.Identity;
            tab.Header.Opacity = .4;
            return;
        }
        tab.Header.Opacity = 1;
        // near an end of the row, tabs that are out of sight come in
        double seen = x - _tabScroll.HorizontalOffset;
        if (seen < 24) _tabScroll.ScrollToHorizontalOffset(_tabScroll.HorizontalOffset - 12);
        else if (seen > _tabScroll.ActualWidth - 24) _tabScroll.ScrollToHorizontalOffset(_tabScroll.HorizontalOffset + 12);

        int from = _tabs.IndexOf(tab), pinned = _tabs.Count(t => t.Pinned);
        int first = tab.Pinned ? 0 : pinned, last = tab.Pinned ? pinned - 1 : _tabs.Count - 1;
        double Width(int i) => _tabs[i].Header.Width;
        double Sum(int a, int b) { double w = 0; for (int i = a; i < b; i++) w += Width(i); return w; }
        by = Math.Clamp(by, -Sum(first, from), Sum(from + 1, last + 1));
        // it changes places with a neighbour once it covers half of it
        int to = from;
        for (double way = by; to < last && way > Width(to + 1) / 2; way -= Width(to)) to++;
        for (double way = -by; to > first && way > Width(to - 1) / 2; way -= Width(to)) to--;
        pressed.Index = to;
        for (int i = 0; i < _tabs.Count; i++)
        {
            double shift = i == from ? by : i > from && i <= to ? -Width(from) : i < from && i >= to ? Width(from) : 0;
            _tabs[i].Header.RenderTransform = shift == 0 ? Transform.Identity : new TranslateTransform(shift, 0);
        }
    }

    /// <summary>The button was let go: the tab stays where it is, or goes back where it was.</summary>
    private void DropTab(bool keep)
    {
        if (_pressedTab is not { } pressed) return;
        _pressedTab = null; // releasing the mouse comes back here
        if (!pressed.Moving) { ForgetPrepared(); pressed.Tab.Header.ReleaseMouseCapture(); return; }
        foreach (var t in _tabs) t.Header.RenderTransform = Transform.Identity;
        pressed.Tab.Header.Opacity = 1;
        ShowTabGhost(null);
        ShowInOther(null, 0, 0);
        pressed.Tab.Header.ReleaseMouseCapture();
        if (keep && pressed.Out) { var (x, y) = WindowPlacement.Pointer(); if (pressed.Over is { } other) JoinWindow(pressed.Tab, other, x, y); else MoveOut(pressed.Tab, x, y); }
        else if (keep) MoveTab(pressed.Tab, pressed.Index);
        ForgetPrepared(); // unless it has been used
        if (!pressed.Tab.MovingOut) ShowStandIn(null);
        PaintTabs();
    }

    // ------------------------------------------------------------------ pinned

    /// <summary>A pinned tab is as wide as its name needs, up to a limit, and has no close button.</summary>
    private static double PinnedWidth(Tab tab)
    {
        tab.Title.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return Math.Clamp(Math.Ceiling(tab.Title.DesiredSize.Width) + 36, 56, 140);
    }

    private void PinTab(Tab tab, bool pin)
    {
        if (!tab.IsFolder || tab.Pinned == pin) return;
        int pinned = _tabs.Count(t => t.Pinned);
        tab.Pinned = pin;
        MoveTab(tab, pin ? pinned : pinned - 1); // the last of the pinned ones, or the first of the others
        if (!pin) tab.Unavailable = null;
        UpdateTabHeader(tab);
        FitTabs();
        PaintTabs();
    }

    // ------------------------------------------------------------------ closed

    /// <summary>A tab as it was when it was closed.</summary>
    private sealed record ClosedTab(int Index, bool Pinned, bool OnSecond, string First, (string[], string[]) FirstHistory, string? Second, (string[], string[]) SecondHistory);
    private readonly List<ClosedTab> _closedTabs = new();
    private const int MaxClosedTabs = 25;

    private void RememberClosed(Tab tab)
    {
        var first = (FolderView)tab.First;
        _closedTabs.Add(new(_tabs.IndexOf(tab), tab.Pinned, tab.OnSecond, first.CurrentPath, first.History, tab.Second?.CurrentPath, tab.Second?.History ?? default));
        if (_closedTabs.Count > MaxClosedTabs) _closedTabs.RemoveAt(0);
    }

    /// <summary>Opens the tab closed last where it was, with its Back and Forward. Folders that are gone are passed over.</summary>
    internal void ReopenTab()
    {
        while (_closedTabs.Count > 0)
        {
            var closed = _closedTabs[^1];
            _closedTabs.RemoveAt(_closedTabs.Count - 1);
            if (!FolderView.Exists(closed.First)) { SetStatus($"'{closed.First}' is no longer there."); continue; }
            var tab = AddTab(closed.First, activate: false);
            ((FolderView)tab.First).History = closed.FirstHistory;
            if (closed.Second != null && FolderView.Exists(closed.Second))
            {
                AddSecond(tab, closed.Second);
                tab.Second!.History = closed.SecondHistory;
                tab.OnSecond = closed.OnSecond;
            }
            if (closed.Pinned) PinTab(tab, true);
            MoveTab(tab, closed.Index);
            ActivateTab(tab);
            return;
        }
        if (_statusRight.Text.Length == 0) SetStatus("No closed tab to open again.");
    }

    // ---- tests ----
    internal IReadOnlyList<string> TabTitles => _tabs.Select(t => (t.Pinned ? "*" : "") + t.Title.Text).ToList();
    internal FrameworkElement TabHeader(int index) => _tabs[index].Header;
    internal double[] TabShifts => _tabs.Select(t => t.Header.RenderTransform is TranslateTransform x ? x.X : 0).ToArray();
    internal void DragTabForTest(int index, double from, params double[] to) { PressTab(_tabs[index], from); var tab = _tabs[index]; foreach (var x in to) MovePressedTab(tab, x); }
    internal void DragTabOutForTest(int index, double x, double y) { PressTab(_tabs[index], x); MovePressedTab(_tabs[index], x, y); }
    internal void DropTabForTest(bool keep) => DropTab(keep);
    internal void PinTabForTest(int index, bool pin) => PinTab(_tabs[index], pin);
    internal ContextMenu TabMenuForTest(int index) { var m = new ContextMenu(); FillTabMenu(m, _tabs[index]); return m; }
}
