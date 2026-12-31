using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The Fyltrix logo: an F whose top is a folder with its tab, and whose middle bar is a branch that ends in a point.
// White and green on a very dark rounded square, drawn on a 64 x 64 grid.
// One definition drives every output, so the SVGs, PNGs and .ico always match.

var outDir = args.Length > 0 ? args[0] : RepoAssets();
Directory.CreateDirectory(outDir);
var sta = new Thread(() => Generate(outDir)); // WPF rendering needs an STA thread
sta.SetApartmentState(ApartmentState.STA);
sta.Start();
sta.Join();

static void Generate(string outDir)
{

const string Dark = "#0C1210", White = "#F2FAF5", Green = "#3FE08A";
// The F in the middle of the square. On a dark taskbar the square can hardly be seen, so up to 48 px the F goes almost to its edge and is
// about as tall as the icons beside it; larger ones have more room around it.
Matrix PlaceFor(int size)
{
    double scale = size <= 48 ? 1.32 : 1.16, right = 32 - 33.75 * scale, down = 32 - 34 * scale;
    if (size <= 48)
    {
        // the stem and the top begin on a whole pixel, or they blur; in doubt a little to the right, because the F's weight is on the left
        double pixel = 64.0 / size, x = 16.5 * scale + right, y = 13 * scale + down;
        (right, down) = (right + Math.Round(x / pixel + 0.15) * pixel - x, down + Math.Round(y / pixel) * pixel - y);
    }
    return new Matrix(scale, 0, 0, scale, right, down);
}
Shape Square() => new("M14,0 H50 A14,14 0 0 1 64,14 V50 A14,14 0 0 1 50,64 H14 A14,14 0 0 1 0,50 V14 A14,14 0 0 1 14,0 Z", Fill: Dark, OnGrid: true);
Shape Branch(double width) => new("M22,48 A9,8 0 0 1 31,40 H43", Stroke: Green, StrokeWidth: width);
var folder = new Shape("M16.5,18 A5,5 0 0 1 21.5,13 H28.5 A4,4 0 0 1 31.4,14.25 L34,17 H46 A5,5 0 0 1 51,22 V23 A4,4 0 0 1 47,27 H29.5 A2,2 0 0 0 27.5,29 V49.5 A5.5,5.5 0 0 1 16.5,49.5 Z", Fill: White);
var point = new Shape("M36,40 A7.5,7.5 0 1 0 51,40 A7.5,7.5 0 1 0 36,40 Z", Fill: Green);

var shapes = new List<Shape> { Square(), Branch(9.5), folder, point };
// 24 px and below: the point would only blur, so the branch is a plain, slightly thicker bar
const int SmallUpTo = 24;
var smallShapes = new List<Shape> { Square(), Branch(10.5), folder };

File.WriteAllText(Path.Combine(outDir, "Fyltrix.svg"), Svg(shapes, PlaceFor(256)));
File.WriteAllText(Path.Combine(outDir, "Fyltrix-small.svg"), Svg(smallShapes, PlaceFor(24)));

// ---- PNGs and ICO ----
// 30 and 36: the taskbar at 125 and 150 %
var icoSizes = new[] { 16, 20, 24, 30, 32, 36, 40, 48, 64, 96, 128, 256 };
var pngSizes = new[] { 16, 24, 32, 48, 64, 128, 256, 512, 1024 };
var images = new Dictionary<int, BitmapSource>();
foreach (var size in icoSizes.Concat(pngSizes).Distinct()) images[size] = Render(size <= SmallUpTo ? smallShapes : shapes, size, PlaceFor(size));
foreach (var size in pngSizes)
{
    using var fs = File.Create(Path.Combine(outDir, $"Fyltrix-{size}.png"));
    var enc = new PngBitmapEncoder();
    enc.Frames.Add(BitmapFrame.Create(images[size]));
    enc.Save(fs);
}
WriteIco(Path.Combine(outDir, "Fyltrix.ico"), icoSizes.Select(s => images[s]).ToList());
Console.WriteLine("Wrote logo assets to " + outDir);
}

