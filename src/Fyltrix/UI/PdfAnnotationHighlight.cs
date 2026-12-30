using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>
/// The outline around a comment whose position was confirmed exactly. It stays until another comment is chosen. Normally it is a frame
/// inside the viewer's page (<see cref="PdfPageOutline"/>) and moves with the text. Where that isn't possible it is a window above the
/// viewer: the viewer says only about twelve times a second where a moving page is, so that one is hidden while the page moves and
/// shown at the new place when it rests. It belongs to the Fyltrix window, so it is never above other programs, and takes no clicks
/// and no focus.
/// </summary>
internal sealed class PdfAnnotationHighlight : IDisposable
{
    private const double Pad = 1, Ring = 3; // the dashes lie on the comment's edge, the ring around them
    /// <summary>How often the page is looked at, and how long it must not have moved.</summary>
    private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(60);
    private const int RestingLooks = 3;
    private readonly Preview.PreviewPane _viewer;
    private readonly PdfPageOutline _page;
    private readonly string _colour;
    private HwndSource? _window;
    private Border? _box;
    private System.Windows.Shapes.Rectangle? _dashes;
    private int _version;
    private Rect? _at;
    private bool _onScreen;
    private int _resting;
    /// <summary>What was heard from the viewer last, for finding out why nothing is outlined.</summary>
    internal string LastHeard { get; private set; } = "";

    /// <summary>A comment is outlined, also while the outline waits for the page to rest or to be in view again.</summary>
    internal bool IsShown { get; private set; }
    /// <summary>The outline is to be seen at this moment.</summary>
    internal bool IsVisible => IsShown && (_onScreen || InPage);
    /// <summary>The outlined area relative to the viewer (device-independent units), including padding.</summary>
    internal Rect Area { get; private set; } = Rect.Empty;

    internal PdfAnnotationHighlight(Preview.PreviewPane viewer, string colour = "Accent") => (_viewer, _colour, _page) = (viewer, colour, new PdfPageOutline(viewer));

    /// <summary>The outline is part of the page and moves with it.</summary>
    internal bool InPage { get; private set; }
    internal PdfPageOutline Page => _page;

    /// <summary>Outlines the comment by the viewer's layout, and scrolls to it. False when the layout doesn't say for certain where it is.</summary>
    /// <param name="where">Finds out where the comment is on the screen: looked at later, in case the pages are laid out differently.</param>
    internal async Task<bool> ShowByLayoutAsync(Core.Pdf.PdfRect target, int page, IReadOnlyList<Core.Pdf.PdfPageGeometry> pages, bool bring, Func<Task<RevealResult>> where)
    {
        Hide();
        int version = _version;
        if (!await _page.PlaceByLayoutAsync(target, page, pages, Theme.Colors[_colour], bring, version)) return false;
        if (version != _version) { _ = _page.RemoveAsync(_version); return true; }
        IsShown = InPage = true;
        if (await _page.InViewerAsync() is { } at && version == _version) Area = Rect.Inflate(at, Pad, Pad);
        if (version != _version) return true;
        _ = Later();
        return true;

        async Task Later()
        {
            await Task.Delay(1000);
            if (version != _version) return;
            var found = await where();
            if (version == _version && found.Where != null) FollowZoom(found.Where, null, version);
        }
    }

    /// <summary>Outlines the comment. False when it can't be outlined, because its horizontal place couldn't be made certain.</summary>
    /// <param name="bring">Scroll sideways to it when it is outside the visible width.</param>
    internal async Task<bool> ShowAsync(RevealResult found, bool bring = true)
    {
        Hide();
        int version = _version;
        IsShown = true;
        if (found.Where is { } where)
            for (int i = 0; i < 30; i++)
            {
                var spot = await NativePdfAccess.OnWorker(() => { try { return where(); } catch (Exception ex) when (Gone(ex)) { return null; } });
                if (version != _version) return true;
                bool? placed = spot == null ? null : await _page.PlaceAsync(spot, Theme.Colors[_colour], bring, number: version);
                if (version != _version) { if (placed == true) _ = _page.RemoveAsync(_version); return true; }
                if (placed == true) { InPage = true; SetArea(spot!.Comment); FollowZoom(where, spot, version); return true; }
                if (placed == false && !(_page.LastAnswer == "no answer" && i < 10)) break; // no answer: a viewer that is just loading may have one in a moment
                await Task.Delay(80); // still moving
                if (version != _version) return true;
            }
        if (found.Level < RevealLevel.Exact) { Hide(); return false; }
        Place(found.Target!.Value, found.Viewport);
        if (found.Where != null) Follow(found.Where, version);
        return true;
    }

