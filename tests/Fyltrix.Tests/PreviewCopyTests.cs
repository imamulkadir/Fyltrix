using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Preview;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Ctrl+C in a preview copies what is highlighted there, never the file. The real clipboard is not used.</summary>
[Collection("UI")]
public class PreviewCopyTests
{
    /// <summary>A key as the web view hands it on: raised from the web view, while WPF has nothing focused. True if Fyltrix took it.</summary>
    private static bool Press(UIElement from, Key key, ModifierKeys mods)
    {
        MainWindow.KeyModifiersForTest = mods;
        try
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(from)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            from.RaiseEvent(e);
            return e.Handled;
        }
        finally { MainWindow.KeyModifiersForTest = null; }
    }

    [Fact]
    public void Keys_in_a_preview_are_left_to_it_and_never_act_on_the_file()
    {
        using var t = new TempDir();
        t.File("data/a.txt", "a");
        var before = MainWindow.ClipboardFactory;
        var clipboard = new MemoryFileClipboard();
        MainWindow.ClipboardFactory = () => clipboard;
        try
        {
            Sta.Run(() =>
            {
                var w = MainWindowUiTests.OpenWindow(t, t["data"], s => s.PreviewVisible = true);
                try
                {
                    int asked = 0;
                    w.ConfirmPermanentDeleteForTest = _ => { asked++; return false; };
                    w.View!.SelectPaths(new[] { t["data/a.txt"] });
                    Sta.DoEvents(100);
                    foreach (UIElement source in new UIElement[] { w.PreviewForTest.Web, w.PreviewForTest })
                    {
                        Keyboard.ClearFocus();
                        Assert.False(Press(source, Key.C, ModifierKeys.Control));
                        Assert.False(Press(source, Key.X, ModifierKeys.Control));
                        Assert.False(Press(source, Key.C, ModifierKeys.Control | ModifierKeys.Shift));
                        Assert.Null(clipboard.Data);
                        Assert.False(Press(source, Key.Delete, ModifierKeys.Shift));
                        Assert.Equal(0, asked);
                        Assert.False(Press(source, Key.F2, ModifierKeys.None));
                        Assert.False(w.View.IsRenaming);
                        Assert.True(Press(source, Key.F5, ModifierKeys.None)); // shortcuts of the window go on working
                    }

                    // in the file list they are for the file, as before
                    Sta.WaitUntil(() => w.View.Items.Count > 0, "refreshed");
                    w.View.SelectPaths(new[] { t["data/a.txt"] });
                    Assert.True(Press(w.View.List, Key.Delete, ModifierKeys.Shift));
                    Assert.Equal(1, asked);
                    Assert.True(Press(w.View.List, Key.C, ModifierKeys.Control));
                    Assert.Equal(t["data/a.txt"], Assert.Single((string[])clipboard.Data!.GetData(DataFormats.FileDrop)));
                }
                finally { w.Settings.ConfirmCloseTabs = false; w.Close(); }
            });
        }
        finally { MainWindow.ClipboardFactory = before; }
    }

    [Fact]
    public void Text_of_every_kind_of_file_can_be_highlighted()
    {
        using var t = new TempDir();
        t.File("plain.txt", "first line\nsecond line");
        t.File("code.cs", "class Sample\n{\n    int x = 1;\n}");
        t.File("data.json", "{\"name\":\"Fyltrix\",\"list\":[1,2]}");
        t.File("notes.md", "# Title\n\nSome *words* here");
        t.File("table.csv", "Name,Age\nAnn,31\nBob,42");
        t.File("sheet.xls", "Name,Age\nAnn,31\nBob,42");
        t.File("page.html", "<html><body><p>A web page</p></body></html>");
        t.File("Makefile", "all:\n\techo done");
        Zip(t["letter.docx"], ("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
            ("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"r1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
            ("word/document.xml", "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>Dear reader</w:t></w:r></w:p></w:body></w:document>"));
        Zip(t["files.zip"], ("inside.txt", "x"));
        Deck(t["deck.pptx"]);
        Sta.Run(() =>
        {
            using var h = new PreviewUiTests.Host();
            // everything highlighted; what Ctrl+C puts on the clipboard is this text
            string All(string file, string wait)
            {
                h.ShowAndWaitForText(t[file], s => s.Contains(wait));
                h.Eval("(() => { const s = getSelection(); s.removeAllRanges(); const r = document.createRange(); r.selectNodeContents(document.getElementById('root') || document.body); s.addRange(r); return ''; })()");
                Assert.Equal("copy", h.Eval("(() => { const e = new Event('copy', { bubbles: true, cancelable: true }); return document.body.dispatchEvent(e) ? 'copy' : 'blocked'; })()"));
                return h.Eval("getSelection().toString()").Replace("\r\n", "\n");
            }
            Assert.Equal("first line\nsecond line", All("plain.txt", "second").Trim());
            var code = All("code.cs", "Sample");
            Assert.Contains("class Sample\n{\n    int x = 1;\n}", code);
            Assert.DoesNotContain("1\n2\n3", code); // no line numbers
            Assert.Contains("\"name\": \"Fyltrix\"", All("data.json", "Fyltrix"));
            Assert.Contains("Some words here", All("notes.md", "words"));
            foreach (var table in new[] { "table.csv", "sheet.xls" })
            {
                var lines = All(table, "Bob").Split('\n').Select(l => l.Trim()).ToArray();
                Assert.Contains("Ann\t31", lines); // pastes into cells, without the row number
                Assert.Contains("Bob\t42", lines);
            }
            Assert.Contains("A web page", All("page.html", "web page"));
            Assert.Contains("echo done", All("Makefile", "echo"));
            Assert.Contains("Dear reader", All("letter.docx", "Dear"));
            Assert.Contains("inside.txt", All("files.zip", "inside"));
        });
    }

    [Fact]
    public void Ctrl_C_on_a_picture_asks_for_the_picture_and_only_there()
    {
        using var t = new TempDir();
        File.WriteAllBytes(t["p.png"], Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
        t.File("a.txt", "text");
        Sta.Run(() =>
        {
            using var h = new PreviewUiTests.Host();
            // the page's message is caught, so nothing reaches the real clipboard
            const string press = "(() => { let said = ''; const real = window.post; window.post = m => said += m; document.dispatchEvent(new KeyboardEvent('keydown', { key: 'c', ctrlKey: true, bubbles: true, cancelable: true })); window.post = real; return said || 'nothing'; })()";
            h.ShowAndWaitForText(t["p.png"], s => s.Contains("1 × 1"));
            Assert.Equal("copy-image", h.Eval(press));
            h.ShowAndWaitForText(t["a.txt"], s => s.Contains("text"));
            Assert.Equal("nothing", h.Eval(press));
        });
    }

    [Fact]
    public void Slides_are_read_in_the_order_shown_with_tables_and_line_breaks()
    {
        using var t = new TempDir();
        Deck(t["deck.pptx"]);
        var slides = SlideText.Read(t["deck.pptx"]);
        Assert.Equal(new[] { 1, 2, 3 }, slides.Select(s => s.Number));
        Assert.Equal(new[] { "Shown first", "Two\nlines" }, slides[0].Paragraphs);
        Assert.Equal(new[] { "Name\tAge", "Ann\t31" }, slides[1].Paragraphs);
        Assert.Empty(slides[2].Paragraphs);

        t.File("fake.pptx", "not a presentation");
        Assert.Throws<InvalidDataException>(() => SlideText.Read(t["fake.pptx"]));
        Zip(t["broken.pptx"], ("ppt/_rels/presentation.xml.rels", "<a"), ("ppt/presentation.xml", "<b"));
        Assert.Throws<InvalidDataException>(() => SlideText.Read(t["broken.pptx"]));
        Zip(t["entity.pptx"], ("ppt/_rels/presentation.xml.rels", "<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///c:/windows/win.ini\">]><x>&e;</x>"), ("ppt/presentation.xml", "<b/>"));
        Assert.Throws<InvalidDataException>(() => SlideText.Read(t["entity.pptx"]));
    }

    [Fact]
    public void The_text_of_a_presentation_can_be_shown_and_highlighted()
    {
        using var t = new TempDir();
        Deck(t["deck.pptx"]);
        t.File("a.txt", "text");
        var bytes = File.ReadAllBytes(t["deck.pptx"]);
        Sta.Run(() =>
        {
            using var h = new PreviewUiTests.Host();
            h.Pane.Show(t["deck.pptx"], delayMs: 0);
            Sta.DoEvents(300);
            if (h.Pane.SlideTextButton.IsVisible) h.Pane.SlideTextButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); // without PowerPoint the text is there at once
            string text = "";
            Sta.WaitUntil(() => (text = h.Eval("document.getElementById('root')?.innerText || ''")).Contains("Ann"), "slides' text");
            Assert.Contains("Slide 2", text);
            Assert.True(h.Pane.Web.IsVisible);
            h.Eval("(() => { getSelection().selectAllChildren(document.getElementById('root')); return ''; })()");
            var copied = h.Eval("getSelection().toString()");
            Assert.Contains("Shown first", copied);
            Assert.Contains("Ann\t31", copied);

            h.ShowAndWaitForText(t["a.txt"], s => s.Contains("text"));
            Assert.False(h.Pane.SlideTextButton.IsVisible);
        });
        Assert.Equal(bytes, File.ReadAllBytes(t["deck.pptx"]));
    }

    private static void Zip(string path, params (string Name, string Text)[] parts)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in parts)
        {
            using var w = new StreamWriter(zip.CreateEntry(name).Open());
            w.Write(text);
        }
    }

    /// <summary>Three slides, whose files are numbered in another order than they are shown.</summary>
    private static void Deck(string path)
    {
        const string ns = "xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:p=\"http://schemas.openxmlformats.org/presentationml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
        static string Run(string s) => $"<a:r><a:t>{s}</a:t></a:r>";
        static string Cell(string s) => $"<a:tc><a:txBody><a:p>{Run(s)}</a:p></a:txBody></a:tc>";
        Zip(path,
            ("ppt/presentation.xml", $"<p:presentation {ns}><p:sldIdLst><p:sldId id=\"256\" r:id=\"b\"/><p:sldId id=\"257\" r:id=\"a\"/><p:sldId id=\"258\" r:id=\"c\"/></p:sldIdLst></p:presentation>"),
            ("ppt/_rels/presentation.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"a\" Target=\"slides/slide1.xml\"/><Relationship Id=\"b\" Target=\"slides/slide2.xml\"/><Relationship Id=\"c\" Target=\"/ppt/slides/slide3.xml\"/></Relationships>"),
            ("ppt/slides/slide1.xml", $"<p:sld {ns}><a:tbl><a:tr>{Cell("Name")}{Cell("Age")}</a:tr><a:tr>{Cell("Ann")}{Cell("31")}</a:tr></a:tbl></p:sld>"),
            ("ppt/slides/slide2.xml", $"<p:sld {ns}><p:txBody><a:p>{Run("Shown ")}{Run("first")}</a:p><a:p/><a:p>{Run("Two")}<a:br/>{Run("lines")}</a:p></p:txBody></p:sld>"),
            ("ppt/slides/slide3.xml", $"<p:sld {ns}/>"));
    }
}