// src/Fyltrix/Assets of the repository this tool sits in (bin/Debug/… or bin/x64/Debug/…, so walk up rather than count)
static string RepoAssets()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "src", "Fyltrix", "Fyltrix.csproj"))) return Path.Combine(dir.FullName, "src", "Fyltrix", "Assets");
    throw new DirectoryNotFoundException("Run this from the Fyltrix repository, or pass the output folder.");
}

static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

static string Svg(List<Shape> shapes, Matrix place)
{
    var svg = new StringBuilder();
    svg.AppendLine("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\" width=\"256\" height=\"256\">");
    svg.AppendLine("  <title>Fyltrix</title>");
    foreach (var s in shapes)
    {
        var paint = s.Fill != null ? $"fill=\"{s.Fill}\"" : $"fill=\"none\" stroke=\"{s.Stroke}\" stroke-width=\"{F(s.StrokeWidth)}\" stroke-linecap=\"round\"";
        var move = s.OnGrid ? "" : $" transform=\"translate({F(place.OffsetX)} {F(place.OffsetY)}) scale({F(place.M11)})\"";
        svg.AppendLine($"  <path d=\"{s.Data}\" {paint}{move}/>");
    }
    svg.AppendLine("</svg>");
    return svg.ToString();
}

static Brush Paint(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

static BitmapSource Render(List<Shape> shapes, int size, Matrix place)
{
    var dv = new DrawingVisual();
    using (var dc = dv.RenderOpen())
    {
        dc.PushTransform(new ScaleTransform(size / 64.0, size / 64.0));
        foreach (var s in shapes)
        {
            dc.PushTransform(new MatrixTransform(s.OnGrid ? Matrix.Identity : place));
            var pen = s.Stroke == null ? null : new Pen(Paint(s.Stroke), s.StrokeWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(s.Fill == null ? null : Paint(s.Fill), pen, Geometry.Parse(s.Data));
            dc.Pop();
        }
        dc.Pop();
    }
    var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(dv);
    bmp.Freeze();
    return bmp;
}

// ICO: 256 px as PNG (Vista+), smaller sizes as 32-bit BMP for the widest compatibility (shell, WPF, WinForms tray).
static void WriteIco(string path, List<BitmapSource> frames)
{
    var blobs = frames.Select(f => f.PixelWidth >= 256 ? Png(f) : Dib(f)).ToList();
    using var fs = File.Create(path);
    using var w = new BinaryWriter(fs);
    w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)frames.Count);
    int offset = 6 + 16 * frames.Count;
    for (int i = 0; i < frames.Count; i++)
    {
        int s = frames[i].PixelWidth;
        w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
        w.Write((byte)0); w.Write((byte)0);
        w.Write((ushort)1); w.Write((ushort)32);
        w.Write(blobs[i].Length); w.Write(offset);
        offset += blobs[i].Length;
    }
    foreach (var b in blobs) w.Write(b);
}

static byte[] Png(BitmapSource f)
{
    var enc = new PngBitmapEncoder();
    enc.Frames.Add(BitmapFrame.Create(f));
    using var ms = new MemoryStream();
    enc.Save(ms);
    return ms.ToArray();
}

static byte[] Dib(BitmapSource f)
{
    int s = f.PixelWidth;
    var bgra = new FormatConvertedBitmap(f, PixelFormats.Bgra32, null, 0); // un-premultiplied, as ICO expects
    var pixels = new byte[s * s * 4];
    bgra.CopyPixels(pixels, s * 4, 0);
    using var ms = new MemoryStream();
    using var w = new BinaryWriter(ms);
    w.Write(40); w.Write(s); w.Write(s * 2); // height covers XOR + AND masks
    w.Write((ushort)1); w.Write((ushort)32); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
    for (int y = s - 1; y >= 0; y--) w.Write(pixels, y * s * 4, s * 4); // bottom-up rows
    int maskStride = ((s + 31) / 32) * 4;
    for (int y = s - 1; y >= 0; y--)
    {
        var row = new byte[maskStride];
        for (int x = 0; x < s; x++)
            if (pixels[(y * s + x) * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
        w.Write(row);
    }
    return ms.ToArray();
}

/// <param name="OnGrid">Drawn exactly on the grid (the square), not moved with the F.</param>
record Shape(string Data, string? Fill = null, string? Stroke = null, double StrokeWidth = 0, bool OnGrid = false);
