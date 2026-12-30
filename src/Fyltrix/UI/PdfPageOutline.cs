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
    private string? _session;
    private object? _core;

    /// <summary>What is known of the comment and its page when the document rests, in screen pixels.</summary>
    /// <param name="ScrollPercent">Where the document was scrolled to at that moment; -1 when it doesn't scroll.</param>
    /// <param name="Before">Height of all pages before this one, and of all pages, in points.</param>
    internal sealed record Spot(Rect Comment, Rect Page, Rect Viewport, double ScrollPercent, double PageWidth, double Before, double All);

    /// <summary>True when the frame is there; false when this viewer can't have one; null when the document has moved meanwhile.</summary>
    internal async Task<bool?> PlaceAsync(Spot spot, string colour)
    {
        static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        var (c, p, v) = (spot.Comment, spot.Page, spot.Viewport);
        if (new[] { c.X, c.Y, c.Width, c.Height, p.X, p.Y, p.Width, p.Height, v.X, v.Y, spot.PageWidth, spot.Before, spot.All }.Any(n => !double.IsFinite(n)) || p.Width <= 0 || p.Height <= 0 || spot.PageWidth <= 0 || spot.All <= 0) return false;
        var answer = await RunAsync($$"""
            (() => {
              const d = document.scrollingElement, e = document.querySelector('embed'), r = devicePixelRatio;
              if (!d || !e || !(e.offsetHeight > 0) || document.contentType !== 'application/pdf' && !location.pathname.toLowerCase().endsWith('.pdf')) return 'no';
              const room = d.scrollHeight - d.clientHeight, at = {{N(spot.ScrollPercent)}};
              if (at >= 0 && room > 0 && Math.abs(100 * d.scrollTop / room - at) * room / 100 > 2) return 'moved';
              document.getElementById('fyltrix-comment')?.remove();
              const box = e.getBoundingClientRect(), pw = {{N(spot.PageWidth)}}, before = {{N(spot.Before)}}, all = {{N(spot.All)}};
              const pageW = {{N(p.Width)}} / r, pageX = {{N(p.X - v.X)}} / r - box.left, pageY = {{N(p.Y - v.Y)}} / r - box.top, k0 = pageW / pw;
              // the pages grow when zooming, the gaps between them don't
              const gaps = e.offsetHeight - all * k0, gap = pageY - before * k0, off = pageX - (e.offsetWidth - pageW) / 2;
              const x = {{N((c.X - p.X) / p.Width)}}, y = {{N((c.Y - p.Y) / p.Width)}}, w = {{N(c.Width / p.Width)}}, h = {{N(c.Height / p.Width)}};
              const f = document.createElement('div'); f.id = 'fyltrix-comment';
              f.style.cssText = 'position:absolute;box-sizing:border-box;pointer-events:none;z-index:2147483647;border:1.5px solid {{colour}};border-radius:4px;box-shadow:0 0 0 2px {{colour}}40';
              const lay = () => {
                const k = (e.offsetHeight - gaps) / all, W = pw * k, b = e.getBoundingClientRect();
                const X = b.left + d.scrollLeft + (e.offsetWidth - W) / 2 + off + x * W, Y = b.top + d.scrollTop + before * k + gap + y * W;
                Object.assign(f.style, { left: X - 3 + 'px', top: Y - 3 + 'px', width: Math.max(6, w * W + 6) + 'px', height: Math.max(6, h * W + 6) + 'px' });
              };
              lay(); document.documentElement.appendChild(f); new ResizeObserver(lay).observe(e);
              return 'yes';
            })()
            """);
        return answer switch { "yes" => true, "moved" => null, _ => false };
    }

    internal Task RemoveAsync() => _session == null ? Task.CompletedTask : RunAsync("document.getElementById('fyltrix-comment')?.remove(), 'yes'");

    /// <summary>Where the frame is in the viewer's page area now, in screen pixels relative to it; null when there is none.</summary>
    internal async Task<Rect?> WhereAsync()
    {
        var at = await RunAsync("(() => { const f = document.getElementById('fyltrix-comment'); if (!f) return ''; const b = f.getBoundingClientRect(), r = devicePixelRatio; return [b.x * r, b.y * r, b.width * r, b.height * r].join(' '); })()");
        var n = at?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
        return n is { Length: 4 } && n.All(double.IsFinite) ? new Rect(n[0], n[1], n[2], n[3]) : null;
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
