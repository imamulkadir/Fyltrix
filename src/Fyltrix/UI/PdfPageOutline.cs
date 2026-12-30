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
    internal async Task<bool> PlaceByLayoutAsync(Core.Pdf.PdfRect target, int page, IReadOnlyList<Core.Pdf.PdfPageGeometry> pages, string colour, bool bring)
    {
        if (page < 1 || page > pages.Count) return false;
        var g = pages[page - 1]; var sheet = new Rect(0, 0, g.DisplayWidth, g.DisplayHeight);
        return await PlaceAsync(new Spot(Core.Pdf.PdfAnnotationGeometry.ToDisplay(g, target, sheet), sheet, new Rect(0, 0, 0, 0), -1, g.DisplayWidth, pages.Take(page - 1).Sum(p => p.DisplayHeight),
            pages.Sum(p => p.DisplayHeight), page - 1, pages.Count, pages.Max(p => p.DisplayWidth), Sure: false, Blind: true), colour, bring) == true;
    }

    /// <summary>
    /// The size of the pages, from what the viewer's page area measures now: height of all pages with 14 pixels each for shadow and gap (7 above and 7 below),
    /// width of the widest with 10 for the shadow. Both must give the same size, or nothing is said. Needed because the viewer goes on
    /// telling the accessibility interface where its pages were before it was resized, until it is scrolled.
    /// </summary>
    private static string Model(double all, int count, double widest) => FormattableString.Invariant($$"""
        const model = () => {
          for (const s of [1, 1 / devicePixelRatio]) {
            const g = 14 * s, k = (e.offsetHeight - g * {{count}}) / {{all:R}}, w = (e.offsetWidth - 10 * s) / {{widest:R}};
            if (k > 0 && Math.abs(k - w) < k * .004) return { k, g, t: 7 * s };
          }
          return null;
        };
        """);

    /// <summary>The page at a point of the page area (screen pixels from its upper left corner), and the point on it in points from the
    /// page's upper left corner. Null when the viewer's layout doesn't say it for certain.</summary>
    internal async Task<(int Page, Point At)?> PageAtAsync(Point at, IReadOnlyList<Core.Pdf.PdfPageGeometry> pages)
    {
        if (pages.Count == 0) return null;
        var answer = await RunAsync($$"""
            (() => {
              const d = document.scrollingElement, e = document.querySelector('embed');
              if (!d || !e || !(e.offsetHeight > 0)) return '';
              {{Model(pages.Sum(p => p.DisplayHeight), pages.Count, pages.Max(p => p.DisplayWidth))}}
              const m = model(), b = e.getBoundingClientRect(), r = devicePixelRatio;
              return m ? [m.k, m.g, m.t, e.offsetWidth, {{N(at.X)}} / r - b.left, {{N(at.Y)}} / r - b.top].join(' ') : '';
            })()
            """);
        if (Numbers(answer) is not { Length: 6 } n) return null;
        double top = n[2];
        for (int i = 0; i < pages.Count; i++)
        {
            double w = pages[i].DisplayWidth * n[0], h = pages[i].DisplayHeight * n[0], left = (n[3] - w) / 2;
            if (new Rect(left, top, w, h).Contains(n[4], n[5])) return (i + 1, new Point((n[4] - left) / n[0], (n[5] - top) / n[0]));
            top += h + n[1];
        }
        return null;
    }

    private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
    private static double[]? Numbers(string? text)
    {
        var n = text?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
        return n != null && n.All(double.IsFinite) ? n : null;
    }

    /// <summary>True when the frame is there; false when this viewer can't have one; null when the document has moved meanwhile.</summary>
    /// <param name="bring">Scroll sideways when the comment is outside the visible width.</param>
    internal async Task<bool?> PlaceAsync(Spot spot, string colour, bool bring = false)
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
              document.getElementById('fyltrix-comment')?.remove();
              const box = e.getBoundingClientRect(), pw = {{N(spot.PageWidth)}}, before = {{N(spot.Before)}}, all = {{N(spot.All)}};
              const pageW = m ? pw * m.k : {{N(p.Width)}} / r, k0 = pageW / pw;
              const pageX = m ? (e.offsetWidth - pageW) / 2 : {{N(p.X - v.X)}} / r - box.left, pageY = m ? before * m.k + m.g * {{spot.Index}} + m.t : {{N(p.Y - v.Y)}} / r - box.top;
              // the pages grow when zooming, the gaps between them don't
              const gaps = e.offsetHeight - all * k0, gap = pageY - before * k0, off = pageX - (e.offsetWidth - pageW) / 2;
              if (!sure && !m && (Math.abs(off) > 3 || e.offsetWidth > pageW * 1.5)) return 'elsewhere: off ' + off + ', page ' + pageW + ' at ' + pageX + ', all ' + e.offsetWidth + ', view ' + d.clientWidth + ', scrolled ' + d.scrollLeft;
              const x = {{N((c.X - p.X) / p.Width)}}, y = {{N((c.Y - p.Y) / p.Width)}}, w = {{N(c.Width / p.Width)}}, h = {{N(c.Height / p.Width)}};
              const f = document.createElement('div'); f.id = 'fyltrix-comment';
              f.style.cssText = 'position:absolute;box-sizing:border-box;pointer-events:none;z-index:2147483647;border:1.5px solid {{colour}};border-radius:4px;box-shadow:0 0 0 2px {{colour}}40';
              const lay = () => {
                const k = (e.offsetHeight - gaps) / all, W = pw * k, b = e.getBoundingClientRect();
                f.style.display = e.offsetWidth < W - 2 || e.offsetHeight < all * k * .9 ? 'none' : ''; // no longer one page below the other
                const X = b.left + d.scrollLeft + (e.offsetWidth - W) / 2 + off + x * W, Y = b.top + d.scrollTop + before * k + gap + y * W;
                Object.assign(f.style, { left: X - 3 + 'px', top: Y - 3 + 'px', width: Math.max(6, w * W + 6) + 'px', height: Math.max(6, h * W + 6) + 'px' });
              };
              lay(); document.documentElement.appendChild(f); new ResizeObserver(lay).observe(e);
              const b = f.getBoundingClientRect();
              if ({{(bring ? "true" : "false")}}) {
                if (b.left < 0 || b.right > d.clientWidth) d.scrollLeft += b.left - Math.max(8, (d.clientWidth - b.width) / 2);
                if (m && Math.abs(b.top + b.height / 2 - d.clientHeight / 2) > d.clientHeight * .15) d.scrollTop += b.top - Math.max(8, (d.clientHeight - b.height) / 2);
              }
              return 'yes';
            })()
            """);
        LastAnswer = answer ?? "no answer";
        return answer switch { "yes" => true, "moved" => null, _ => false };
    }

    internal Task RemoveAsync() => _session == null ? Task.CompletedTask : RunAsync("document.getElementById('fyltrix-comment')?.remove(), 'yes'");

    /// <summary>Where the frame is in the viewer's page area now, in screen pixels relative to it; null when there is none.</summary>
    internal async Task<Rect?> WhereAsync()
    {
        var at = await RunAsync("(() => { const f = document.getElementById('fyltrix-comment'); if (!f) return ''; const b = f.getBoundingClientRect(), r = devicePixelRatio; return [b.x * r, b.y * r, b.width * r, b.height * r].join(' '); })()");
        var n = Numbers(at);
        return n is { Length: 4 } ? new Rect(n[0], n[1], n[2], n[3]) : null;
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

    /// <summary>The document inside the viewer that holds the pages: at the PDF's own address, but not the page Fyltrix opened.</summary>
    private static async Task<string?> AttachAsync(Microsoft.Web.WebView2.Core.CoreWebView2 core)
    {
        using var targets = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Target.getTargets", "{}"));
        foreach (var target in targets.RootElement.GetProperty("targetInfos").EnumerateArray())
        {
            if (target.GetProperty("type").GetString() == "page" || target.GetProperty("url").GetString() != core.Source) continue;
            using var attached = JsonDocument.Parse(await core.CallDevToolsProtocolMethodAsync("Target.attachToTarget", JsonSerializer.Serialize(new { targetId = target.GetProperty("targetId").GetString(), flatten = true })));
            return attached.RootElement.GetProperty("sessionId").GetString();
        }
        return null;
    }
}
