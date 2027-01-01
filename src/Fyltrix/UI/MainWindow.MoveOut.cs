using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>A tab gets a window of its own: dragged out of the row of tabs, or from its menu. The window is a copy of Fyltrix by
/// itself, so neither depends on the other. It doesn't take part in what comes back at the next start: that stays with the window the
/// tabs were in.</summary>
public sealed partial class MainWindow
{
    /// <summary>The tab this window was opened for; null for a normal start.</summary>
    private readonly MovedTab? _moved;
    /// <summary>Tests: opens the window for the tab in this file; true when it did.</summary>
    internal static Func<string, bool>? OpenMovedTabForTest;
    internal static TimeSpan MoveOutLimit = TimeSpan.FromSeconds(20);
    private Popup? _tabGhost;

    /// <summary>A pinned tab belongs to its window, and the only tab has one already.</summary>
    private bool CanMoveOut(Tab tab) => tab is { IsFolder: true, Pinned: false, MovingOut: false } && _tabs.Count > 1 && _fullScreen == null;

    private void MoveOut(Tab tab, int x, int y)
    {
        if (!CanMoveOut(tab)) return;
        if (tab == _active) View?.EndRename(RenameEnd.Leave);
        string? file = null;
        Process? started = null;
        try
        {
            if (TakePrepared(tab) is var (ready, prepared))
            {
                file = ready;
                prepared.ContinueWith(p => { if (p.Result is { HasExited: false } there) AllowSetForegroundWindow(there.Id); }, TaskContinuationOptions.OnlyOnRanToCompletion);
                MovedTab.Go(ready, x, y);
                tab.MovingOut = true;
                tab.Header.Opacity = .5;
                LeaveWhenArrived(tab, ready, () => prepared.IsFaulted || prepared.IsCompletedSuccessfully && prepared.Result is { HasExited: true }, "The new window did not open, so the tab stays here.");
                return;
            }
            Settings.Save(); // the new window starts with what is chosen here
            file = Describe(tab, x, y).Write();
            if (OpenMovedTabForTest is { } test) { if (!test(file)) throw new InvalidOperationException("It did not start."); }
            else
                started = QuietStart.Run(Environment.ProcessPath!, AppContext.BaseDirectory, MovedTab.Argument, file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Log("Tab to a new window", ex);
            if (file != null) MovedTab.Remove(file);
            SetStatus("The tab could not be moved to a new window: " + ex.Message);
            return;
        }
        tab.MovingOut = true;
        tab.Header.Opacity = .5;
        SetStatus($"Moving '{tab.Caption}' to a new window…");
        LeaveWhenArrived(tab, file, () => started is { HasExited: true }, "The new window did not open, so the tab stays here.", started);
    }

    private MovedTab Describe(Tab tab, int x, int y, int? waitsFor = null) => new()
    {
        WaitsFor = waitsFor,
        First = Moved((FolderView)tab.First), Second = tab.Second is { } second ? Moved(second) : null, OnSecond = tab.OnSecond, Split = Settings.SideSplit, X = x, Y = y,
        Width = WindowState == WindowState.Normal ? ActualWidth : RestoreBounds.Width, Height = WindowState == WindowState.Normal ? ActualHeight : RestoreBounds.Height,
    };

    // ------------------------------------------------------------------ prepared while it is still dragged

    /// <summary>A window takes more than a second to start. Most of that passes while the tab is on its way.</summary>
    private (Tab Tab, string File, Task<Process?> Started)? _prepared;
    /// <summary>Tests: starts the window that waits; otherwise none is started there.</summary>
    internal static Action<string>? PrepareForTest;
    internal bool HasPreparedForTest => _prepared != null;

    private void Prepare(Tab tab)
    {
        if (_prepared != null || !CanMoveOut(tab) || OpenMovedTabForTest != null && PrepareForTest == null) return;
        string? file = null;
        try
        {
            Settings.Save();
            var description = Describe(tab, 0, 0, Environment.ProcessId);
            file = MovedTab.NewFile();
            if (PrepareForTest is { } test) { description.Write(file); test(file); _prepared = (tab, file, Task.FromResult<Process?>(null)); return; }
            string to = file;
            description.Write(to);
            _prepared = (tab, file, Task.Run(() => (Process?)QuietStart.Run(Environment.ProcessPath!, AppContext.BaseDirectory, MovedTab.Argument, to))); // the virus scanner may take its time
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Log("Preparing a window", ex); // it is started when the tab is let go, as without this
            if (file != null) MovedTab.Remove(file);
        }
    }

    private (string File, Task<Process?> Started)? TakePrepared(Tab tab)
    {
        if (_prepared is not { } p || p.Tab != tab || p.Started.IsFaulted || p.Started.IsCompletedSuccessfully && p.Started.Result is { HasExited: true }) { ForgetPrepared(); return null; }
        _prepared = null;
        return (p.File, p.Started);
    }

    /// <summary>The tab stays, or goes to a window that is open: without its file the prepared one ends, never seen.</summary>
    private void ForgetPrepared()
    {
        if (_prepared is not { } p) return;
        _prepared = null;
        MovedTab.Remove(p.File);
    }

    /// <summary>In the prepared copy, before its window is shown: does what can be done already, and waits. False when it isn't needed.</summary>
    internal bool WaitUntilLetGo(MovedTab moved)
    {
        if (moved.WaitsFor == null) return true;
        bool shows = false;
        var frame = new DispatcherFrame(); // the folder is read meanwhile
        WhenLetGo(moved, yes => { shows = yes; frame.Continue = false; });
        Dispatcher.PushFrame(frame);
        return shows;
    }

    internal void WhenLetGo(MovedTab moved, Action<bool> then)
    {
        Process? from = null;
        try { from = Process.GetProcessById(moved.WaitsFor!.Value); } catch (ArgumentException) { } // gone already
        if (Content is UIElement content)
        {
            var room = new Size(Width, Height);
            content.Measure(room);
            content.Arrange(new Rect(room));
        }
        var clock = Stopwatch.StartNew();
        var look = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(15) };
        look.Tick += (_, _) =>
        {
            var answer = moved.Answer();
            if (answer == null && from is { HasExited: false } && clock.Elapsed < TimeSpan.FromMinutes(5)) return;
            look.Stop();
            from?.Dispose();
            if (answer is { Shows: true } go) WindowPlacement.Under(this, go.X, go.Y, Width, Height);
            then(answer is { Shows: true });
        };
        look.Start();
    }

