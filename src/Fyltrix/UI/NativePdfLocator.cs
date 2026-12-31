using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using Fyltrix.Core.Pdf;

namespace Fyltrix.UI;

/// <summary>How precisely a comment could be located in the native PDF viewer. Never reports more than was confirmed.</summary>
internal enum RevealLevel
{
    /// <summary>The viewer's page layout couldn't be read (still loading, unsupported runtime, unexpected structure).</summary>
    Unavailable,
    /// <summary>Pages were found but the comment has no usable geometry, or the page couldn't be confirmed.</summary>
    Page,
    /// <summary>Scrolled so the comment is vertically in view and confirmed; its horizontal position isn't trusted.</summary>
    Vertical,
    /// <summary>Scrolled into view and the on-screen rectangle passed every consistency check.</summary>
    Exact,
}

/// <param name="Target">Where the comment is on screen (physical pixels) after scrolling; set for Vertical and Exact.</param>
/// <param name="Viewport">The native document viewport on screen (physical pixels).</param>
internal sealed record RevealResult(RevealLevel Level, Rect? Target, Rect Viewport, string Detail)
{
    /// <summary>Where the comment is now; null while it is out of view. Whether its horizontal place is certain, the spot says itself.
    /// For the accessibility thread only.</summary>
    internal Func<PdfPageOutline.Spot?>? Where { get; init; }
}

/// <summary>
/// Locates and reveals a PDF annotation in the native WebView2 PDF viewer through public UI Automation only
/// (docs/PDF_ANNOTATION_INTERACTION_INVESTIGATION.md): the viewer exposes each page as a region with screen bounds.
/// Pages are identified by structure, not by their localized names, and are accepted only when their count and
/// proportions match the PDF. The annotation's PDF rectangle is mapped onto its page, scrolled to the viewport centre
/// with the document's ScrollPattern, then re-read and checked. Runs on the shared accessibility worker.
/// </summary>
internal static class NativePdfLocator
{
    internal static TimeSpan LayoutWait = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan NotReadyFor = TimeSpan.FromSeconds(3);
    private const int SettlePolls = 40, PollMs = 50, MaxScrollAttempts = 4;

