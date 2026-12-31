using System.Globalization;
using System.Text.Json;
using System.Windows;
using Fyltrix.Preview;

namespace Fyltrix.UI;

/// <summary>
/// An outline inside the page area of the native viewer. The viewer shows a PDF as one long page that scrolls like any web page; an
/// empty frame laid over the comment there moves with the text by itself, without any delay, and grows with it when zooming. The PDF
/// and its file aren't touched, nothing is read from the page, and only numbers are handed over. Uses the public DevTools protocol of
/// WebView2; how the viewer is built inside is Microsoft's and can change, so every step may fail, and the caller then outlines the
/// comment in its own window (<see cref="PdfAnnotationHighlight"/>).
/// </summary>
internal sealed class PdfPageOutline(PreviewPane pane)
{
    /// <summary>Tests: as if the viewer were built differently.</summary>
    internal static bool UnavailableForTest;
    /// <summary>What the viewer said when the frame was laid last, for finding out why it couldn't be.</summary>
    internal string LastAnswer { get; private set; } = "";
    internal string LastPoint { get; private set; } = "";
    /// <summary>The frame is this much larger than the comment on every side: its dashes lie on the comment's edge.</summary>
    internal const int Pad = 1;
    private string? _session;
    private object? _core;

    /// <summary>What is known of the comment and its page when the document rests, in screen pixels.</summary>
    /// <param name="ScrollPercent">Where the document was scrolled to at that moment; -1 when it doesn't scroll.</param>
    /// <param name="Index">Pages before this one.</param>
    /// <param name="Widest">Width of the widest page, in points.</param>
    /// <param name="Before">Height of all pages before this one, and of all pages, in points.</param>
    /// <param name="Sure">The page is centred in the viewer, so its horizontal place is right for certain. Otherwise, for example when it is
    /// wider than the viewer, the place has to agree with the viewer's own layout.</param>
    internal sealed record Spot(Rect Comment, Rect Page, Rect Viewport, double ScrollPercent, double PageWidth, double Before, double All, int Index, int Count, double Widest, bool Sure = true, bool Blind = false);

    /// <summary>Lays the frame by the viewer's own layout alone, without asking where its pages are on the screen: at once, also in a long
    /// document. False when the layout doesn't say it for certain.</summary>
    internal async Task<bool> PlaceByLayoutAsync(Core.Pdf.PdfRect target, int page, IReadOnlyList<Core.Pdf.PdfPageGeometry> pages, string colour, bool bring, int number = 0)
    {
        if (page < 1 || page > pages.Count || !await LayoutIsKnownAsync(pages)) return false;
        var g = pages[page - 1]; var sheet = new Rect(0, 0, g.DisplayWidth, g.DisplayHeight);
        return await PlaceAsync(new Spot(Core.Pdf.PdfAnnotationGeometry.ToDisplay(g, target, sheet), sheet, new Rect(0, 0, 0, 0), -1, g.DisplayWidth, pages.Take(page - 1).Sum(p => p.DisplayHeight),
            pages.Sum(p => p.DisplayHeight), page - 1, pages.Count, pages.Max(p => p.DisplayWidth), Sure: false, Blind: true), colour, bring, pulse: true, number: number) == true;
    }

    /// <summary>
    /// The size of the pages, from what the viewer's page area measures now. Around every page is room for shadow and gap, which grows and
    /// shrinks with the zoom like the page itself: in points 5.25 above and below and 3.75 on each side (at 100 %: 7 and 5 pixels). Measured
    /// from 50 to 133 % against the size the viewer tells. Height of all pages and width of the widest must give the same size, or nothing is
    /// said. When the viewer fits a page to its width it rounds the zoom down, so the page area is then a little wider than the page: it has
    /// to fill the viewer nearly, which two pages beside each other or turned ones don't when taken for single ones. Smaller pages say
    /// nothing about their width; then the scale has to be the one the viewer told before (<see cref="_scale"/>).
    /// Needed because the viewer goes on telling the accessibility interface where its pages were before it was resized, until it is scrolled.
    /// </summary>
    private string Model(double all, int count, double widest) => FormattableString.Invariant($$"""
        const model = () => {
          const k = e.offsetHeight / {{all + 10.5 * count:R}}, w = e.offsetWidth / {{widest + 7.5:R}}, full = document.scrollingElement.clientWidth;
          const fitted = Math.abs(e.offsetWidth - full) <= 1 && k < w && k > w * .94;
          return k > 0 && (Math.abs(k - w) < k * .004 || fitted || k < w && Math.abs(k * devicePixelRatio - {{_scale:R}}) < k * devicePixelRatio * .01) ? { k, g: 10.5 * k, t: 5.25 * k } : null;
        };
        """);
    /// <summary>Screen pixels per point, as the viewer told it; 0 before.</summary>
    private double _scale;