    /// <summary>Closes the tab here once the other window shows it, which then removes the file. Otherwise it stays.</summary>
    private void LeaveWhenArrived(Tab tab, string file, Func<bool> failed, string stays, IDisposable? held = null)
    {
        var clock = Stopwatch.StartNew();
        if (_standInUsed) _standIn?.Settle();
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        wait.Tick += (_, _) =>
        {
            bool arrived = !File.Exists(file);
            if (!arrived && clock.Elapsed < MoveOutLimit && !failed()) return;
            wait.Stop();
            held?.Dispose();
            tab.MovingOut = false;
            tab.Header.Opacity = 1;
            ForgetStandIn(arrived ? 250 : 0); // the window opens below it, with Windows' animation
            if (!arrived)
            {
                MovedTab.Remove(file); // too late now: the tab stays here
                SetStatus(stays);
            }
            else if (_tabs.Contains(tab))
            {
                DropTab(keep: false);
                bool last = _tabs.Count == 1;
                foreach (var view in tab.Views) view.Close();
                RemoveTab(tab);
                SetStatus("");
                if (last) CloseWithLastTab(); // if something keeps the window open, it has the start folder
            }
        };
        wait.Start();
    }

    private static MovedFolder Moved(FolderView v)
    {
        var (back, forward) = v.History;
        return new() { Path = v.CurrentPath, Back = back, Forward = forward, Sort = v.Sort, Ascending = v.Ascending, Selected = v.SelectedItems.Take(500).Select(i => i.FullPath).ToArray() };
    }