    /// <summary>Asks the viewer for its page layout once, in the background, so its accessibility data is being built
    /// before the user picks a comment (the first query switches it on). Result ignored; never scrolls.</summary>
    internal static void Prewarm(IntPtr webView, IReadOnlyList<PdfPageGeometry> pages)
    {
        if (webView == IntPtr.Zero || pages.Count == 0) return;
        _ = NativePdfAccess.OnWorker(() =>
        {
            try { return FindLayout(webView, pages, 0) != null; }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException) { return false; }
        });
    }

    internal static Task<RevealResult> RevealAsync(IntPtr webView, int page, PdfRect? target, IReadOnlyList<PdfPageGeometry> pages, CancellationToken cancellation, bool move = true) =>
        NativePdfAccess.OnWorker(() =>
        {
            try { return Reveal(webView, page, target, pages, cancellation, move); }
            catch (OperationCanceledException) { return new RevealResult(RevealLevel.Unavailable, null, Rect.Empty, "cancelled"); }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException)
            { return new RevealResult(RevealLevel.Unavailable, null, Rect.Empty, "accessibility error: " + ex.GetType().Name); }
        });

    /// <summary>Screen pixels per point of the pages, as the viewer tells it; 0 while it doesn't.</summary>
    internal static Task<double> ScaleAsync(IntPtr webView, IReadOnlyList<PdfPageGeometry> pages) => NativePdfAccess.OnWorker(() =>
    {
        try
        {
            if (FindLayout(webView, pages, 0) is { } layout)
                for (int page = 1; page <= pages.Count; page++)
                    if (layout.PageRect(page) is { IsEmpty: false } r) return r.Width / pages[page - 1].DisplayWidth;
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException) { }
        return 0;
    });

    /// <summary>The part of the screen in which the viewer shows its pages; empty while it doesn't say.</summary>
    internal static Task<Rect> PageAreaAsync(IntPtr webView, IReadOnlyList<PdfPageGeometry> pages) => NativePdfAccess.OnWorker(() =>
    {
        try { return FindLayout(webView, pages, 0)?.Document.Current.BoundingRectangle ?? Rect.Empty; }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException) { return Rect.Empty; }
    });

    /// <summary>The page at a point of the screen, and the point on it in points from the top left of the page as it is displayed; null
    /// beside the pages, on the viewer's toolbar, or while the viewer doesn't say where its pages are.</summary>
    internal static Task<(int Page, Point At)?> PageAtAsync(IntPtr webView, Point screen, IReadOnlyList<PdfPageGeometry> pages) => NativePdfAccess.OnWorker<(int, Point)?>(() =>
    {
        try
        {
            if (FindLayout(webView, pages, 0) is not { } layout || !layout.Document.Current.BoundingRectangle.Contains(screen)) return null;
            for (int page = 1; page <= pages.Count; page++)
                if (layout.PageRect(page) is { IsEmpty: false } r && r.Contains(screen))
                    return (page, new Point((screen.X - r.X) / r.Width * pages[page - 1].DisplayWidth, (screen.Y - r.Y) / r.Height * pages[page - 1].DisplayHeight));
        }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException) { }
        return null;
    });

    /// <summary>The comment at this point of its page: on the marked words or the note itself, or on the small sign the viewer draws above
    /// their beginning. Of several, the smallest: the others can still be reached beside it.</summary>
    internal static PdfComment? CommentAt(IReadOnlyList<PdfComment> comments, IReadOnlyList<PdfPageGeometry> pages, int page, Point at)
    {
        const double near = 2, sign = 12;
        if (page < 1 || page > pages.Count) return null;
        var geometry = pages[page - 1];
        var sheet = new Rect(0, 0, geometry.DisplayWidth, geometry.DisplayHeight);
        PdfComment? found = null; double smallest = double.MaxValue;
        foreach (var c in comments)
        {
            if (c.Page != page || c.Target is not { } target) continue;
            var whole = PdfAnnotationGeometry.ToDisplay(geometry, target, sheet);
            var parts = c.Quads.Count > 0 ? c.Quads.Select(q => PdfAnnotationGeometry.ToDisplay(geometry, q, sheet)) : [whole];
            double area = whole.Width * whole.Height;
            bool on = parts.Any(p => Rect.Inflate(p, near, near).Contains(at));
            bool within = Rect.Inflate(whole, near, near).Contains(at); // between marked lines: the viewer takes that for the comment, too
            if (!on && !within && !new Rect(parts.First().X - 2, parts.First().Y - sign, sign, sign + 2).Contains(at)) continue;
            if (new Rect(parts.First().X - 2, parts.First().Y - sign, sign, sign + 2).Contains(at) && !on) area = sign * sign; // it is drawn above whatever is there
            else if (!on) area += 1e7; // the words of another comment go before
            if (area < smallest) (found, smallest) = (c, area);
        }
        return found;
    }

    private static RevealResult Reveal(IntPtr webView, int page, PdfRect? target, IReadOnlyList<PdfPageGeometry> pages, CancellationToken cancellation, bool move)
    {
        if (webView == IntPtr.Zero || page < 1 || page > pages.Count) return new(RevealLevel.Unavailable, null, Rect.Empty, "no viewer or page");
        // The first query switches the browser's accessibility on; the PDF's page layout follows shortly after.
        Layout? layout = null;
        var waited = Stopwatch.StartNew();
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            layout = FindLayout(webView, pages, page);
            if (layout != null || waited.Elapsed >= LayoutWait) break;
            Thread.Sleep(100);
        }
        if (layout == null) return new(RevealLevel.Unavailable, null, Rect.Empty, "page layout not exposed");

        var geometry = pages[page - 1];
        var viewport = layout.Document.Current.BoundingRectangle;
        if (target is not { } annotation || viewport.IsEmpty) return new(RevealLevel.Page, null, viewport, "no annotation geometry");

        // Scroll so the comment's centre is at the viewport centre (as far as the document allows): measure, scroll,
        // re-measure. A previous (possibly superseded) scroll may still be animating, and right after loading the viewer
        // may still be fitting its layout or ignore a scroll; each attempt therefore starts from a layout at rest and
        // is checked against the result. Bounded: a few attempts, each with a bounded settle.
        var scroll = layout.Scroll;
        Rect pageRect = Rect.Empty, shown = Rect.Empty;
        var trying = Stopwatch.StartNew();
        for (int attempt = 0; move && attempt < MaxScrollAttempts; attempt++)
        {
            WaitUntilStill(layout, page, cancellation);
            viewport = layout.Document.Current.BoundingRectangle;
            pageRect = layout.PageRect(page);
            shown = PdfAnnotationGeometry.ToDisplay(geometry, annotation, pageRect);
            double viewSize = scroll.Current.VerticalViewSize;
            double centre = shown.Top + shown.Height / 2;
            // A viewer that has just opened can ignore scrolling, still move its pages, or say that everything fits. While the
            // comment is out of view, that doesn't use up the attempts.
            bool notReady = (centre < viewport.Top || centre > viewport.Bottom) && trying.Elapsed < NotReadyFor;
            if (!scroll.Current.VerticallyScrollable || viewSize is <= 0 or >= 100) // everything fits: nothing to scroll
            {
                if (!notReady) break;
                attempt--; Thread.Sleep(PollMs);
                if (FindLayout(webView, pages, page) is { } ready) { layout = ready; scroll = ready.Scroll; } // the part that scrolls may only show now
                continue;
            }
            double current = scroll.Current.VerticalScrollPercent;
            double content = viewport.Height * 100 / viewSize;
            double offset = current / 100 * (content - viewport.Height);
            double centreInContent = shown.Top + shown.Height / 2 - viewport.Top + offset;
            double percent = Math.Clamp((centreInContent - viewport.Height / 2) / (content - viewport.Height) * 100, 0, 100);
            bool nearCentre = Math.Abs(centre - (viewport.Top + viewport.Height / 2)) <= viewport.Height * 0.15;
            if (nearCentre || Math.Abs(percent - current) < 0.05 && !notReady) break; // there (or as close as the document allows)
            if (notReady && attempt > 0) { attempt--; Thread.Sleep(PollMs); }
            scroll.SetScrollPercent(ScrollPattern.NoScroll, percent);
        }
        WaitUntilStill(layout, page, cancellation);
        viewport = layout.Document.Current.BoundingRectangle;
        pageRect = layout.PageRect(page);
        shown = PdfAnnotationGeometry.ToDisplay(geometry, annotation, pageRect);

        if (!PdfAnnotationGeometry.MatchesAspect(geometry, pageRect.Width, pageRect.Height, 0.03))
            return new(RevealLevel.Page, null, viewport, "page bounds don't match the page");
        double centreY = shown.Top + shown.Height / 2;
        bool verticallyVisible = centreY >= viewport.Top && centreY <= viewport.Bottom;
        if (!verticallyVisible)
            return new(RevealLevel.Page, null, viewport, $"comment not confirmed in view (centre {centreY:0}, viewport {viewport.Top:0}–{viewport.Bottom:0}, page top {pageRect.Top:0}, scrolled {scroll.Current.VerticalScrollPercent:0.0}% of view {scroll.Current.VerticalViewSize:0.0}%)");

        bool centred = IsCentred(pageRect, viewport);
        bool horizontallyVisible = shown.Right > viewport.Left && shown.Left < viewport.Right;
        double before = pages.Take(page - 1).Sum(p => p.DisplayHeight), all = pages.Sum(p => p.DisplayHeight);
        PdfPageOutline.Spot? Where()
        {
            try { return Now(); }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                // the viewer made its list of pages anew, for example after zooming
                if (FindLayout(webView, pages, 0) is not { } anew) return null;
                (layout, scroll) = (anew, anew.Scroll);
                return Now();
            }
        }
        PdfPageOutline.Spot? Now()
        {
            var (area, sheet) = (layout.Document.Current.BoundingRectangle, layout.PageRect(page));
            if (area.IsEmpty || sheet.IsEmpty || !PdfAnnotationGeometry.MatchesAspect(geometry, sheet.Width, sheet.Height, 0.03)) return null;
            var at = PdfAnnotationGeometry.ToDisplay(geometry, annotation, sheet);
            if (at.Bottom < area.Top || at.Top > area.Bottom) return null;
            return new(at, sheet, area, scroll.Current.VerticallyScrollable ? scroll.Current.VerticalScrollPercent : -1, geometry.DisplayWidth, before, all, page - 1, pages.Count, pages.Max(p => p.DisplayWidth), IsCentred(sheet, area));
        }
        return centred && horizontallyVisible
            ? new(RevealLevel.Exact, shown, viewport, "exact") { Where = Where }
            : new(RevealLevel.Vertical, shown, viewport, centred ? "comment outside the visible width" : $"page horizontal position not confirmed (page {pageRect.Left:0} to {pageRect.Right:0}, viewport {viewport.Left:0} to {viewport.Right:0})") { Where = Where };
    }

    /// <summary>Horizontal bounds are trusted only when the page sits where the viewer lays out a page that fits: centred in the
    /// viewport (allowing for a vertical scrollbar). Otherwise (zoomed wider than the viewer, or bounds that haven't caught up with a
    /// resize) only the vertical position is used.</summary>
    private static bool IsCentred(Rect page, Rect viewport) => page.Width <= viewport.Width
        && Math.Abs(page.Left + page.Width / 2 - (viewport.Left + viewport.Width / 2)) <= Math.Max(12, viewport.Width * 0.02);

    /// <summary>Bounded wait until the page's on-screen position is the same on consecutive reads.</summary>
    private static void WaitUntilStill(Layout layout, int page, CancellationToken cancellation)
    {
        double last = layout.PageRect(page).Top; int stable = 0;
        for (int i = 0; i < SettlePolls && stable < 2; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            Thread.Sleep(PollMs);
            double top = layout.PageRect(page).Top;
            stable = top == last ? stable + 1 : 0;
            last = top;
        }
    }

    /// <summary>The native PDF's scrollable document and its page regions, validated against the PDF's pages.</summary>
    private sealed record Layout(AutomationElement Document, ScrollPattern Scroll, AutomationElement[] Pages, IReadOnlyList<PdfPageGeometry> Geometry)
    {
        public Rect PageRect(int page) => WithoutExcess(Pages[page - 1].Current.BoundingRectangle, Geometry[page - 1]);
    }

    /// <summary>The viewer says of a page with nothing on it that it reaches down to the end of the document. Its width and top are right.</summary>
    internal static Rect WithoutExcess(Rect reported, PdfPageGeometry page)
    {
        if (reported.IsEmpty || !(page.DisplayWidth > 0)) return reported;
        double height = reported.Width * page.DisplayHeight / page.DisplayWidth;
        return reported.Height > height * 1.03 ? new Rect(reported.X, reported.Y, reported.Width, height) : reported;
    }

    /// <summary>Whether these regions are the PDF's pages. Windows can report no position for pages out of view; they are no
    /// contradiction as long as the needed page (0: any) has one.</summary>
    internal static bool PagesMatch(IReadOnlyList<PdfPageGeometry> pages, IEnumerable<Rect> regions, int page)
    {
        int i = 0; bool any = false; double scale = 0;
        var tall = new List<double>();
        foreach (var r in regions)
        {
            if (i >= pages.Count) return false;
            if (r.IsEmpty) { if (++i == page) return false; continue; }
            var size = pages[i++];
            if (PdfAnnotationGeometry.MatchesAspect(size, r.Width, r.Height, 0.03)) { any = true; scale = r.Width / size.DisplayWidth; }
            else if (WithoutExcess(r, size).Height < r.Height) tall.Add(r.Width / size.DisplayWidth); // an empty page? Then as wide as the others
            else return false;
        }
        if (tall.Any(s => !(Math.Abs(s / scale - 1) <= 0.03))) return false;
        return any && i == pages.Count;
    }

    /// <param name="page">The page whose position is needed; 0 for any.</param>
    private static Layout? FindLayout(IntPtr webView, IReadOnlyList<PdfPageGeometry> pages, int page) => NativePdfAccess.Ask(() => LookForLayout(webView, pages, page));

    private static Layout? LookForLayout(IntPtr webView, IReadOnlyList<PdfPageGeometry> pages, int page)
    {
        var root = AutomationElement.FromHandle(webView);
        var documents = root.FindAll(TreeScope.Subtree, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
        foreach (AutomationElement candidate in documents)
        {
            // The page list: a document whose group children are exactly the PDF's pages, each with the right proportions.
            var groups = candidate.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group));
            if (groups.Count != pages.Count) continue;
            var regions = groups.Cast<AutomationElement>().ToArray();
            if (!PagesMatch(pages, regions.Select(r => r.Current.BoundingRectangle), page)) continue;
            // Its scroller: the nearest enclosing document that scrolls vertically.
            // (A short document that fits entirely isn't vertically scrollable; its nearest scroll-capable document is used.)
            AutomationElement? fallback = null;
            for (var e = TreeWalker.ControlViewWalker.GetParent(candidate); e != null; e = TreeWalker.ControlViewWalker.GetParent(e))
            {
                if (e.Current.ControlType != ControlType.Document || !e.TryGetCurrentPattern(ScrollPattern.Pattern, out var p)) continue;
                if (((ScrollPattern)p).Current.VerticallyScrollable) return new Layout(e, (ScrollPattern)p, regions, pages);
                fallback ??= e;
            }
            if (fallback != null) return new Layout(fallback, (ScrollPattern)fallback.GetCurrentPattern(ScrollPattern.Pattern), regions, pages);
        }
        return null;
    }
}
