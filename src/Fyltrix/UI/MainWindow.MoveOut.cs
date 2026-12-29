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
            Settings.Save(); // the new window starts with what is chosen here
            file = new MovedTab
            {
                First = Moved((FolderView)tab.First), Second = tab.Second is { } second ? Moved(second) : null, OnSecond = tab.OnSecond, Split = Settings.SideSplit, X = x, Y = y,
                Width = WindowState == WindowState.Normal ? ActualWidth : RestoreBounds.Width, Height = WindowState == WindowState.Normal ? ActualHeight : RestoreBounds.Height,
            }.Write();
            if (OpenMovedTabForTest is { } test) { if (!test(file)) throw new InvalidOperationException("It did not start."); }
            else
            {
                var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
                info.ArgumentList.Add(MovedTab.Argument);
                info.ArgumentList.Add(file);
                started = Process.Start(info);
            }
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
        var clock = Stopwatch.StartNew();
        var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        wait.Tick += (_, _) =>
        {
            bool arrived = !File.Exists(file);
            if (!arrived && clock.Elapsed < MoveOutLimit && started is not { HasExited: true }) return;
            wait.Stop();
            started?.Dispose();
            tab.MovingOut = false;
            tab.Header.Opacity = 1;
            if (!arrived)
            {
                MovedTab.Remove(file); // too late now: the tab stays here
                SetStatus("The new window did not open, so the tab stays here.");
            }
            else if (_tabs.Contains(tab))
            {
                DropTab(keep: false);
                foreach (var view in tab.Views) view.Close();
                RemoveTab(tab);
                SetStatus("");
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
    private void OpenMovedTab(MovedTab moved)
    {
        Settings.SideSplit = moved.Split;
        var tab = AddTab(FolderView.Exists(moved.First.Path) ? moved.First.Path : StartupFolder(), activate: false);
        ((FolderView)tab.First).TakeOver(moved.First);
        if (moved.Second is not { } second || !FolderView.Exists(second.Path)) return;
        AddSecond(tab, second.Path);
        tab.Second!.TakeOver(second);
        tab.OnSecond = moved.OnSecond;
    }

    /// <summary>What follows the pointer while a tab is outside the row.</summary>
    private void ShowTabGhost(Tab? tab, Point at = default)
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
            row.Children.Add(new TextBlock { Text = tab.Caption + "  –  new window", Foreground = Theme.Brush("Fg1"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis });
            _tabGhost = new Popup
            {
                PlacementTarget = this, Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false, StaysOpen = true,
                Child = new Border { Child = row, Background = Theme.Brush("Bg2"), BorderBrush = Theme.Brush("Accent"), BorderThickness = new Thickness(1), CornerRadius = Metrics.Now.RadiusField },
            };
        }
        _tabGhost.HorizontalOffset = at.X + 14;
        _tabGhost.VerticalOffset = at.Y + 14;
        _tabGhost.IsOpen = !WindowPlacement.OffscreenForTest;
    }

    internal bool TabGhostShown => _tabGhost != null;
    internal bool IsForMovedTab => _moved != null;
    internal void MoveOutForTest(int index, int x, int y) => MoveOut(_tabs[index], x, y);
}