    /// <summary>The one tab of a window opened for it.</summary>
    private Tab OpenMovedTab(MovedTab moved, bool keepSplit = false)
    {
        if (!keepSplit) Settings.SideSplit = moved.Split;
        var tab = AddTab(FolderView.Exists(moved.First.Path) ? moved.First.Path : StartupFolder(), activate: false);
        ((FolderView)tab.First).TakeOver(moved.First);
        if (moved.Second is not { } second || !FolderView.Exists(second.Path)) return tab;
        AddSecond(tab, second.Path);
        tab.Second!.TakeOver(second);
        tab.OnSecond = moved.OnSecond;
        UpdateTabHeader(tab);
        return tab;
    }

    private StandInWindow? _standIn;
    private bool _standInUsed;
    private DispatcherTimer? _standInGoes;
    internal bool StandInForTest => _standInUsed && _standInGoes == null;

    /// <summary>Some time after the start, when nothing else is to be done.</summary>
    internal void MakeStandIn()
    {
        var wait = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(4) };
        wait.Tick += (_, _) => { wait.Stop(); if (_windowClosed || _standIn != null) return; (_standIn = new StandInWindow()).WarmUp(Width, Height); };
        wait.Start();
    }

    /// <summary>The picture of the new window, at the pointer; null takes it away.</summary>
    private void ShowStandIn(Tab? tab, int x = 0, int y = 0)
    {
        if (tab == null) { ForgetStandIn(0); return; }
        if (!_standInUsed || _standInGoes != null)
        {
            if (Content is not FrameworkElement now) return;
            _standInGoes?.Stop();
            _standInGoes = null;
            bool normal = WindowState == WindowState.Normal;
            (_standIn ??= new StandInWindow()).Picture(now, tab.Icon.Text, tab.Caption, normal ? ActualWidth : RestoreBounds.Width, normal ? ActualHeight : RestoreBounds.Height);
            _standInUsed = true;
        }
        _standIn!.MoveTo(x, y);
    }

    private void ForgetStandIn(int after)
    {
        if (!_standInUsed || _standInGoes != null && after > 0) return;
        _standInGoes?.Stop();
        _standInGoes = null;
        if (after == 0) { _standInUsed = false; _standIn?.PutAway(); return; }
        _standInGoes = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(after) };
        _standInGoes.Tick += (_, _) => ForgetStandIn(0);
        _standInGoes.Start();
    }

    /// <summary>What follows the pointer while a tab is outside the row.</summary>
    private void ShowTabGhost(Tab? tab, Point at = default, bool joins = false)
    {
        if (tab == null)
        {
            if (_tabGhost != null) _tabGhost.IsOpen = false;
            _tabGhost = null;
            return;
        }
        if (_tabGhost == null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 8, 14, 8) };
            row.Children.Add(Theme.Icon("\uE8A7", 13, "Accent"));
            row.Children.Add(new TextBlock { Foreground = Theme.Brush("Fg1"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis });
            _tabGhost = new Popup
            {
                PlacementTarget = this, Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false, StaysOpen = true,
                Child = new Border { Child = row, Background = Theme.Brush("Bg2"), BorderBrush = Theme.Brush("Accent"), BorderThickness = new Thickness(1), CornerRadius = Metrics.Now.RadiusField },
            };
        }
        ((TextBlock)((StackPanel)((Border)_tabGhost.Child).Child).Children[1]).Text = tab.Caption + "  –  " + (joins ? "to this window" : CanMoveOut(tab) ? "new window" : "drop it on the tabs of another window");
        _tabGhost.HorizontalOffset = at.X + 14;
        _tabGhost.VerticalOffset = at.Y + 14;
        _tabGhost.IsOpen = !WindowPlacement.OffscreenForTest;
    }

    internal bool TabGhostShown => _tabGhost != null;
    internal bool IsForMovedTab => _moved != null;
    internal void MoveOutForTest(int index, int x, int y) => MoveOut(_tabs[index], x, y);
}
