using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Fyltrix.PlacementProbe;

/// <summary>Files and folders made up for the README's pictures: nobody's own, and the same every time.</summary>
internal static class ReadmeSamples
{
    internal static void Make(string root)
    {
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()) throw new IOException("The sample folder must be new or empty: " + root);
        string At(string path) { var full = Path.Combine(root, path); Directory.CreateDirectory(Path.GetDirectoryName(full)!); return full; }
        var when = new DateTime(2026, 12, 28, 9, 30, 0);
        void Text(string path, string text) { File.WriteAllText(At(path), text.ReplaceLineEndings("\r\n")); }
        void Bytes(string path, int kb, int seed = 1) { var b = new byte[kb * 1024]; new Random(seed).NextBytes(b); File.WriteAllBytes(At(path), b); }

        Text("Welcome.md", """
            # Harbour project

            A small website for a **boat rental**: pictures, prices and a booking form.

            | Part | Who | Done |
            | --- | --- | --- |
            | Design | Mara | 100 % |
            | Website | Jonas | 70 % |
            | Photos | Lea | 40 % |

            - [x] Logo and colours
            - [x] First page
            - [ ] Booking form

            ```js
            const price = (hours, boat) =>
              hours * boat.rate + (boat.crew ? 45 : 0);
            ```

            > Next meeting: Thursday, 10:00
            """);
        Text("Release checklist.md", "# Release\n\n- [x] Texts\n- [ ] Pictures\n- [ ] Prices\n");
        Text("Budget 2027.csv", "Item,Planned,Spent,Left,Who\nDesign,2400,2310,90,Mara\nWebsite,6800,4120,2680,Jonas\nPhotos,1500,640,860,Lea\nHosting,240,60,180,Jonas\nPrinting,900,0,900,Mara\nTravel,700,385,315,Lea\n");
        Text("workspace.json", "{\n  \"name\": \"Harbour\",\n  \"version\": 3,\n  \"boats\": [\n    { \"id\": 1, \"name\": \"Seagull\", \"seats\": 6, \"rate\": 48.5 },\n    { \"id\": 2, \"name\": \"Anchor\", \"seats\": 10, \"rate\": 72.0 }\n  ],\n  \"open\": { \"from\": \"2027-04-01\", \"to\": \"2027-10-15\" },\n  \"online\": true\n}\n");
        string code = """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace Harbour;

            /// <summary>What a boat costs for some hours.</summary>
            public sealed class PriceList
            {
                private readonly Dictionary<string, decimal> _rates = new();

                public void Add(string boat, decimal perHour) => _rates[boat] = perHour;

                public decimal For(string boat, int hours, bool crew)
                {
                    if (!_rates.TryGetValue(boat, out var rate))
                        throw new ArgumentException($"No price for {boat}.");
                    decimal sum = rate * hours;
                    if (hours >= 8) sum *= 0.9m; // a whole day is cheaper
                    return crew ? sum + 45m : sum;
                }

                public IEnumerable<string> Cheapest(int count) =>
                    _rates.OrderBy(r => r.Value).Take(count).Select(r => r.Key);
            }
            """;
        Text("Projects/Website/PriceList.cs", code);
        Text("Projects/Website (old)/PriceList.cs", code.Replace("    if (hours >= 8) sum *= 0.9m; // a whole day is cheaper\n        ", "").Replace("int hours, bool crew", "int hours").Replace("return crew ? sum + 45m : sum;", "return sum;").Replace("decimal sum = rate * hours;\n", "decimal sum = rate * hours;\n"));
        foreach (var (name, now, old) in new[] { ("index.html", "<h1>Harbour</h1>\n<p>Rent a boat.</p>\n", "<h1>Harbour</h1>\n"), ("style.css", "body { margin: 0 }\nh1 { color: #0a64c2 }\n", "body { margin: 0 }\n"), ("prices.json", "{ \"Seagull\": 48.5 }\n", "{ \"Seagull\": 48.5 }\n"), ("about.html", "<p>About us</p>\n", "<p>About us</p>\n") })
        { Text("Projects/Website/" + name, now); Text("Projects/Website (old)/" + name, old); }
        Text("Projects/Website/booking.html", "<form></form>\n"); Text("Projects/Website (old)/contact.html", "<p>Call us</p>\n");
        foreach (var n in new[] { "01 Project brief", "02 Design review", "03 Meeting notes", "04 User guide", "05 Price ideas", "06 Press text" }) Text($"Documents/{n}.txt", n + "\n\nA sample document.\n");