    /// <summary>Asks where the comment is. The viewer can be without an answer for a moment, for example while it lays out its pages: only
    /// after a few seconds without any it has another document, and the wait ends with the error.</summary>
    private static async Task<PdfPageOutline.Spot?> AskAsync(Func<PdfPageOutline.Spot?> where)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return await NativePdfAccess.OnWorker(where); }
            catch (Exception ex) when (Gone(ex) && attempt < 12) { await Task.Delay(250); }
        }
    }

    private static bool Gone(Exception ex) => ex is System.Windows.Automation.ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException;

    /// <summary>The frame grows with the pages by itself. Turned pages or two beside each other are another layout: then it is laid anew
    /// once the comment's place is known again.</summary>
    private async void FollowZoom(Func<PdfPageOutline.Spot?> where, PdfPageOutline.Spot? laid, int version)
    {
        PdfPageOutline.Spot? last = laid;
        try
        {
            while (true)
            {
                await Task.Delay(300);
                if (version != _version) return;
                var now = await AskAsync(where);
                if (version != _version) return;
                bool rests = now == last;
                last = now;
                if (now == null || !rests) continue;
                if (laid == null) { laid = now; continue; }
                if (now.Page.Size == laid.Page.Size && Math.Abs(now.Page.X - now.Viewport.X - (laid.Page.X - laid.Viewport.X)) < 1) continue;
                if (await _page.PlaceAsync(now, Theme.Colors[_colour], number: version) == true) laid = now;
                if (version != _version) { _ = _page.RemoveAsync(_version); return; }
            }
        }
        catch (Exception ex) when (Gone(ex)) { } // nothing to compare with any more; a frame goes with its document
    }

    internal void Hide()
    {
        _version++;
        if (InPage) _ = _page.RemoveAsync(_version);
        IsShown = InPage = false;
        _at = null;
        Area = Rect.Empty;
        Conceal();
    }

    /// <summary>The page is about to move (wheel, keys): don't wait until the viewer says so.</summary>
    internal void Moving() { if (IsShown && !InPage) { _at = null; _resting = -1; Conceal(); } }

    private async void Follow(Func<PdfPageOutline.Spot?> where, int version)
    {
        PdfPageOutline.Spot? last = null;
        _resting = 0;
        try
        {
            while (true)
            {
                await Task.Delay(Every);
                if (version != _version) return;
                var now = await AskAsync(where);
                if (version != _version) return;
                LastHeard = $"{now?.Comment} in {now?.Viewport}, sure {now?.Sure}, resting {_resting}";
                if (now is not { Sure: true }) { Moving(); last = null; continue; }
                _resting = now == last ? _resting + 1 : Math.Min(_resting, 0);
                last = now;
                if (_at == now.Comment) continue;     // where it is outlined already
                if (_resting >= RestingLooks) Place(now.Comment, now.Viewport);
                else if (_onScreen) Moving();
            }
        }
        catch (Exception ex) when (Gone(ex))
        {
            LastHeard = ex.GetType().Name;
            if (version == _version) Hide(); // the viewer has another document
        }
    }

    private void Place(Rect comment, Rect viewport)
    {
        _at = comment;
        if (PresentationSource.FromVisual(_viewer) is not HwndSource { CompositionTarget: { } target } owner) { Conceal(); return; }
        double sx = target.TransformToDevice.M11, sy = target.TransformToDevice.M22;
        const double around = Pad + Ring;
        var whole = new Rect(comment.X - around * sx, comment.Y - around * sy, Math.Max(12, comment.Width + 2 * around * sx), Math.Max(12, comment.Height + 2 * around * sy));
        SetArea(comment);
        var seen = Rect.Intersect(whole, viewport);
        if (seen.IsEmpty || seen.Width < 2 || seen.Height < 2 || !_viewer.IsVisible) { Conceal(); return; }

        if (_window == null || _window.IsDisposed)
        {
            _dashes = new System.Windows.Shapes.Rectangle { Stroke = Brushes.Black, StrokeThickness = 2, StrokeDashArray = { 3, 2 } };
            _box = new Border { BorderThickness = new Thickness(Ring - .5), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Child = new Border { BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Child = new Grid { Margin = new Thickness(-2), Children = { _dashes } } } };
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

    private void SetArea(Rect comment)
    {
        try
        {
            Area = new Rect(_viewer.PointFromScreen(comment.TopLeft), _viewer.PointFromScreen(comment.BottomRight));
            Area = Rect.Inflate(Area, Pad, Pad);
        }
        catch (InvalidOperationException) { Area = Rect.Empty; } // not shown any more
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
