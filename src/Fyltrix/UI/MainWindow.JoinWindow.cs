using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>A tab dropped on the tabs of another Fyltrix window joins them. That window is another process: it is asked over
/// <see cref="CopyLink"/> and gets the tab in the same file as a new window does (<see cref="MovedTab"/>).</summary>
public sealed partial class MainWindow
{
    private const string TabOverRequest = "tab over ", TakeTabRequest = "take tab ";
    internal sealed record TabOver(int X, int Y);
    /// <param name="File">What <see cref="MovedTab"/> wrote.</param>
    /// <param name="Last">It is the last tab of a window whose tabs come back at the next start: that is up to the other window now.</param>
    internal sealed record TakeTab(string File, bool Last);

    /// <summary>Opened for a tab from another window, which keeps the tabs, position and size for the next start. Ends when that one closes
    /// because its last tab came here.</summary>
    private bool _guest;
    internal bool IsGuestForTest => _guest;

    /// <summary>Tests: the copy whose row of tabs is at this point of the desktop.</summary>
    internal static Func<int, int, int?>? RowAtForTest;
    /// <summary>The other copies while a tab is being dragged; looked up once for each drag.</summary>
    private IReadOnlyList<int> _joinable = [];

    /// <summary>In the background: looking through all programs takes some time, and the mouse must not wait for it.</summary>
    private void LookForOthers()
    {
        _joinable = [];
        if (CopyLink.OthersForTest != null) { _joinable = CopyLink.Others(); return; }
        Task.Run(CopyLink.Others).ContinueWith(found => { if (found.IsCompletedSuccessfully) _joinable = found.Result; }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    private DispatcherTimer? _overTimer;
    private (int Process, int X, int Y)? _over;
    private bool _overAsking;

    /// <summary>A pinned tab belongs to its window.</summary>
    private bool CanJoin(Tab tab) => tab is { IsFolder: true, Pinned: false, MovingOut: false } && _fullScreen == null && _joinable.Count > 0;

    /// <summary>The Fyltrix window whose row of tabs is under the pointer, or null.</summary>
    private int? RowUnder(Tab tab, int x, int y)
    {
        if (!CanJoin(tab)) return null;
        if (RowAtForTest is { } test) return test(x, y);
        if (WindowPlacement.OffscreenForTest) return null;
        var window = GetAncestor(WindowFromPoint(new DesktopPoint { X = x, Y = y }), 2);
        if (window == IntPtr.Zero || window == new WindowInteropHelper(this).Handle) return null;
        GetWindowThreadProcessId(window, out int process);
        if (!_joinable.Contains(process)) return null;
        var frame = WindowPlacement.OwnerRect(window);
        return y >= frame.Top && y < frame.Top + (TitleBarHeight + 8) * WindowPlacement.ScaleOf(window) ? process : null;
    }

    /// <summary>The other window shows where the tab would go, as long as the pointer is there.</summary>
    private void ShowInOther(int? process, int x, int y)
    {
        _over = process is { } p ? (p, x, y) : null;
        if (_over == null) { _overTimer?.Stop(); _overTimer = null; return; }
        if (_overTimer != null) return;
        _overTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Input, (_, _) => Tell(), Dispatcher);
        Tell();
        async void Tell()
        {
            if (_overAsking || _over is not { } over) return;
            _overAsking = true;
            try { await CopyLink.AskAsync(over.Process, TabOverRequest + JsonSerializer.Serialize(new TabOver(over.X, over.Y)), TimeSpan.FromMilliseconds(600)); }
            finally { _overAsking = false; }
        }
    }

    private async void JoinWindow(Tab tab, int process, int x, int y)
    {
        if (!CanJoin(tab)) return;
        if (tab == _active) View?.EndRename(RenameEnd.Leave);
        string? file = null;
        try
        {
            Settings.Save();
            file = Describe(tab, x, y).Write();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Diagnostics.Log("Tab to another window", ex); SetStatus("The tab could not be moved: " + ex.Message); return; }
        tab.MovingOut = true;
        tab.Header.Opacity = .5;
        if (!WindowPlacement.OffscreenForTest) AllowSetForegroundWindow(process);
        bool last = _tabs.Count == 1 && !_guest;
        var answer = ReadAnswer(await CopyLink.AskAsync(process, TakeTabRequest + JsonSerializer.Serialize(new TakeTab(file, last))));
        if (answer is not { Can: true })
        {
            MovedTab.Remove(file);
            tab.MovingOut = false;
            tab.Header.Opacity = 1;
            SetStatus(answer == null ? "The other window didn't answer, so the tab stays here. It may be an older version of Fyltrix." : "The other window can't take the tab now, so it stays here.");
            return;
        }
        LeaveWhenArrived(tab, file, () => false, "The other window didn't show the tab, so it stays here.");
    }

    /// <summary>Another copy has a tab over this window, or drops it; null when the question is about something else.</summary>
    private (string, Action?)? AnswerJoin(string question)
    {
        bool can = IsLoaded && IsEnabled && !_windowClosed && !_installing && _closedForUpdate == null && !_exitUpdatePreparing && !_inBackground && _fullScreen == null;
        string Reply() => JsonSerializer.Serialize(new OpenAnswer(can, _lastUsed));
        T? Read<T>(string request) where T : class { try { return JsonSerializer.Deserialize<T>(question[request.Length..]); } catch (JsonException) { return null; } }
        if (question.StartsWith(TabOverRequest, StringComparison.Ordinal))
        {
            if (can && Read<TabOver>(TabOverRequest) is { } over) ShowJoinMark(over.X);
            return (Reply(), null);
        }
        if (!question.StartsWith(TakeTabRequest, StringComparison.Ordinal)) return null;
        var take = Read<TakeTab>(TakeTabRequest);
        can &= take != null && File.Exists(take.File);
        return (Reply(), can ? () => Dispatcher.BeginInvoke(() => TakeTabIn(take!)) : null);
    }

    private void TakeTabIn(TakeTab take)
    {
        HideJoinMark();
        if (_windowClosed || MovedTab.Read(take.File) is not { } moved) return; // the other window has given up
        DropTab(keep: false);
        int at = JoinIndex(moved.X);
        var tab = OpenMovedTab(moved, keepSplit: true);
        MoveTab(tab, at);
        ActivateTab(tab);
        if (take.Last && _guest)
        {
            _guest = false;
            if (!SuppressAutomaticChecksForTests) StartUpdateNotifications(); // the other window did this, too
        }
        moved.Arrived();
        ComeForward();
        View?.FocusList();
    }

    // ------------------------------------------------------------------ where it goes

    /// <summary>The place in the row for a tab dropped at this point of the desktop, behind the pinned ones.</summary>
    private int JoinIndex(int x)
    {
        double at = _tabStrip.PointFromScreen(new Point(x, 0)).X;
        int index = 0;
        while (index < _tabs.Count && at > _tabs[index].Header.TranslatePoint(new Point(_tabs[index].Header.ActualWidth / 2, 0), _tabStrip).X) index++;
        return Math.Max(index, _tabs.Count(t => t.Pinned));
    }

    private JoinMark? _joinMark;
    private DispatcherTimer? _joinMarkTimer;
    internal double? JoinMarkForTest => _joinMark?.X;

    private void ShowJoinMark(int x)
    {
        int at = JoinIndex(x);
        double edge = at == 0 ? 1 : _tabs[at - 1].Header.TranslatePoint(new Point(_tabs[at - 1].Header.ActualWidth, 0), _tabStrip).X;
        if (_joinMark == null)
        {
            if (AdornerLayer.GetAdornerLayer(_tabStrip) is not { } layer) return;
            layer.Add(_joinMark = new JoinMark(_tabStrip));
            _joinMarkTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Normal, (_, _) => HideJoinMark(), Dispatcher);
        }
        _joinMark.X = edge;
        _joinMark.InvalidateVisual();
        _joinMarkTimer!.Stop(); // the pointer is still there
        _joinMarkTimer.Start();
    }

    private void HideJoinMark()
    {
        _joinMarkTimer?.Stop();
        if (_joinMark != null) AdornerLayer.GetAdornerLayer(_tabStrip)?.Remove(_joinMark);
        (_joinMark, _joinMarkTimer) = (null, null);
    }

    /// <summary>A line between two tabs.</summary>
    private sealed class JoinMark : Adorner
    {
        internal double X;
        internal JoinMark(UIElement row) : base(row) => IsHitTestVisible = false;
        protected override void OnRender(DrawingContext dc) =>
            dc.DrawRoundedRectangle(Theme.Brush("Accent"), null, new Rect(Math.Max(0, X - 1.5), 6, 3, Math.Max(0, AdornedElement.RenderSize.Height - 10)), 1.5, 1.5);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DesktopPoint { public int X, Y; }
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(DesktopPoint point);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint which);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);

    internal void JoinForTest(int index, int process, int x) { LookForOthers(); JoinWindow(_tabs[index], process, x, 0); }
    internal int ScreenXOfTab(int index, double part) => (int)_tabs[index].Header.PointToScreen(new Point(_tabs[index].Header.ActualWidth * part, 0)).X;
}