    /// <summary>Waits until the layout can be worked out: a viewer that is still fitting its pages has measures that don't go together. False
    /// when it settles without saying for certain, for example with two pages beside each other.</summary>
    private async Task<bool> LayoutIsKnownAsync(IReadOnlyList<Core.Pdf.PdfPageGeometry> pages)
    {
        string? before = null; bool asked = false;
        for (int i = 0; ; i++)
        {
            if (UnavailableForTest || !HasViewer) return false;
            var answer = await RunAsync($$"""
                (() => {
                  const d = document.scrollingElement, e = document.querySelector('embed');
                  if (!d || !e || !(e.offsetHeight > 0)) return 'loading';
                  {{Model(pages.Sum(p => p.DisplayHeight), pages.Count, pages.Max(p => p.DisplayWidth))}}
                  if (!model() && {{NotLaidOut}}) return 'loading';
                  return model() ? 'known' : ['no layout', e.offsetWidth, e.offsetHeight, devicePixelRatio].join(' ');
                })()
                """);
            LastAnswer = answer ?? "no answer";
            if (answer == "known") return true;
            // a viewer that is just starting or reading a large PDF gets up to ten seconds; one that never let us in isn't waited for again
            if (answer == null && i >= (_neverIn ? 6 : _starting ? 100 : 25)) { _neverIn = _session == null; return false; }
            if (answer != null) _neverIn = false;
            if (answer != null && i >= (answer == "loading" ? 100 : 25)) return false;
            if (answer != null && answer != "loading" && answer == before)
            {
                if (asked) return false;
                asked = true;
                double told = await NativePdfLocator.ScaleAsync(pane.Web.Handle, pages);
                if (told > 0 && told != _scale) { _scale = told; continue; }
            }
            before = answer;
            await Task.Delay(100);
        }
    }

    /// <summary>Has the viewer laid out the pages? Before, its page area is as high as the viewer, with room for a scroll bar that isn't there.
    /// null: it doesn't say.</summary>
    internal async Task<bool?> HasPagesAsync() => await RunAsync($$"""
        (() => { const d = document.scrollingElement, e = document.querySelector('embed'); return !d || !e ? 'unknown' : {{NotLaidOut}} ? 'none' : 'pages'; })()
        """) switch { "pages" => true, "none" => false, _ => null };
    private const string NotLaidOut = "(d.scrollHeight <= innerHeight && e.offsetWidth < d.clientWidth - 5)";

    private bool _neverIn, _starting;
    private bool HasViewer { get { try { return pane.Web.CoreWebView2 != null; } catch (Exception ex) when (Expected(ex)) { return false; } } }

    /// <summary>Which page is at a point of the viewer (pixels from its upper left corner), and where on that page, in points from its upper
    /// left corner. Worked out from the viewer's own measures alone, so it can be asked at any moment.</summary>
    /// <returns>Sure: the layout says it for certain. Hit: null beside the pages and on the viewer's toolbar.</returns>
    internal async Task<(bool Sure, (int Page, Point At)? Hit)> PageAtAsync(Point at, Size viewer, IReadOnlyList<Core.Pdf.PdfPageGeometry> pages)
    {
        if (pages.Count == 0 || !await LayoutIsKnownAsync(pages)) return (false, null);
        // the page area reaches to the right and lower edge of the viewer; the toolbar and an open list of contents are above and left of it
        var answer = await RunAsync($$"""
            (() => {
              const d = document.scrollingElement, e = document.querySelector('embed');
              if (!d || !e || !(e.offsetHeight > 0)) return '';
              {{Model(pages.Sum(p => p.DisplayHeight), pages.Count, pages.Max(p => p.DisplayWidth))}}
              const m = model(), b = e.getBoundingClientRect(), r = devicePixelRatio;
              const x = {{N(at.X)}} / r - ({{N(viewer.Width)}} / r - innerWidth), y = {{N(at.Y)}} / r - ({{N(viewer.Height)}} / r - innerHeight);
              return m ? [m.k, m.g, m.t, e.offsetWidth, x - b.left, y - b.top, x, y].join(' ') : '';
            })()
            """);
        LastPoint = answer ?? "no answer";
        if (Numbers(answer) is not { Length: 8 } n) return (false, null);
        if (n[6] < 0 || n[7] < 0) return (true, null);
        double top = n[2];
        for (int i = 0; i < pages.Count; i++)
        {
            double w = pages[i].DisplayWidth * n[0], h = pages[i].DisplayHeight * n[0], left = (n[3] - w) / 2;
            if (new Rect(left, top, w, h).Contains(n[4], n[5])) return (true, (i + 1, new Point((n[4] - left) / n[0], (n[5] - top) / n[0])));
            top += h + n[1];
        }
        return (true, null);
    }

