using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Document-scoped, public Windows accessibility scrolling. No browser internals or global input.</summary>
internal sealed class NativePdfAccess : IDisposable
{
    // Each scroll link has a thread of its own: a question to a viewer that is just being closed can hang for up to half a minute, and
    // the next comparison must not wait for that. No accessibility events are registered: signing them on and off can take Windows two
    // seconds for every window on the desktop that doesn't answer. The positions are read instead (Look), which only asks the viewers.
    private readonly Dispatcher _worker = StartWorker("PDF accessibility");
    private static Dispatcher StartWorker(string name)
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = name };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        ready.Wait();
        return dispatcher!;
    }
    internal Action<string>? Trace; // Optional regression diagnostics; no formatting/work when unset.
    private DispatcherTimer? _startup, _acknowledgement, _look;
    private static readonly TimeSpan LookMoving = TimeSpan.FromMilliseconds(40), LookResting = TimeSpan.FromMilliseconds(150);
    private readonly double[] _seen = { double.NaN, double.NaN };
    private long _movedAt, _looks;
    private readonly double[] _desired = { double.NaN, double.NaN }, _inFlight = { double.NaN, double.NaN };
    private readonly long[] _sentAt = new long[2];
    private readonly int[] _attempts = new int[2];
    internal sealed record Geometry(System.Windows.Rect Bounds, double ScrollableHeight);
    private readonly Geometry?[] _geometry = new Geometry?[2];
    private readonly double[] _lastPercent = { double.NaN, double.NaN };
    private long _wheelAt;
    private int _wheelSource;
    private int _metricsQueued;
    private long _interactionAt;
    private int _interactionSource;
    private long _navigatedAt; // worker only: an explicit page choice is still moving both panes
    private int _disposeRequested;
    private readonly AutomationElement?[] _roots = new AutomationElement?[2], _documents = new AutomationElement?[2];
    private readonly ScrollPattern?[] _scroll = new ScrollPattern?[2];
    private readonly record struct PendingScroll(double Percent, double Tolerance, long SentAt);
    private readonly List<PendingScroll>[] _pendingEchoes = { new(), new() };
    private readonly object _echoGate = new();
    private int _appliedUpdates;
    internal int AppliedUpdates => Volatile.Read(ref _appliedUpdates);
    private readonly IntPtr[] _handles;
    private readonly Action<bool, bool, string?> _status;
    private readonly object _pendingGate = new();
    private int _pendingSide;
    private double _pendingPercent;
    private bool _scrollQueued;
    private volatile bool _stopped, _enabled, _leftAvailable, _rightAvailable;
    internal bool LeftAvailable => _leftAvailable;
    internal bool RightAvailable => _rightAvailable;
    internal bool MatchesHandles(IntPtr left, IntPtr right) => _handles[0] == left && _handles[1] == right;
    internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal NativePdfAccess(IntPtr left, IntPtr right, Action<bool, bool, string?> status)
    {
        _handles = new[] { left, right };
        _status = status;
        Enqueue(Start);
    }

    /// <summary>Runs accessibility reads and scrolling away from the UI thread, each on its own: one that hangs holds up no other.</summary>
    internal static Task<T> OnWorker<T>(Func<T> work) => Task.Run(work);

    internal static TimeSpan AnswerWithin = TimeSpan.FromSeconds(3); // tests shorten it
    /// <summary>Tests: runs before every look for the documents.</summary>
    internal static Action? BeforeLookingForTest;

    /// <summary>Asks a viewer what is in it. That takes some milliseconds, but while the viewer is replacing its document the question can hang
    /// for half a minute, and asking anew is answered at once. So nobody waits longer than a few seconds for one question.</summary>
    /// <returns>null: nothing found, or no answer in time. All callers ask again.</returns>
    internal static T? Ask<T>(Func<T?> question) where T : class
    {
        var answer = Task.Factory.StartNew(() => { BeforeLookingForTest?.Invoke(); return question(); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try { if (answer.Wait(AnswerWithin)) return answer.Result; }
        catch (AggregateException ex) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex.InnerException!); }
        return null;
    }

    /// <summary>After a comment reveal scrolled one side natively: align the other side under the usual sync rules
    /// (the reveal is an explicit navigation, like Go to page).</summary>
    internal void AlignPeerAfterReveal(int side)
    {
        PreferNativeInput(side);
        Enqueue(() =>
        {
            if (_enabled && _scroll[side] != null) Synchronize(side, _scroll[side]!.Current.VerticalScrollPercent);
        });
    }

    private void Enqueue(Action action)
    {
        if (_stopped) return;
        _worker.BeginInvoke(new Action(() =>
        {
            if (_stopped) return;
            try { action(); }
            catch (Exception ex)
            {
                Diagnostics.Log("Native PDF accessibility", ex);
                _status(false, false, "Native PDF accessibility scrolling is unavailable.");
                Dispose();
            }
        }));
    }

    private void Start()
    {
        for (int side = 0; side < 2; side++)
            if (_handles[side] != IntPtr.Zero) _roots[side] = AutomationElement.FromHandle(_handles[side]);
        _acknowledgement = new DispatcherTimer(DispatcherPriority.Background, _worker) { Interval = TimeSpan.FromMilliseconds(200) };
        _acknowledgement.Tick += (_, _) => CheckAcknowledgements();
        _look = new DispatcherTimer(DispatcherPriority.Background, _worker) { Interval = LookResting };
        _look.Tick += (_, _) => { if (!_stopped) Look(); };
        _look.Start();
        RetryDiscovery();
    }

    /// <summary>What moved since the last look? About a seventh of a millisecond per viewer; more often while something moves.</summary>
    private void Look()
    {
        bool sizes = ++_looks % 4 == 0;
        for (int side = 0; side < 2; side++)
        {
            if (_scroll[side] is not { } scroll) continue;
            if (_handles[side] != IntPtr.Zero && IsIconic(GetAncestor(_handles[side], 2))) continue; // minimised
            try
            {
                double percent = scroll.Current.VerticalScrollPercent;
                if (sizes) UpdateGeometry(side);
                if (percent < 0 || percent == _seen[side]) continue;
                // On its way to where it was sent: not the user's doing. Looked at again when it is there, or late.
                if (!double.IsNaN(_inFlight[side]) && !IsEcho(side, percent) && Stopwatch.GetElapsedTime(_sentAt[side]).TotalMilliseconds < 400) continue;
                _seen[side] = percent;
                Interlocked.Exchange(ref _movedAt, Stopwatch.GetTimestamp());
                Trace?.Invoke($"event {side} {percent}");
                QueueScroll(side, percent);
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                // the viewer has a new document, or none
                Trace?.Invoke($"document gone {side}: {ex.GetType().Name}");
                Lost(side, null);
            }
        }
        long moved = Interlocked.Read(ref _movedAt);
        var next = moved != 0 && Stopwatch.GetElapsedTime(moved).TotalSeconds < 1 ? LookMoving : LookResting;
        if (_look != null && _look.Interval != next) _look.Interval = next;
    }

    private bool IsEcho(int side, double percent)
    {
        lock (_echoGate) return _pendingEchoes[side].Exists(echo => Math.Abs(percent - echo.Percent) <= echo.Tolerance);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint which);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);

    internal static TimeSpan LookOftenFor = TimeSpan.FromSeconds(10); // tests shorten it

    /// <summary>Looks for the documents until both are there: often at first, then every two seconds, because a PDF can wait for its
    /// password for as long as the user likes. A new or reloaded document is reported by its pane (<see cref="Refresh"/>).</summary>
    private void RetryDiscovery()
    {
        _startup?.Stop();
        var deadline = Stopwatch.StartNew();
        _startup = new DispatcherTimer(DispatcherPriority.Background, _worker) { Interval = TimeSpan.FromMilliseconds(200) };
        _startup.Tick += (_, _) =>
        {
            if (_stopped) { _startup?.Stop(); return; }
            Discover();
            bool missing = _handles[0] != IntPtr.Zero && !_leftAvailable || _handles[1] != IntPtr.Zero && !_rightAvailable;
            if (!missing) _startup?.Stop();
            else if (deadline.Elapsed >= LookOftenFor && _startup is { Interval.TotalSeconds: < 1 } often)
            {
                often.Interval = TimeSpan.FromSeconds(2);
                _status(_leftAvailable, _rightAvailable,
                    "Native PDF scrolling is unavailable until both viewers expose a scrollable document.");
            }
        };
        _startup.Start();
        Discover();
    }

    internal void Refresh(int side)
    {
        Enqueue(() =>
        {
            Trace?.Invoke($"refresh {side}");
            Lost(side, null);
        });
    }

    private void Lost(int side, string? message)
    {
        DetachDocument(side);
        if (side == 0) _leftAvailable = false; else _rightAvailable = false;
        _status(_leftAvailable, _rightAvailable, message);
        RetryDiscovery();
    }

    private void Cleanup()
    {
        _startup?.Stop();
        _acknowledgement?.Stop();
        _look?.Stop();
        _startup = _acknowledgement = _look = null;
        for (int side = 0; side < 2; side++) DetachDocument(side);
        _roots[0] = _roots[1] = null;
        Completion.TrySetResult();
        _worker.BeginInvokeShutdown(DispatcherPriority.Background);
    }

    private void DetachDocument(int side)
    {
        _documents[side] = null;
        _seen[side] = double.NaN;
        _scroll[side] = null;
        _desired[side] = _inFlight[side] = double.NaN;
        Volatile.Write(ref _geometry[side], null);
        Volatile.Write(ref _lastPercent[side], double.NaN);
        _attempts[side] = 0;
        lock (_echoGate) _pendingEchoes[side].Clear();
    }

    private (AutomationElement? Document, ScrollPattern? Pattern) FindDocument(int side)
    {
        if (_roots[side] is not { } root) return (null, null);
        var found = Ask(() =>
        {
            foreach (AutomationElement candidate in root.FindAll(TreeScope.Subtree, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)))
                if (candidate.TryGetCurrentPattern(ScrollPattern.Pattern, out var value) && ((ScrollPattern)value).Current.VerticallyScrollable)
                    return Tuple.Create(candidate, (ScrollPattern)value);
            return null;
        });
        return (found?.Item1, found?.Item2);
    }

    private void Discover()
    {
        for (int side = 0; side < 2; side++)
        {
            if (_roots[side] == null) continue;
            try
            {
                var (document, pattern) = FindDocument(side);
                if (document == null) continue;
                bool changed = _documents[side] == null || !Automation.Compare(_documents[side]!, document);
                if (changed)
                {
                    Trace?.Invoke($"replace document {side}");
                    DetachDocument(side);
                }
                _documents[side] = document;
                _scroll[side] = pattern;
                UpdateGeometry(side);
                double now = pattern!.Current.VerticalScrollPercent;
                Volatile.Write(ref _lastPercent[side], now);
                if (changed) _seen[side] = now; // where it opens is no movement
                if (side == 0) _leftAvailable = true; else _rightAvailable = true;
                if (changed)
                {
                    _status(_leftAvailable, _rightAvailable, null);
                    if (_leftAvailable && _rightAvailable && _enabled) AlignLeft();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ElementNotAvailableException) { }
        }
    }

    private void QueueScroll(int side, double percent)
    {
        if (_stopped) return;
        Volatile.Write(ref _lastPercent[side], percent);
        // Both native viewers already received this wheel gesture. Accessibility updates
        // arrive later and must not restart/jump either viewer's native scroll animation.
        if (Interlocked.Read(ref _wheelAt) != 0) return;
        lock (_echoGate)
        {
            var echoes = _pendingEchoes[side];
            echoes.RemoveAll(echo => Stopwatch.GetElapsedTime(echo.SentAt).TotalSeconds > 2);
            int match = echoes.FindIndex(echo => Math.Abs(percent-echo.Percent) <= echo.Tolerance);
            if (match >= 0)
            {
                double tolerance = echoes[match].Tolerance;
                echoes.RemoveAt(match);
                Enqueue(() => Acknowledged(side, percent, tolerance));
                return;
            }
        }
        if (!_enabled) return;
        if (!IsPreferredSource(side)) return;
        lock (_pendingGate)
        {
            _pendingSide = side; _pendingPercent = percent;
            if (_scrollQueued) return;
            _scrollQueued = true;
        }
        Enqueue(() =>
        {
            int source; double position;
            lock (_pendingGate) { source = _pendingSide; position = _pendingPercent; _scrollQueued = false; }
            // A late report of where a pane was before a comment was chosen must not take the choice back.
            if (Navigating()) return;
            Synchronize(source, position);
        });
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct ClientRect { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr window, out ClientRect rectangle);

    private void UpdateGeometry(int side)
    {
        if (_documents[side] == null || _scroll[side] == null) return;
        try
        {
            var bounds = _documents[side]!.Current.BoundingRectangle;
            var view = _scroll[side]!.Current.VerticalViewSize;
            double range = bounds.Height * (100 / Math.Max(.001, view) - 1);
            Volatile.Write(ref _geometry[side], new Geometry(bounds, range));
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ElementNotAvailableException)
        { Volatile.Write(ref _geometry[side], null); }
    }

    internal void RefreshGeometry()
    {
        if (Interlocked.Exchange(ref _metricsQueued, 1) == 0)
            Enqueue(() => { Interlocked.Exchange(ref _metricsQueued, 0); UpdateGeometry(0); UpdateGeometry(1); });
    }

    internal bool TryWheelGeometry(int source, out Geometry? from, out Geometry? to)
    {
        from = Volatile.Read(ref _geometry[source]);
        to = Volatile.Read(ref _geometry[1-source]);
        return _enabled && !_stopped && _leftAvailable && _rightAvailable &&
            from is { ScrollableHeight: > 0 } && to is { ScrollableHeight: > 0 } &&
            !from.Bounds.IsEmpty && !to.Bounds.IsEmpty;
    }

    internal void BeginNativeWheel(int source)
    {
        Volatile.Write(ref _wheelSource, source);
        Interlocked.Exchange(ref _wheelAt, Stopwatch.GetTimestamp());
        Enqueue(() =>
        {
            _navigatedAt = 0;
            _desired[0] = _desired[1] = _inFlight[0] = _inFlight[1] = double.NaN;
            lock (_echoGate) { _pendingEchoes[0].Clear(); _pendingEchoes[1].Clear(); }
            _acknowledgement?.Start();
        });
    }

    internal void CancelNativeWheel() => Interlocked.Exchange(ref _wheelAt, 0);

    internal void PreferNativeInput(int source)
    {
        Volatile.Write(ref _interactionSource, source);
        Interlocked.Exchange(ref _interactionAt, Stopwatch.GetTimestamp());
        long moved = Interlocked.Read(ref _movedAt);
        if (moved == 0 || Stopwatch.GetElapsedTime(moved).TotalMilliseconds > 500) // a key or mouse button in a viewer: it may move now
        {
            Interlocked.Exchange(ref _movedAt, Stopwatch.GetTimestamp());
            Enqueue(() => { if (_look != null && _look.Interval != LookMoving) _look.Interval = LookMoving; });
        }
        if (Interlocked.Exchange(ref _wheelAt, 0) == 0) return;
        Enqueue(() =>
        {
            _desired[0] = _desired[1] = _inFlight[0] = _inFlight[1] = double.NaN;
            _acknowledgement?.Stop();
        });
    }

    private bool IsPreferredSource(int source)
    {
        long interaction = Interlocked.Read(ref _interactionAt);
        return interaction == 0 || Stopwatch.GetElapsedTime(interaction).TotalMilliseconds >= 500 || source == Volatile.Read(ref _interactionSource);
    }

    private bool Navigating()
    {
        if (_navigatedAt == 0) return false;
        bool moving = !double.IsNaN(_desired[0]) || !double.IsNaN(_desired[1]) || !double.IsNaN(_inFlight[0]) || !double.IsNaN(_inFlight[1]);
        if (moving && Stopwatch.GetElapsedTime(_navigatedAt).TotalSeconds < 2) return true;
        _navigatedAt = 0;
        return false;
    }

    private double Epsilon(int side)
    {
        var state = _scroll[side]!.Current;
        double height = _documents[side]!.Current.BoundingRectangle.Height;
        // Accessibility can temporarily report empty screen bounds for offscreen/covered
        // browser fragments. Use the host's real client size rather than a 100% tolerance.
        if (height <= 0 && GetClientRect(_handles[side], out var client)) height = client.Bottom-client.Top;
        double range = height * (100 / Math.Max(.001, state.VerticalViewSize) - 1);
        double tolerance = range > 0 ? Math.Min(.1, 100 / range) : .01;
        Trace?.Invoke($"geometry {side}: height={height}, view={state.VerticalViewSize}, tolerance={tolerance}");
        return tolerance;
    }

    private void Synchronize(int source, double percent)
    {
        if (!_enabled || _scroll[source] == null || _scroll[1-source] == null || percent < 0 || !IsPreferredSource(source)) return;
        // Source input supersedes an older requested alignment of this pane.
        _desired[source] = double.NaN;
        int target = 1-source;
        _desired[target] = Math.Clamp(percent, 0, 100);
        SendDesired(target);
    }

    private void SendDesired(int side)
    {
        if (!_enabled || double.IsNaN(_desired[side])) return;
        if (!double.IsNaN(_inFlight[side])) { _acknowledgement?.Start(); return; }
        try
        {
            var (document, pattern) = FindDocument(side);
            if (document == null || pattern == null) return;
            _scroll[side] = pattern;
            double position = _desired[side], tolerance = Epsilon(side);
            if (Math.Abs(pattern.Current.VerticalScrollPercent-position) <= tolerance)
            { _desired[side] = double.NaN; return; }
            // A native action can return before it completes, and overlapping actions may
            // be ignored. Keep only the newest goal; send it after the preceding action's ack.
            _inFlight[side] = position;
            _sentAt[side] = Stopwatch.GetTimestamp();
            lock (_echoGate)
            {
                var echoes = _pendingEchoes[side];
                echoes.RemoveAll(echo => Stopwatch.GetElapsedTime(echo.SentAt).TotalSeconds > 2);
                echoes.Add(new PendingScroll(position, tolerance, _sentAt[side]));
            }
            Interlocked.Increment(ref _appliedUpdates);
            pattern.SetScrollPercent(ScrollPattern.NoScroll, position);
            _acknowledgement?.Start();
            Trace?.Invoke($"sent {side} {position}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ElementNotAvailableException)
        {
            Lost(side, "Reconnecting native PDF scrolling...");
        }
    }

    private void Acknowledged(int side, double percent, double tolerance)
    {
        if (double.IsNaN(_inFlight[side]) || Math.Abs(percent-_inFlight[side]) > tolerance) return;
        _inFlight[side] = double.NaN;
        _attempts[side] = 0;
        if (Math.Abs(percent-_desired[side]) <= tolerance) _desired[side] = double.NaN;
        if (_enabled) SendDesired(side);
    }

    private void CheckAcknowledgements()
    {
        long wheelAt = Interlocked.Read(ref _wheelAt);
        if (wheelAt != 0)
        {
            // A gesture-local settle check, not a continuous position poll. Native inertia
            // runs uninterrupted; correct any scaled/rounded residual once the gesture rests.
            if (Stopwatch.GetElapsedTime(wheelAt).TotalMilliseconds < 650) return;
            if (Interlocked.CompareExchange(ref _wheelAt, 0, wheelAt) != wheelAt) return;
            int source = Volatile.Read(ref _wheelSource);
            double percent = Volatile.Read(ref _lastPercent[source]);
            if (_enabled && !double.IsNaN(percent)) Synchronize(source, percent);
        }
        bool waiting = false;
        for (int side = 0; side < 2; side++)
        {
            if (!_enabled || double.IsNaN(_inFlight[side])) continue;
            waiting = true;
            if (Stopwatch.GetElapsedTime(_sentAt[side]).TotalMilliseconds < 500) continue;
            // Only outstanding actions have a bounded watchdog. There is no idle scroll poll.
            _inFlight[side] = double.NaN;
            if (++_attempts[side] <= 3) SendDesired(side);
            else
            {
                _desired[side] = double.NaN;
                _enabled = false;
                _status(_leftAvailable, _rightAvailable, "Native PDF scrolling did not respond. Reload the PDF to reconnect.");
            }
        }
        if (!waiting) _acknowledgement?.Stop();
    }

    internal void EnableSync(bool enabled)
    {
        Trace?.Invoke($"enable {enabled}");
        _enabled = enabled;
        if (!enabled) CancelNativeWheel();
        Enqueue(() =>
        {
            if (!enabled) { _desired[0] = _desired[1] = double.NaN; _acknowledgement?.Stop(); }
            else if (_enabled) AlignLeft();
        });
    }

    private void AlignLeft()
    {
        if (_scroll[0] == null || _scroll[1] == null) return;
        double percent = _scroll[0]!.Current.VerticalScrollPercent;
        Synchronize(0, Math.Max(0, percent));
    }

    internal void GoToPage(int side, int page, IReadOnlyList<double> heights)
    {
        PreferNativeInput(side); // an explicit comment-page choice supersedes a preceding wheel gesture
        Enqueue(() =>
        {
            if (_scroll[side] == null || page < 1 || page > heights.Count) return;
            try
            {
                double fraction = heights.Take(page-1).Sum() / heights.Sum();
                double viewport = _scroll[side]!.Current.VerticalViewSize / 100;
                // Move slightly inside the requested page to account for native inter-page separators.
                if (page > 1) fraction += heights[page-1] / heights.Sum() * .02;
                double percent = Math.Clamp(100 * fraction / Math.Max(.0001, 1-viewport), 0, 100);
                if (!_enabled)
                {
                    var (_, pattern) = FindDocument(side);
                    if (pattern != null) pattern.SetScrollPercent(ScrollPattern.NoScroll, percent);
                    return;
                }
                // Explicit navigation may not emit a fresh source accessibility event
                // (e.g. the requested page is already visible or a comments popup has focus).
                Synchronize(side, percent);
                // The viewer ignores a move while an earlier one is still running, and the page
                // would be lost. Send it like an alignment: after the earlier one, and again if needed.
                _attempts[side] = 0;
                _desired[side] = percent;
                SendDesired(side);
                _navigatedAt = Stopwatch.GetTimestamp();
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or ElementNotAvailableException)
            { _status(_leftAvailable, _rightAvailable, "Use the native page control to navigate this PDF."); }
        });
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeRequested, 1) != 0) return;
        _enabled = false;
        _stopped = true;
        _worker.BeginInvoke(new Action(Cleanup));
    }
}
