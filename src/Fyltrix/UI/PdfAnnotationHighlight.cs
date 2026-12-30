using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>
/// The outline around a comment whose position was confirmed exactly. It stays until another comment is chosen, and goes with the
/// page: the viewer says only about twelve times a second where a moving page is, so the outline would trail behind the text; it is
/// hidden while the page moves and shown at the new place as soon as it rests. Never drawn on the PDF itself.
/// A window of its own, because nothing of WPF can be drawn above the viewer; it belongs to the Fyltrix window, so it is never above
/// other programs, takes no clicks and no focus.
/// </summary>
internal sealed class PdfAnnotationHighlight : IDisposable
{
    private const double Pad = 3;
    /// <summary>How often the page is looked at, and how long it must not have moved.</summary>
    private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(60);
    private const int RestingLooks = 3;
    private readonly FrameworkElement _viewer;
    private readonly string _colour;
    private HwndSource? _window;
    private Border? _box;
    private int _version;
    private Rect? _at;
    private bool _onScreen;
    private int _resting;

    /// <summary>A comment is outlined, also while the outline waits for the page to rest or to be in view again.</summary>
    internal bool IsShown { get; private set; }
    /// <summary>The outline is to be seen at this moment.</summary>
    internal bool IsVisible => IsShown && _onScreen;
    /// <summary>The outlined area relative to the viewer (device-independent units), including padding.</summary>
    internal Rect Area { get; private set; } = Rect.Empty;

    internal PdfAnnotationHighlight(FrameworkElement viewer, string colour = "Accent") => (_viewer, _colour) = (viewer, colour);

    /// <param name="screen">The comment on the screen, in pixels.</param>
    /// <param name="viewport">The part of the viewer that shows pages, in pixels: the outline is cut off there.</param>
    /// <param name="where">Where both are now; null while the comment is out of view or its place isn't certain. Runs on the
    /// accessibility thread.</param>
    internal void Show(Rect screen, Rect viewport, Func<(Rect Comment, Rect Viewport)?>? where)
    {
        Hide();
        IsShown = true;
        Place(screen, viewport);
        if (where != null) Follow(where, ++_version);
    }

    internal void Hide()
    {
        _version++;
        IsShown = false;
        _at = null;
        Area = Rect.Empty;
        Conceal();
    }

    /// <summary>The page is about to move (wheel, keys): don't wait until the viewer says so.</summary>
    internal void Moving() { if (IsShown) { _at = null; _resting = -1; Conceal(); } }

    private async void Follow(Func<(Rect Comment, Rect Viewport)?> where, int version)
    {
        (Rect Comment, Rect Viewport)? last = null;
        _resting = 0;
        try
        {
            while (true)
            {
                await Task.Delay(Every);
                if (version != _version) return;
                var now = await NativePdfAccess.OnWorker(where);
                if (version != _version) return;
                if (now == null) { Moving(); last = null; continue; }
                _resting = now == last ? _resting + 1 : Math.Min(_resting, 0);
                last = now;
                if (_at == now.Value.Comment) continue;     // where it is outlined already
                if (_resting >= RestingLooks) Place(now.Value.Comment, now.Value.Viewport);
                else if (_onScreen) Moving();
            }
        }
        catch (Exception ex) when (ex is System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException)
        {
            if (version == _version) Hide(); // the viewer has another document
        }
    }

    private void Place(Rect comment, Rect viewport)
    {
        _at = comment;
        if (PresentationSource.FromVisual(_viewer) is not HwndSource { CompositionTarget: { } target } owner) { Conceal(); return; }
        double sx = target.TransformToDevice.M11, sy = target.TransformToDevice.M22;
        var whole = new Rect(comment.X - Pad * sx, comment.Y - Pad * sy, Math.Max(6, comment.Width + 2 * Pad * sx), Math.Max(6, comment.Height + 2 * Pad * sy));
        try { Area = new Rect(_viewer.PointFromScreen(whole.TopLeft), _viewer.PointFromScreen(whole.BottomRight)); }
        catch (InvalidOperationException) { Conceal(); return; }
        var seen = Rect.Intersect(whole, viewport);
        if (seen.IsEmpty || seen.Width < 2 || seen.Height < 2 || !_viewer.IsVisible) { Conceal(); return; }

        if (_window == null || _window.IsDisposed)
        {
            _box = new Border { BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            _window = new HwndSource(new HwndSourceParameters("Fyltrix comment outline")
            {
                ParentWindow = owner.Handle, UsesPerPixelOpacity = true, Width = 1, Height = 1, PositionX = (int)seen.X, PositionY = (int)seen.Y,
                WindowStyle = unchecked((int)0x80000000),                // WS_POPUP, not visible yet
                ExtendedWindowStyle = 0x08000000 | 0x00000080 | 0x00000020, // no activation, not in Alt+Tab, clicks go through
            }) { RootVisual = new Grid { Children = { _box }, ClipToBounds = true, IsHitTestVisible = false } };
        }
        _box!.BorderBrush = Theme.Brush(_colour);
        double x = _window.CompositionTarget!.TransformToDevice.M11, y = _window.CompositionTarget.TransformToDevice.M22;
        _box.Width = whole.Width / x; _box.Height = whole.Height / y;
        _box.Margin = new Thickness((whole.X - seen.X) / x, (whole.Y - seen.Y) / y, 0, 0);
        SetWindowPos(_window.Handle, IntPtr.Zero, (int)Math.Round(seen.X), (int)Math.Round(seen.Y), (int)Math.Ceiling(seen.Width), (int)Math.Ceiling(seen.Height),
            0x0004 | 0x0010 | 0x0040); // keep the order, don't activate, show
        _onScreen = true;
    }

    private void Conceal()
    {
        if (!_onScreen) return;
        _onScreen = false;
        if (_window is { IsDisposed: false }) ShowWindow(_window.Handle, 0);
    }

    public void Dispose()
    {
        Hide();
        _window?.Dispose();
        _window = null;
    }

    internal IntPtr WindowForTest => _window?.Handle ?? IntPtr.Zero;

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
}
