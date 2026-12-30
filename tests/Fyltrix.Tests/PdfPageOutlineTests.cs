using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fyltrix.Core.Pdf;
using Fyltrix.Preview;
using Fyltrix.UI;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Fyltrix.Tests;

/// <summary>The outline as a part of the viewer's page, measured in pictures of the real viewer (off-screen).</summary>
[Collection("UI")]
public class PdfPageOutlineTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    public PdfPageOutlineTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    /// <summary>Black blocks, each with a comment exactly on it. Page 4 is empty.</summary>
    private static string Blocks(TempDir t)
    {
        using var doc = new PdfDocument();
        var spots = new (int Page, int X, int Y)[] { (0, 100, 300), (1, 250, 500), (5, 80, 640) };
        for (int p = 0; p < 7; p++)
        {
            var page = doc.AddPage(); page.Width = XUnit.FromPoint(612); page.Height = XUnit.FromPoint(792);
            if (p == 3) continue;
            using var g = XGraphics.FromPdfPage(page);
            g.DrawRectangle(new XSolidBrush(XColor.FromArgb(200, 200, 200)), 60, 60, 400, 4);
            foreach (var (_, x, y) in spots.Where(s => s.Page == p))
            {
                g.DrawRectangle(XBrushes.Black, x, y, 120, 14);
                var a = new PdfDictionary(doc);
                a.Elements.SetName("/Type", "/Annot"); a.Elements.SetName("/Subtype", "/Highlight"); a.Elements.SetString("/Contents", "block " + p); a.Elements.SetString("/NM", "b" + p);
                a.Elements["/Rect"] = new PdfRectangle(new XRect(x, 792 - y - 14, 120, 14));
                doc.Internals.AddObject(a);
                var all = new PdfArray(doc); all.Elements.Add(a.Reference!); page.Elements["/Annots"] = all;
            }
        }
        doc.Save(t["blocks.pdf"]);
        return t["blocks.pdf"];
    }

    [Fact]
    public void The_frame_fits_the_comment_while_the_page_is_scrolled_and_zoomed_and_the_file_stays_as_it_is()
    {
        using var t = new TempDir();
        var path = Blocks(t); var hash = SHA256.HashData(File.ReadAllBytes(path)); var comments = PdfService.ReadComments(path);
        Sta.Run(() =>
        {
            var pane = new PreviewPane(showHeader: false, showPopOut: false, nativePdfInput: true);
            var w = new Window { Width = 900, Height = 700, Content = pane };
            Sta.ShowOffscreen(w);
            var outline = new PdfAnnotationHighlight(pane, "Review");
            try
            {
                pane.Show(path, delayMs: 0);
                Sta.WaitUntil(() => pane.ShowsNativePdf, "PDF", 30000);
                var core = pane.Web.CoreWebView2;
                T Done<T>(Task<T> task, string what) { Sta.WaitUntil(() => task.IsCompleted, what, 30000); return task.GetAwaiter().GetResult(); }
                string Session(bool pages)
                {
                    string? found = null;
                    Sta.WaitUntil(() =>
                    {
                        using var j = JsonDocument.Parse(Done(core.CallDevToolsProtocolMethodAsync("Target.getTargets", "{}"), "targets"));
                        found = j.RootElement.GetProperty("targetInfos").EnumerateArray().Where(e => e.GetProperty("type").GetString() != "page" && e.GetProperty("url").GetString()!.StartsWith("chrome-extension") != pages).Select(e => e.GetProperty("targetId").GetString()).FirstOrDefault();
                        return found != null;
                    }, "viewer", 30000);
                    using var a = JsonDocument.Parse(Done(core.CallDevToolsProtocolMethodAsync("Target.attachToTarget", JsonSerializer.Serialize(new { targetId = found, flatten = true })), "attached"));
                    return a.RootElement.GetProperty("sessionId").GetString()!;
                }
                (string pages, string bar) = (Session(true), Session(false));
                void Js(string session, string script) => Done(core.CallDevToolsProtocolMethodForSessionAsync(session, "Runtime.evaluate", JsonSerializer.Serialize(new { expression = script })), "script");

                (Int32Rect Block, Int32Rect Frame) Picture()
                {
                    using var s = new MemoryStream();
                    var shot = core.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png, s);
                    Sta.WaitUntil(() => shot.IsCompleted, "picture"); shot.GetAwaiter().GetResult(); s.Position = 0;
                    var b = new FormatConvertedBitmap(BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
                    int width = b.PixelWidth, height = b.PixelHeight; var px = new byte[width * height * 4]; b.CopyPixels(px, width * 4, 0);
                    Int32Rect Of(Func<byte, byte, byte, bool> isIt)
                    {
                        int l = width, top = height, r = -1, bottom = -1;
                        for (int y = 45; y < height; y++) for (int x = 0; x < width - 16; x++) { int i = (y * width + x) * 4; if (isIt(px[i + 2], px[i + 1], px[i])) { l = Math.Min(l, x); r = Math.Max(r, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); } }
                        return r < 0 ? Int32Rect.Empty : new Int32Rect(l, top, r - l + 1, bottom - top + 1);
                    }
                    return (Of((r, g, bl) => r < 8 && g < 8 && bl < 8), Of((r, g, bl) => g > 190 && r < 110 && bl is > 110 and < 170));
                }
                void Fits(string when)
                {
                    (Int32Rect Block, Int32Rect Frame) p = default;
                    bool Good()
                    {
                        p = Picture();
                        if (p.Block.IsEmpty || p.Frame.IsEmpty) return false;
                        return new[] { p.Block.X - p.Frame.X, p.Block.Y - p.Frame.Y, p.Frame.X + p.Frame.Width - p.Block.X - p.Block.Width, p.Frame.Y + p.Frame.Height - p.Block.Y - p.Block.Height }.All(gap => gap is >= 0 and <= 7);
                    }
                    var until = System.Diagnostics.Stopwatch.StartNew();
                    while (!Good()) { if (until.ElapsedMilliseconds > 8000) Assert.Fail($"{when}: block {p.Block}, frame {p.Frame}"); Sta.DoEvents(150); }
                    _output.WriteLine($"{when}: block {p.Block}, frame {p.Frame}");
                }

                foreach (var id in new[] { "b1", "b5" }) // before and after the empty page
                {
                    var c = comments.Items.Single(x => x.Id == id);
                    var found = Done(NativePdfLocator.RevealAsync(pane.Web.Handle, c.Page, c.Target, comments.Pages, CancellationToken.None), "found");
                    Assert.True(found.Level == RevealLevel.Exact, $"{id}: {found.Detail}");
                    Assert.True(Done(outline.ShowByLayoutAsync(c.Target!.Value, c.Page, comments.Pages, true, () => Task.FromResult(found)), "outlined"), outline.Page.LastAnswer);
                    Assert.True(outline.InPage);
                    Fits(id);
                    // in the very same picture frame as the text, not a moment later
                    Js(pages, "document.scrollingElement.scrollBy({top:150,behavior:'instant'})");
                    var moved = Picture(); Assert.InRange(moved.Block.Y - moved.Frame.Y, 0, 6);
                    Fits(id + " scrolled");
                    Js(pages, "document.scrollingElement.scrollBy({top:-150,behavior:'instant'})"); // or zooming in can push it out of view
                    Js(bar, "document.getElementById('zoom-out').click()"); Fits(id + " smaller");
                    Js(bar, "document.getElementById('zoom-in').click()"); Sta.DoEvents(400); Js(bar, "document.getElementById('zoom-in').click()"); Sta.DoEvents(400);
                    Js(pages, "document.getElementById('fyltrix-comment').scrollIntoView({block:'center',behavior:'instant'})"); Fits(id + " larger"); // zooming can push it out of view
                    Js(bar, "document.getElementById('zoom-out').click()"); Sta.DoEvents(600);
                }
                // resized: the viewer fits its pages again, but tells the old places
                foreach (var width in new[] { 560, 1300, 700 }) // 1300: a page narrower than the viewer
                {
                    w.Width = width; Sta.DoEvents(500);
                    foreach (var id in new[] { "b5", "b0" })
                    {
                        var c = comments.Items.Single(x => x.Id == id);
                        var found = Done(NativePdfLocator.RevealAsync(pane.Web.Handle, c.Page, c.Target, comments.Pages, CancellationToken.None), "found");
                        var shown = outline.ShowAsync(found); Sta.WaitUntil(() => shown.IsCompleted, "outlined", 20000);
                        if (outline.InPage) Fits($"{width} wide, {id}"); // asking the viewer, which may tell the old places; if it is laid, then right
                        // the usual way, by the layout alone
                        outline.Hide(); Sta.DoEvents(100);
                        Assert.True(Done(outline.ShowByLayoutAsync(c.Target!.Value, c.Page, comments.Pages, true, () => Task.FromResult(found)), "by layout"), $"{width} {id}: {outline.Page.LastAnswer}");
                        Fits($"{width} wide, {id}, by layout");
                        // and a point on the block is on the comment
                        var frame = Done(outline.Page.WhereAsync(), "frame")!.Value;
                        double toolbar = pane.ActualHeight - Done(NativePdfLocator.PageAreaAsync(pane.Web.Handle, comments.Pages), "pages").Height;
                        var (sure, hit) = Done(outline.Page.PageAtAsync(new Point(frame.X + frame.Width / 2, toolbar + frame.Y + frame.Height / 2), new Size(pane.ActualWidth, pane.ActualHeight), comments.Pages), "point");
                        Assert.True(sure && hit != null, outline.Page.LastPoint);
                        if (hit is { } h) Assert.Same(c, NativePdfLocator.CommentAt(comments.Items, comments.Pages, h.Page, h.At));
                        _output.WriteLine($"   {found.Level}, {outline.Page.LastAnswer}, point {hit}");
                    }
                }
                outline.Hide(); Sta.DoEvents(300);
                Assert.True(Picture().Frame.IsEmpty);
            }
            finally { outline.Dispose(); pane.DisposeWeb(); w.Close(); }
        });
        Assert.Equal(hash, SHA256.HashData(File.ReadAllBytes(path)));
    }
}