    private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static double[]? Numbers(string? text)
    {
        var n = text?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
        return n != null && n.All(double.IsFinite) ? n : null;
    }

    /// <summary>True when the frame is there; false when this viewer can't have one; null when the document has moved meanwhile.</summary>
    /// <param name="bring">Scroll sideways when the comment is outside the visible width.</param>
    /// <param name="number">Requests can overtake each other: a frame is replaced or removed only by a request that isn't older.</param>
    internal async Task<bool?> PlaceAsync(Spot spot, string colour, bool bring = false, bool pulse = false, int number = 0)
    {
        var (c, p, v) = (spot.Comment, spot.Page, spot.Viewport);
        if (new[] { c.X, c.Y, c.Width, c.Height, p.X, p.Y, p.Width, p.Height, v.X, v.Y, spot.PageWidth, spot.Before, spot.All }.Any(n => !double.IsFinite(n)) || p.Width <= 0 || p.Height <= 0 || spot.PageWidth <= 0 || spot.All <= 0) return false;
        var answer = await RunAsync($$"""
            (() => {
              const d = document.scrollingElement, e = document.querySelector('embed'), r = devicePixelRatio;
              if (!d || !e || !(e.offsetHeight > 0) || document.contentType !== 'application/pdf' && !location.pathname.toLowerCase().endsWith('.pdf')) return 'no';
              {{Model(spot.All, spot.Count, spot.Widest)}}
              const sure = {{(spot.Sure ? "true" : "false")}}, m = sure ? null : model();
              if ({{(spot.Blind ? "true" : "false")}} && !m) return 'no layout: ' + [e.offsetWidth, e.offsetHeight, r].join(' ');
              const room = d.scrollHeight - d.clientHeight, at = {{N(spot.ScrollPercent)}};
              if (!m && at >= 0 && room > 0 && Math.abs(100 * d.scrollTop / room - at) * room / 100 > 2) return 'moved';
              const was = document.getElementById('fyltrix-comment');
              if (was && +was.dataset.number > {{number}}) return 'yes'; // a newer one is there
              was?.remove();
              const box = e.getBoundingClientRect(), pw = {{N(spot.PageWidth)}}, before = {{N(spot.Before)}}, all = {{N(spot.All)}};
              const pageW = m ? pw * m.k : {{N(p.Width)}} / r, k0 = pageW / pw;
              const pageX = m ? (e.offsetWidth - pageW) / 2 : {{N(p.X - v.X)}} / r - box.left, pageY = m ? before * m.k + m.g * {{spot.Index}} + m.t : {{N(p.Y - v.Y)}} / r - box.top;
              const high = e.offsetHeight, off = pageX - (e.offsetWidth - pageW) / 2;
              if (!sure && !m && (Math.abs(off) > 3 || e.offsetWidth > pageW * 1.5)) return 'elsewhere: off ' + off + ', page ' + pageW + ' at ' + pageX + ', all ' + e.offsetWidth + ', view ' + d.clientWidth + ', scrolled ' + d.scrollLeft;
              const x = {{N((c.X - p.X) / p.Width)}}, y = {{N((c.Y - p.Y) / p.Width)}}, w = {{N(c.Width / p.Width)}}, h = {{N(c.Height / p.Width)}};
              const f = document.createElement('div'); f.id = 'fyltrix-comment'; f.dataset.number = {{number}};
              // the dashed box the viewer itself draws around a clicked comment, at the same place, so that both look the same; and a ring in our colour
              f.style.cssText = 'position:absolute;box-sizing:border-box;pointer-events:none;z-index:2147483647;border:2px solid #fff;box-shadow:0 0 0 2.5px {{colour}},0 0 0 6px {{colour}}45';
              const dashes = document.createElement('div'); dashes.style.cssText = 'position:absolute;inset:-2px;border:2px dashed #111'; f.appendChild(dashes);
              const lay = () => {
                const z = e.offsetHeight / high, k = k0 * z, W = pageW * z, b = e.getBoundingClientRect(); // zooming: pages and gaps grow alike
                f.style.display = e.offsetWidth < W - 2 || e.offsetHeight < all * k * .9 ? 'none' : ''; // no longer one page below the other
                const X = b.left + d.scrollLeft + (e.offsetWidth - W) / 2 + off * z + x * W, Y = b.top + d.scrollTop + pageY * z + y * W;
                Object.assign(f.style, { left: X - {{Pad}} + 'px', top: Y - {{Pad}} + 'px', width: Math.max(8, w * W + {{2 * Pad}}) + 'px', height: Math.max(8, h * W + {{2 * Pad}}) + 'px' });
              };
              lay(); document.documentElement.appendChild(f); new ResizeObserver(lay).observe(e);
              const b = f.getBoundingClientRect();
              if ({{(bring ? "true" : "false")}}) {
                if (b.left < 0 || b.right > d.clientWidth) d.scrollLeft += b.left - Math.max(8, (d.clientWidth - b.width) / 2);
                if (m && Math.abs(b.top + b.height / 2 - d.clientHeight / 2) > d.clientHeight * .15) d.scrollTop += b.top - Math.max(8, (d.clientHeight - b.height) / 2);
              }
              // seen at once also after a jump; not where Windows is told to do without animations
              if ({{(pulse ? "true" : "false")}} && !matchMedia('(prefers-reduced-motion: reduce)').matches)
                f.animate([{ boxShadow: '0 0 0 2.5px {{colour}},0 0 0 18px {{colour}}80' }, { boxShadow: '0 0 0 2.5px {{colour}},0 0 0 6px {{colour}}45' }], { duration: 450, easing: 'ease-out' });
              return 'yes';
            })()
            """);
        LastAnswer = answer ?? "no answer";
        return answer switch { "yes" => true, "moved" => null, _ => false };
    }

