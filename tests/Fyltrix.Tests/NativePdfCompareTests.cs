using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using Fyltrix.Core;
using Fyltrix.Preview;
using Fyltrix.UI;

namespace Fyltrix.Tests;

[Collection("UI")]
public class NativePdfCompareTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;
    public NativePdfCompareTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    internal static void Pdf(string path, string text, int pages = 3)
    {
        var objects = new List<string> { "", "", "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>" };
        var kids = new List<string>();
        for (int i = 0; i < pages; i++)
        {
            string stream = $"BT /F1 18 Tf 60 700 Td ({text} page {i+1}) Tj ET";
            int content = objects.Count + 1;
            objects.Add($"<< /Length {Encoding.ASCII.GetByteCount(stream)} >>\nstream\n{stream}\nendstream");
            kids.Add($"{objects.Count+1} 0 R");
            objects.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {content} 0 R >>");
        }
        objects[0] = "<< /Type /Catalog /Pages 2 0 R >>";
        objects[1] = $"<< /Type /Pages /Count {pages} /Kids [{string.Join(" ",kids)}] >>";
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Count; i++) { offsets.Add(pdf.Length); pdf.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n"); }
        int xref = pdf.Length;
        pdf.Append($"xref\n0 {objects.Count+1}\n0000000000 65535 f \n");
        foreach (int offset in offsets) pdf.Append($"{offset:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objects.Count+1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        File.WriteAllText(path, pdf.ToString(), Encoding.ASCII);
    }

    private static string Eval(PreviewPane pane, string script)
    {
        var task = pane.Web.CoreWebView2.ExecuteScriptAsync(script);
        Sta.WaitUntil(() => task.IsCompleted, "native PDF host script");
        return JsonSerializer.Deserialize<JsonElement>(task.GetAwaiter().GetResult()).ToString();
    }

    private static void Ready(PreviewPane pane, string path)
    {
        Sta.WaitUntil(() => pane.IsReady && pane.Web.CoreWebView2.Source == PreviewUrls.FileUrl(path), "native PDF URL", 30000);
        Sta.WaitUntil(() => Eval(pane, "document.contentType") == "application/pdf", "native PDF MIME document", 30000);
    }

    private static string Protocol(PreviewPane pane, string method, string parameters = "{}")
    {
        var task = pane.Web.CoreWebView2.CallDevToolsProtocolMethodAsync(method,parameters);
        Sta.WaitUntil(() => task.IsCompleted,"PDF browser protocol");
        return task.GetAwaiter().GetResult();
    }

    private static string NativeSession(PreviewPane pane, string title)
    {
        string? targetId = null;
        Sta.WaitUntil(() =>
        {
            using var targets = JsonDocument.Parse(Protocol(pane,"Target.getTargets"));
            targetId = targets.RootElement.GetProperty("targetInfos").EnumerateArray()
                .Where(t => t.GetProperty("type").GetString() == "webview" && t.GetProperty("title").GetString() == title)
                .Select(t => t.GetProperty("targetId").GetString()).FirstOrDefault();
            return targetId != null;
        },"native PDF plugin target",30000);
        using var attached = JsonDocument.Parse(Protocol(pane,"Target.attachToTarget",JsonSerializer.Serialize(new { targetId, flatten = true })));
        return attached.RootElement.GetProperty("sessionId").GetString()!;
    }

    private static string NativeEval(PreviewPane pane, string session, string expression)
    {
        var task = pane.Web.CoreWebView2.CallDevToolsProtocolMethodForSessionAsync(session,"Runtime.evaluate",JsonSerializer.Serialize(new { expression, returnByValue = true }));
        Sta.WaitUntil(() => task.IsCompleted,"native PDF control script");
        using var result = JsonDocument.Parse(task.GetAwaiter().GetResult());
        Assert.False(result.RootElement.TryGetProperty("exceptionDetails",out _),result.RootElement.ToString());
        return result.RootElement.GetProperty("result").TryGetProperty("value",out var value) ? value.ToString() : "";
    }

    /// <summary>For example a PDF that waited for its password: nobody reports it, and the frequent search is long over.</summary>
    [Fact]
    public void A_document_that_becomes_ready_much_later_is_still_found()
    {
        using var temp = new TempDir();
        Pdf(temp["left.pdf"], "Left", 3);
        Pdf(temp["right.pdf"], "Right", 8);
        temp.File("wait.txt", "not a PDF yet");
        Sta.Run(() =>
        {
            var left = new PreviewPane(showHeader: false, showPopOut: false); var right = new PreviewPane(showHeader: false, showPopOut: false);
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Children = { left, right } };
            var window = new Window { Width = 1000, Height = 700, Content = grid };
            var saved = NativePdfAccess.LookOftenFor;
            NativePdfAccess? access = null;
            try
            {
                NativePdfAccess.LookOftenFor = TimeSpan.FromMilliseconds(300);
                Sta.ShowOffscreen(window);
                left.Show(temp["left.pdf"], delayMs: 0); right.Show(temp["wait.txt"], delayMs: 0);
                Ready(left, temp["left.pdf"]);
                string? problem = null;
                access = new NativePdfAccess(left.Web.Handle, right.Web.Handle, (_, _, error) => problem = error);
                Sta.WaitUntil(() => problem != null, "search slowed down", 30000);
                Assert.False(access.RightAvailable);
                right.Show(temp["right.pdf"], delayMs: 0);
                Sta.WaitUntil(() => access.LeftAvailable && access.RightAvailable, "found later", 30000);
            }
            finally { NativePdfAccess.LookOftenFor = saved; access?.Dispose(); left.DisposeWeb(); right.DisposeWeb(); window.Close(); }
        });
    }

    /// <summary>While a viewer replaces its document, a question about what is in it can hang for half a minute. It is asked again.</summary>
    [Fact]
    public void A_question_the_viewer_never_answers_holds_up_nothing()
    {
        using var temp = new TempDir();
        Pdf(temp["left.pdf"], "Left", 3);
        Pdf(temp["right.pdf"], "Right", 8);
        Sta.Run(() =>
        {
            var owner = new Window(); Sta.ShowOffscreen(owner);
            CompareWindow? window = null; using var never = new ManualResetEventSlim(); int asked = 0, hanging = 0;
            try
            {
                NativePdfAccess.AnswerWithin = TimeSpan.FromSeconds(1);
                NativePdfAccess.BeforeLookingForTest = () => { if (Interlocked.Increment(ref asked) <= 2) { Interlocked.Increment(ref hanging); never.Wait(); } };
                window = new CompareWindow(owner, temp["left.pdf"], temp["right.pdf"]) { Width = 1000, Height = 700 };
                Sta.ShowOffscreen(window);
                Sta.WaitUntil(() => window.SyncScrollCheck.IsEnabled, "scroll link", 20000);
                Assert.Equal(2, hanging);                                // both still hang, and nobody waits for them
            }
            finally
            {
                NativePdfAccess.BeforeLookingForTest = null; NativePdfAccess.AnswerWithin = TimeSpan.FromSeconds(3); never.Set();
                window?.Close(); owner.Close();
            }
        });
    }

    /// <summary>The viewer very rarely loads a PDF and never shows its pages. It is loaded once more, but not when it may ask for a password.</summary>
    [Fact]
    public void A_pdf_without_pages_is_loaded_once_more_but_never_one_with_a_password()
    {
        using var temp = new TempDir();
        Pdf(temp["stuck.pdf"], "Stuck", 3); Pdf(temp["other.pdf"], "Other", 3);
        File.WriteAllText(temp["locked.pdf"], File.ReadAllText(temp["stuck.pdf"]).Replace("/Root 1 0 R", "/Root 1 0 R /Encrypt 9 0 R"));
        Assert.True(PdfLoadWatch.MayAskForPassword(temp["locked.pdf"])); Assert.False(PdfLoadWatch.MayAskForPassword(temp["stuck.pdf"]));
        File.WriteAllBytes(temp["long.pdf"], new byte[(1 << 20) - 3].Concat("/Encrypt"u8.ToArray()).ToArray());
        Assert.True(PdfLoadWatch.MayAskForPassword(temp["long.pdf"])); // across the border of two pieces
        Sta.Run(() =>
        {
            var pane = new PreviewPane(showHeader: false, showPopOut: false); var window = new Window { Width = 700, Height = 700, Content = pane }; int loaded = 0;
            pane.NativePdfLoaded += (_, _) => loaded++;
            try
            {
                PdfLoadWatch.Every = TimeSpan.FromSeconds(1); // a busy computer needs a moment for the pages
                Sta.ShowOffscreen(window);
                // a healthy one: the viewer itself is asked
                pane.Show(temp["other.pdf"], delayMs: 0); Ready(pane, temp["other.pdf"]); Sta.DoEvents(5000);
                Assert.Equal((1, 0), (loaded, pane.PdfLoad.Reloads));
                PdfLoadWatch.Every = TimeSpan.FromMilliseconds(100);
                // no pages at first, and pages after loading it again
                PdfLoadWatch.HasPagesForTest = p => p.PdfLoad.Reloads > 0;
                pane.Show(temp["stuck.pdf"], delayMs: 0);
                Sta.WaitUntil(() => loaded == 3, "loaded again", 20000); Sta.DoEvents(1500);
                Assert.Equal((3, 1), (loaded, pane.PdfLoad.Reloads));
                // never any pages: once is enough
                PdfLoadWatch.HasPagesForTest = _ => false;
                pane.Show(temp["other.pdf"], delayMs: 0);
                Sta.WaitUntil(() => loaded == 5, "loaded again", 20000); Sta.DoEvents(1500);
                Assert.Equal((5, 2), (loaded, pane.PdfLoad.Reloads));
                pane.Show(temp["locked.pdf"], delayMs: 0);
                Sta.WaitUntil(() => loaded == 6, "locked", 20000); Sta.DoEvents(1500);
                Assert.Equal((6, 2), (loaded, pane.PdfLoad.Reloads));
            }
            finally { PdfLoadWatch.HasPagesForTest = null; PdfLoadWatch.Every = TimeSpan.FromSeconds(2); pane.DisposeWeb(); window.Close(); }
        });
    }

    /// <summary>A short page that fits into the viewer needs no scroll bar, like a viewer that is still empty.</summary>
    [Theory]
    [InlineData(612, 792, 500, 1000)] [InlineData(792, 300, 900, 800)] [InlineData(200, 100, 700, 700)] [InlineData(612, 792, 1300, 700)]
    public void A_pdf_that_fits_into_the_viewer_counts_as_shown(int pageWidth, int pageHeight, int width, int height)
    {
        using var temp = new TempDir();
        Pdf(temp["one.pdf"], "One", 1);
        File.WriteAllText(temp["one.pdf"], File.ReadAllText(temp["one.pdf"]).Replace("[0 0 612 792]", $"[0 0 {pageWidth:000} {pageHeight:000}]"));
        Sta.Run(() =>
        {
            var pane = new PreviewPane(showHeader: false, showPopOut: false); var window = new Window { Width = width, Height = height, Content = pane };
            try
            {
                Sta.ShowOffscreen(window); window.MaxHeight = window.MaxWidth = double.PositiveInfinity;
                pane.Show(temp["one.pdf"], delayMs: 0); Ready(pane, temp["one.pdf"]);
                var page = new PdfPageOutline(pane); bool? pages = null;
                Sta.WaitUntil(() => { var asked = page.HasPagesAsync(); Sta.WaitUntil(() => asked.IsCompleted, "asked", 20000); pages = asked.Result; return pages == true; }, "pages shown", 7000); // sooner than it would be loaded again
            }
            finally { pane.DisposeWeb(); window.Close(); }
        });
    }

    /// <summary>Signing accessibility events on and off could take Windows seconds, also for windows of other apps; the next
    /// comparison's scroll link waited for that.</summary>
    [Fact]
    public void Closing_a_comparison_leaves_nothing_the_next_one_waits_for()
    {
        var code = File.ReadAllText(SourceFile("src/Fyltrix/UI/NativePdfAccess.cs")) + File.ReadAllText(SourceFile("src/Fyltrix/UI/NativePdfLocator.cs"));
        Assert.DoesNotMatch(@"Automation\.(Add|Remove)\w*Event", code);
        using var temp = new TempDir();
        Pdf(temp["left.pdf"], "Left", 3);
        Pdf(temp["right.pdf"], "Right", 8);
        Sta.Run(() =>
        {
            var owner = new Window();
            Sta.ShowOffscreen(owner);
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    var window = new CompareWindow(owner,temp["left.pdf"],temp["right.pdf"]) { Width = 1000, Height = 700 };
                    Sta.ShowOffscreen(window);
                    NativePdfAccess? access;
                    try { Sta.WaitUntil(() => window.SyncScrollCheck.IsEnabled,"scroll link",30000); }
                    finally { access = window.PdfAccess; window.Close(); }
                    var waited = System.Diagnostics.Stopwatch.StartNew();
                    Sta.WaitUntil(() => access!.Completion.Task.IsCompleted,"scroll link released",10000);
                    _output.WriteLine($"released {waited.ElapsedMilliseconds} ms after closing");
                }
            }
            finally { owner.Close(); }
        });
    }

    private static string SourceFile(string path)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, path))) return Path.Combine(folder.FullName, path);
        throw new FileNotFoundException(path);
    }

    [Fact]
    public void Both_panes_use_original_native_pdf_documents_with_independent_controllers()
    {
        using var temp = new TempDir();
        Pdf(temp["left.pdf"], "Selectable left text");
        Pdf(temp["right.pdf"], "Selectable right text", 20);
        var leftHash = SHA256.HashData(File.ReadAllBytes(temp["left.pdf"]));
        var rightHash = SHA256.HashData(File.ReadAllBytes(temp["right.pdf"]));
        Sta.Run(() =>
        {
            var owner = new Window();
            Sta.ShowOffscreen(owner);
            var window = new CompareWindow(owner,temp["left.pdf"],temp["right.pdf"]) { Width = 1400, Height = 900 };
            try
            {
                Sta.ShowOffscreen(window);
                Ready(window.LeftPane,temp["left.pdf"]);
                Ready(window.RightPane,temp["right.pdf"]);
                Sta.WaitUntil(() => window.SyncScrollCheck.IsEnabled,"native PDF accessibility synchronization",30000);
                Assert.True(window.SyncScrolling);
                Assert.Contains("relative", window.SyncScrollCheck.ToolTip.ToString());
                Assert.False(window.LeftPane.ReportsScroll);
                Assert.False(window.RightPane.ReportsScroll);
                Assert.NotSame(window.LeftPane.Web.CoreWebView2,window.RightPane.Web.CoreWebView2);
                Assert.True(window.LeftPane.Web.CoreWebView2.Settings.IsZoomControlEnabled);
                Assert.True(window.RightPane.Web.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled);
                Assert.Equal(Microsoft.Web.WebView2.Core.CoreWebView2PdfToolbarItems.None, window.LeftPane.Web.CoreWebView2.Settings.HiddenPdfToolbarItems);
                Assert.Equal("false",Eval(window.LeftPane,"String(!!document.querySelector('.pdf-pages'))"));
                _output.WriteLine("Left PDF DOM: " + Eval(window.LeftPane,"document.documentElement.outerHTML"));
                string leftSession = NativeSession(window.LeftPane,"left.pdf"), rightSession = NativeSession(window.RightPane,"right.pdf");
                Sta.WaitUntil(() => NativeEval(window.LeftPane,leftSession,"String(!!document.getElementById('pageselector') && !!document.getElementById('zoom-in'))") == "true", "native PDF controls",30000);
                Sta.WaitUntil(() => NativeEval(window.RightPane,rightSession,"String(!!document.getElementById('pageselector'))") == "true", "right PDF controls",30000);
                Assert.Equal("1",NativeEval(window.LeftPane,leftSession,"document.getElementById('pageselector').value"));
                Assert.Equal("1",NativeEval(window.RightPane,rightSession,"document.getElementById('pageselector').value"));
                var zoom = window.RightPane.Web.ZoomFactor;
                window.LeftPane.Web.ZoomFactor = 1.25;
                Assert.Equal(zoom,window.RightPane.Web.ZoomFactor);
                Assert.Equal(PreviewUrls.FileUrl(temp["right.pdf"]),window.RightPane.Web.CoreWebView2.Source);
                using var image = File.Create(Path.Combine(Sta.ShotsDir,"compare-native-pdf-left.png"));
                var capture = window.LeftPane.Web.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
                Sta.WaitUntil(() => capture.IsCompleted,"native PDF capture");
                capture.GetAwaiter().GetResult();
                var swap = VisualTree.FindDescendants<Button>(window).Single(button => button.ToolTip?.ToString() == "Swap left and right");
                swap.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Ready(window.LeftPane,temp["right.pdf"]);
                Ready(window.RightPane,temp["left.pdf"]);
                Sta.WaitUntil(() => window.SyncScrollCheck.IsEnabled,"native PDF access after swapping",30000);
            }
            finally { window.Close(); owner.Close(); }
        });
        Assert.Equal(leftHash,SHA256.HashData(File.ReadAllBytes(temp["left.pdf"])));
        Assert.Equal(rightHash,SHA256.HashData(File.ReadAllBytes(temp["right.pdf"])));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Compare_has_no_native_owner_or_topmost_style_and_parent_close_cleans_it_up(bool maximized)
    {
        using var temp = new TempDir();
        temp.File("a.txt","left"); temp.File("b.txt","right");
        Sta.Run(() =>
        {
            var owner = new Window();
            Sta.ShowOffscreen(owner);
            var window = new CompareWindow(owner,temp["a.txt"],temp["b.txt"]);
            try
            {
                Assert.True(window.ShowInTaskbar);
                // Create the independent HWND without showing it. ShowOffscreen deliberately sets
                // ShowInTaskbar=false, which makes WPF assign a hidden framework owner instead.
                new WindowInteropHelper(window).EnsureHandle();
                Assert.Null(window.Owner);
                Assert.False(window.Topmost);
                var hwnd = new WindowInteropHelper(window).Handle;
                Assert.Equal(IntPtr.Zero,GetWindow(hwnd,4)); // GW_OWNER
                Assert.Equal(0,GetWindowLongPtr(hwnd,-20).ToInt64() & 8); // WS_EX_TOPMOST
                // Changing native WS_MAXIMIZE on this offscreen window never activates it.
                var style = GetWindowLongPtr(hwnd,-16).ToInt64();
                if (maximized) SetWindowLongPtr(hwnd,-16,new IntPtr(style | 0x01000000));
                Assert.Equal(IntPtr.Zero,GetWindow(hwnd,4));
                bool closed = false;
                window.Closed += (_,_) => closed = true;
                owner.Close();
                Assert.True(closed);
                Assert.Throws<ObjectDisposedException>(() => window.LeftPane.Web.CoreWebView2);
            }
            finally { if (window.IsVisible) window.Close(); owner.Close(); }
        });
    }

    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd,int index,IntPtr value);

    [Theory]
    [InlineData("encrypted")] [InlineData("corrupt")] [InlineData("many-pages")]
    public void Difficult_pdf_inputs_keep_native_handling_without_modifying_sources(string kind)
    {
        using var temp = new TempDir();
        Pdf(temp["left.pdf"],"Known good left");
        Pdf(temp["right.pdf"],"Right document",kind == "many-pages" ? 500 : 3);
        var right = temp["right.pdf"];
        if (kind == "encrypted")
        {
            using var document = PdfSharp.Pdf.IO.PdfReader.Open(right,PdfSharp.Pdf.IO.PdfDocumentOpenMode.Modify);
            document.SecuritySettings.UserPassword = "fixture-only";
            right = temp["locked.pdf"];
            document.Save(right);
        }
        else if (kind == "corrupt") File.WriteAllText(right,"%PDF-1.7\nBroken test document\n");
        var before = SHA256.HashData(File.ReadAllBytes(right));
        Sta.Run(() =>
        {
            var owner = new Window();
            Sta.ShowOffscreen(owner);
            var compare = new CompareWindow(owner,temp["left.pdf"],right) { Width = 1400, Height = 900 };
            try
            {
                Sta.ShowOffscreen(compare);
                Ready(compare.LeftPane,temp["left.pdf"]);
                Ready(compare.RightPane,right);
                compare.SyncScrolling = false;
                Assert.False(compare.SyncScrolling);
                Assert.Equal("false",Eval(compare.RightPane,"String(!!document.querySelector('.pdf-pages'))"));
                _output.WriteLine($"{kind}: handled by native PDF host, {new FileInfo(right).Length} bytes. Password/error visual acceptance is separate from navigation/MIME verification.");
            }
            finally {compare.Close();owner.Close();}
        });
        Assert.Equal(before,SHA256.HashData(File.ReadAllBytes(right)));
    }
}