        string[] places = { "Harbour at dawn", "Mountain lake", "Evening beach", "Forest morning", "Desert road", "Winter hills", "Green valley", "Purple dusk", "Island", "Old lighthouse", "Spring meadow", "Night sky" };
        for (int i = 0; i < places.Length; i++) Picture(At($"Pictures/{places[i]}.png"), i, 1200, 800);
        foreach (int i in new[] { 0, 2, 8 }) File.Copy(At($"Pictures/{places[i]}.png"), At($"Travel/{places[i]} (copy).png"));
        File.Copy(At("Documents/04 User guide.txt"), At("Travel/Guide.txt"));
        foreach (var (n, kb) in new[] { ("Morning tide.mp3", 4200), ("Sailing song.mp3", 5100), ("Waves.flac", 18400) }) Bytes("Music/" + n, kb, kb);
        foreach (var (n, kb) in new[] { ("Harbour tour.mp4", 42000), ("Interview.mov", 26500), ("Drone.mp4", 15800) }) Bytes("Videos/" + n, kb, kb);
        Bytes("Backup/Website 2026-11.bak", 9400, 3); Bytes("Backup/Website 2026-12.bak", 11800, 4);
        foreach (var (n, t) in new[] { ("Invoice 1041", "Design"), ("Invoice 1042", "Photos"), ("Invoice 1043", "Hosting") }) Pdf(At($"Invoices/{n}.pdf"), n, t, second: false, comments: false);
        Pdf(At("Reports/Report draft.pdf"), "Annual report", "draft", second: false, comments: true);
        Pdf(At("Reports/Report final.pdf"), "Annual report", "final", second: true, comments: true);
        foreach (var n in new[] { "Sailing for beginners", "Knots" }) Text($"Books/{n}.txt", n);
        using (var zip = ZipFile.Open(At("Website.zip"), ZipArchiveMode.Create))
            foreach (var f in Directory.GetFiles(At("Projects/Website"))) { File.SetLastWriteTime(f, when.AddDays(-2)); zip.CreateEntryFromFile(f, "Website/" + Path.GetFileName(f)); }