    /// <summary>The user clicked in this viewer: it has drawn a dashed box of its own around what was clicked.</summary>
    internal bool HasViewersBox { get; set; }

    /// <summary>Makes the viewer drop its own box, which it otherwise keeps when another comment is chosen in the list: two would look
    /// chosen. It only does so for a click, so it gets one on the grey edge beside the pages, where there is nothing to hit. The mouse
    /// isn't moved, and the keyboard stays where it was.</summary>
    internal async Task DropViewersBoxAsync()
    {
        if (!HasViewersBox) return;
        HasViewersBox = false;
        if (await RunAsync("document.scrollingElement && document.scrollingElement.scrollLeft === 0 ? 'yes' : 'no'") != "yes" || pane.Web.CoreWebView2 is not { } core) return; // scrolled sideways there may be paper at the edge
        var keyboard = System.Windows.Input.Keyboard.FocusedElement as UIElement;
        try
        {
            double y = Math.Max(60, pane.Web.ActualHeight * 0.6);
            foreach (var type in new[] { "mousePressed", "mouseReleased" })
                await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", JsonSerializer.Serialize(new { type, x = 1, y, button = "left", clickCount = 1 }));
        }
        catch (Exception ex) when (Expected(ex)) { }
        if (keyboard is { IsVisible: true } && !ReferenceEquals(System.Windows.Input.Keyboard.FocusedElement, keyboard) && Window.GetWindow(keyboard)?.IsActive == true) keyboard.Focus();
    }

    /// <summary>Removes the frame if it was laid before this number.</summary>
    internal Task RemoveAsync(int before) => _session == null ? Task.CompletedTask : RunAsync($"(() => {{ const f = document.getElementById('fyltrix-comment'); if (f && +f.dataset.number < {before}) f.remove(); return 'yes'; }})()");

    /// <summary>Where the frame is in the viewer's page area now, in screen pixels relative to it; null when there is none.</summary>
    internal async Task<Rect?> WhereAsync()
    {
        var at = await RunAsync("(() => { const f = document.getElementById('fyltrix-comment'); if (!f) return ''; const b = f.getBoundingClientRect(), r = devicePixelRatio; return [b.x * r, b.y * r, b.width * r, b.height * r].join(' '); })()");
        var n = Numbers(at);
        return n is { Length: 4 } ? new Rect(n[0], n[1], n[2], n[3]) : null;
    }

    /// <summary>The comment inside the frame, relative to the whole viewer, in device-independent units; null when there is none.</summary>
    internal async Task<Rect?> InViewerAsync()
    {
        if (await WhereAsync() is not { } f || Numbers(await RunAsync("[innerWidth, innerHeight, devicePixelRatio].join(' ')")) is not { Length: 3 } n || !(n[2] > 0) || pane.Web.ActualWidth <= 0) return null;
        var toDevice = PresentationSource.FromVisual(pane.Web)?.CompositionTarget?.TransformToDevice ?? System.Windows.Media.Matrix.Identity;
        double x = f.X + pane.Web.ActualWidth * toDevice.M11 - n[0] * n[2], y = f.Y + pane.Web.ActualHeight * toDevice.M22 - n[1] * n[2], pad = Pad * n[2];
        var inWeb = new Rect((x + pad) / toDevice.M11, (y + pad) / toDevice.M22, Math.Max(0, f.Width - 2 * pad) / toDevice.M11, Math.Max(0, f.Height - 2 * pad) / toDevice.M22);
        return pane.Web.IsDescendantOf(pane) ? pane.Web.TransformToAncestor(pane).TransformBounds(inWeb) : inWeb;
    }

    private async Task<string?> RunAsync(string script)
    {
        if (UnavailableForTest) return null;
        try
        {
            if (pane.Web.CoreWebView2 is not { } core) return null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (!ReferenceEquals(core, _core)) { _core = core; _session = null; }
                bool known = _session != null;
                if ((_session ??= await AttachAsync(core)) is not { } session) return null;
                try
                {
                    using var answer = JsonDocument.Parse(await core.CallDevToolsProtocolMethodForSessionAsync(session, "Runtime.evaluate", JsonSerializer.Serialize(new { expression = script, returnByValue = true })));
                    return answer.RootElement.TryGetProperty("result", out var result) && result.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
                }
                catch (Exception ex) when (Expected(ex)) { _session = null; if (!known) return null; } // the document was loaded again: once more
            }
        }
        catch (Exception ex) when (Expected(ex)) { _session = null; }
        return null;
    }

    private static bool Expected(Exception ex) => ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException or JsonException or KeyNotFoundException;

    /// <summary>The document inside this viewer that holds the pages. All viewers of Fyltrix share one browser, and the same PDF can be open in
    /// several, for example in the preview of the main window and in Compare: the address alone doesn't tell them apart. So it has to be
    /// inside the page of this very viewer.</summary>
    private async Task<string?> AttachAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core)
    {
        using var mine = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Target.getTargetInfo", "{}"));
        string? own = mine.RootElement.GetProperty("targetInfo").GetProperty("targetId").GetString();
        using var targets = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Target.getTargets", "{}"));
        var all = targets.RootElement.GetProperty("targetInfos").EnumerateArray().ToList();
        static string? Of(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.GetString() : null;
        var parents = all.Where(e => Of(e, "targetId") != null).ToDictionary(e => Of(e, "targetId")!, e => Of(e, "parentId"));
        bool Inside(string? id)
        {
            for (int depth = 0; id != null && depth < 8; depth++)
            {
                if (!parents.TryGetValue(id, out id)) return false;
                if (id == own) return true;
            }
            return false;
        }
        foreach (var target in all)
        {
            if (Of(target, "type") == "page" || Of(target, "url") != core.Source || !Inside(Of(target, "targetId"))) continue;
            using var attached = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Target.attachToTarget", JsonSerializer.Serialize(new { targetId = Of(target, "targetId"), flatten = true })));
            return attached.RootElement.GetProperty("sessionId").GetString();
        }
        _starting = parents.Values.Contains(own); // the viewer is there, its pages aren't yet
        return null;
    }
}