        int k = 0;
        foreach (var entry in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).OrderByDescending(e => e.Length))
        {
            var at = when.AddHours(-(k++ * 7 % 400)).AddMinutes(k * 13 % 60);
            if (Directory.Exists(entry)) Directory.SetLastWriteTime(entry, at); else File.SetLastWriteTime(entry, at);
        }
        // the old website is older than the new one, and what didn't change is the same in both
        foreach (var old in Directory.GetFiles(At("Projects/Website (old)")))
        {
            var now = At("Projects/Website/" + Path.GetFileName(old));
            bool same = File.Exists(now) && File.ReadAllBytes(now).AsSpan().SequenceEqual(File.ReadAllBytes(old));
            File.SetLastWriteTime(old, same ? File.GetLastWriteTime(now) : when.AddDays(-40));
        }
        File.SetLastWriteTime(At("Backup/Website 2026-11.bak"), new DateTime(2026, 11, 30, 18, 0, 0));
    }

    /// <summary>A landscape: sky, sun and some rows of hills.</summary>
    private static void Picture(string path, int kind, int w, int h)
    {
        (string Top, string Low, string Sun, string Far, string Near)[] skies =
        {
            ("#1B3A6B", "#F7B267", "#FFF1C9", "#5B5B8C", "#1F2A44"), ("#3A7BD5", "#CFE9F7", "#FFFFFF", "#6C93B5", "#22506B"), ("#FF7E5F", "#FEB47B", "#FFF3D6", "#A24A62", "#4A2545"), ("#A8E063", "#F4F9D9", "#FFFFFF", "#6BA368", "#1F4D2B"),
            ("#F2994A", "#F2D9A0", "#FFF8E1", "#C7733F", "#6E3B1F"), ("#9FC5E8", "#F3F7FB", "#FFFFFF", "#B7CCE0", "#6E8FB0"), ("#56CCF2", "#E3F6E0", "#FFFDE7", "#7CC36A", "#2E7D32"), ("#41295A", "#C86DD7", "#FFE0F7", "#6A3D8A", "#241436"),
            ("#00B4DB", "#BDEFF7", "#FFFFFF", "#2F8F9D", "#145A64"), ("#2C3E50", "#FD746C", "#FFE9C4", "#50475E", "#1B1F2E"), ("#74EBD5", "#FFF6C2", "#FFFFFF", "#9CCB6B", "#4E8B3A"), ("#0B1026", "#2B3467", "#F5F3CE", "#1D2450", "#070A18"),
        };
        var s = skies[kind % skies.Length]; var r = new Random(kind * 31 + 7);
        Color C(string c) => (Color)ColorConverter.ConvertFromString(c);
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(C(s.Top), C(s.Low), 90), null, new Rect(0, 0, w, h));
            var sun = new Point(w * (.2 + r.NextDouble() * .6), h * (.22 + r.NextDouble() * .25));
            dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, C(s.Sun).R, C(s.Sun).G, C(s.Sun).B), Colors.Transparent), null, sun, 260, 260);
            dc.DrawEllipse(new SolidColorBrush(C(s.Sun)), null, sun, 62, 62);
            if (kind is 7 or 11) for (int i = 0; i < 130; i++) dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)r.Next(90, 240), 255, 255, 255)), null, new Point(r.Next(w), r.Next(h / 2)), 1.6, 1.6);
            for (int row = 0; row < 4; row++)
            {
                double part = row / 3.0, y0 = h * (.52 + row * .13), a = 70 - row * 10, p1 = r.NextDouble() * 6, p2 = r.NextDouble() * 6, f = 1.5 + r.NextDouble() * 2;
                var (x, z) = (C(s.Far), C(s.Near));
                var c = Color.FromRgb((byte)(x.R + (z.R - x.R) * part), (byte)(x.G + (z.G - x.G) * part), (byte)(x.B + (z.B - x.B) * part));
                var g = new StreamGeometry();
                using (var d = g.Open())
                {
                    d.BeginFigure(new Point(0, h), true, true);
                    for (int i = 0; i <= 120; i++) { double t = i / 120.0; d.LineTo(new Point(w * t, y0 - a * Math.Sin(t * f * Math.PI + p1) - a * .4 * Math.Sin(t * f * 3.1 * Math.PI + p2)), false, true); }
                    d.LineTo(new Point(w, h), false, true);
                }
                dc.DrawGeometry(new SolidColorBrush(c), null, g);
            }
        }
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
        using var file = File.Create(path); png.Save(file);
    }

    private static void Pdf(string path, string title, string what, bool second, bool comments)
    {
        PdfSharp.Fonts.GlobalFontSettings.FontResolver ??= new WindowsFonts();
        using var doc = new PdfDocument();
        doc.Info.Title = title;
        XFont head = new("Segoe UI", 24, XFontStyleEx.Bold), sub = new("Segoe UI", 13, XFontStyleEx.Bold), body = new("Segoe UI", 11);
        for (int n = 0; n < (comments ? 2 : 1); n++)
        {
            var page = doc.AddPage(); page.Width = XUnit.FromPoint(595); page.Height = XUnit.FromPoint(842);
            using var g = XGraphics.FromPdfPage(page);
            g.DrawRectangle(new XSolidBrush(XColor.FromArgb(10, 100, 194)), 0, 0, 595, 12);
            g.DrawString(n == 0 ? title : "Outlook", head, XBrushes.Black, 56, 84);
            string[] lines = comments
                ? (n == 0
                    ? new[] { "#Summary", "The harbour had its best season so far. We rented boats on", second ? "214 days, and 18 percent more guests came than last year." : "198 days, and 12 percent more guests came than last year.", "Most of them booked online for the first time.", "#Boats", "Two new boats joined the fleet in May: Seagull and Anchor.", second ? "Both were booked on every weekend until October." : "Both were popular.", "#Guests", "Families stayed longest, on average six hours.", "We asked 340 guests; 96 percent would come again." }
                    : new[] { "#Next season", "The season starts on 1 April. Prices stay the same.", second ? "A booking form on the website replaces phone calls." : "We plan a booking form on the website.", "#Team", "One more skipper will join in spring." })
                : new[] { "#" + what, "Harbour project, December 2026", "Amount: 480.00", "Please pay within 14 days. Thank you!" };
            double y = 130;
            foreach (var line in lines)
            {
                if (line[0] == '#') { y += 16; g.DrawString(line[1..], sub, new XSolidBrush(XColor.FromArgb(10, 100, 194)), 56, y); y += 22; }
                else { g.DrawString(line, body, XBrushes.Black, 56, y); y += 18; }
            }
            if (comments && n == 0)
            {
                double[] w = second ? new[] { 130, 96, 70.0 } : new[] { 130, 78, 60.0 }; string[] bars = { "Website", "Phone", "On site" };
                for (int i = 0; i < 3; i++) { g.DrawString(bars[i], body, XBrushes.Black, 56, 480 + i * 30); g.DrawRectangle(new XSolidBrush(XColor.FromArgb(90, 169, 255)), 130, 468 + i * 30, w[i] * 2.4, 16); }
            }
        }
        if (comments)
        {
            PdfDictionary Note(string type, string text, string who, double x, double top, double wide, double high, string colour, string date)
            {
                double y2 = 842 - top, y1 = y2 - high; var a = new PdfDictionary(doc);
                a.Elements.SetName("/Type", "/Annot"); a.Elements.SetName("/Subtype", "/" + type); a.Elements.SetString("/Contents", text); a.Elements.SetString("/T", who); a.Elements.SetString("/CreationDate", date); a.Elements.SetString("/NM", text.GetHashCode().ToString());
                PdfArray Numbers(params double[] all) { var p = new PdfArray(doc); foreach (var one in all) p.Elements.Add(new PdfReal(one)); return p; }
                a.Elements["/Rect"] = Numbers(x, y1, x + wide, y2);
                var c = (Color)ColorConverter.ConvertFromString(colour); a.Elements["/C"] = Numbers(c.R / 255.0, c.G / 255.0, c.B / 255.0);
                if (type is "Highlight" or "Underline") a.Elements["/QuadPoints"] = Numbers(x, y2, x + wide, y2, x, y1, x + wide, y1);
                doc.Internals.AddObject(a); return a;
            }
            var first = second
                ? new[] { Note("Highlight", "Number checked with the booking list.", "Mara", 54, 177, 290, 17, "#FFE066", "D:20261218101500"), Note("Highlight", "Better than just \"popular\". Thank you!", "Lea", 54, 269, 250, 17, "#B2F2BB", "D:20261219090000"), Note("Underline", "Can we show this on the website?", "Jonas", 54, 343, 260, 17, "#4DABF7", "D:20261219113000") }
                : new[] { Note("Highlight", "Is this number final? Please check it with the booking list.", "Mara", 54, 177, 290, 17, "#FFE066", "D:20261214101500"), Note("Highlight", "Please be more exact here.", "Lea", 54, 269, 110, 17, "#FFC9C9", "D:20261214153000") };
            var on = new PdfArray(doc); foreach (var a in first) on.Elements.Add(a.Reference!);
            if (!second)
            {
                var reply = new PdfDictionary(doc); reply.Elements.SetName("/Type", "/Annot"); reply.Elements.SetName("/Subtype", "/Text"); reply.Elements.SetString("/Contents", "I will check it on Monday."); reply.Elements.SetString("/T", "Jonas"); reply.Elements.SetString("/CreationDate", "D:20261215080000");
                var box = new PdfArray(doc); foreach (var one in new[] { 54.0, 640, 70, 656 }) box.Elements.Add(new PdfReal(one)); reply.Elements["/Rect"] = box; reply.Elements.SetInteger("/F", 2);
                doc.Internals.AddObject(reply); reply.Elements["/IRT"] = first[0].Reference; on.Elements.Add(reply.Reference!);
            }
            doc.Pages[0].Elements["/Annots"] = on;
            var later = Note("Highlight", second ? "Jonas: ready in March." : "When?", "Mara", 54, 177, 240, 17, "#FFE066", "D:20261216100000"); var two = new PdfArray(doc); two.Elements.Add(later.Reference!); doc.Pages[1].Elements["/Annots"] = two;
        }
        doc.Save(path);
    }

    private sealed class WindowsFonts : PdfSharp.Fonts.IFontResolver
    {
        public PdfSharp.Fonts.FontResolverInfo? ResolveTypeface(string family, bool bold, bool italic) => new(bold ? "segoeuib" : "segoeui");
        public byte[]? GetFont(string face) => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), face + ".ttf"));
    }
}
