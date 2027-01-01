using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Details rows: image files show their thumbnail, PDFs and videos the icon of the program that opens them,
/// everything else (audio, text, folders…) its file-type icon. The opening-program lookup is simulated except in the
/// smoke test, so results don't depend on this machine's default apps.</summary>
[Collection("UI")]
public sealed class DetailsIconTests
{
    private static List<ThumbnailImage> Rows(FolderView view) =>
        VisualTree.FindDescendants<ThumbnailImage>(view.List).Where(t => t.ImageFilesOnly).ToList();
    private static ThumbnailImage Row(FolderView view, string name) => Rows(view).Single(t => t.Item?.Name == name);

    private static BitmapSource Solid(Color c, int size = 64)
    {
        var px = new byte[size * size * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = 255; }
        var b = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, px, size * 4); b.Freeze(); return b;
    }
    private static Color Centre(BitmapSource bmp)
    {
        var c = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0); var px = new byte[4];
        c.CopyPixels(new System.Windows.Int32Rect(c.PixelWidth / 2, c.PixelHeight / 2, 1, 1), px, 4, 0);
        return Color.FromRgb(px[2], px[1], px[0]);
    }
    private static BitmapSource Shown(ThumbnailImage row) => (BitmapSource)row.Children.OfType<Image>().Last().Source;

    private static void WithFolder(Action<TempDir, MainWindow, Dictionary<string, ImageSource>> test, Func<string, ImageSource?>? lookup = null)
    {
        using var t = new TempDir();
        Directory.CreateDirectory(t["files"]); MediaFixtures.Png(t["files/photo.png"], Solid(Colors.Red));
        t.File("files/report.pdf", "%PDF-1.4 not a real document"); t.File("files/clip.mp4", "x"); t.File("files/movie.mkv", "x");
        t.File("files/song.mp3", "x"); t.File("files/notes.txt", "text"); t.File("files/data.csv", "a,b");
        Directory.CreateDirectory(t["files/folder"]);
        var apps = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase)
        { [".pdf"] = Solid(Colors.Orange, 16), [".mp4"] = Solid(Colors.Purple, 16), [".mkv"] = Solid(Colors.Purple, 16) };
        Sta.Run(() =>
        {
            OpeningApp.IconForTest = lookup ?? (ext => apps.GetValueOrDefault(ext));
            var w = MainWindowUiTests.OpenWindow(t, t["files"], s => s.FolderIcons = FolderIconStyle.Windows);
            try
            {
                Assert.Equal(ViewMode.Details, w.View!.Mode);
                Sta.WaitUntil(() => Rows(w.View).Count == 8, "Details rows");
                test(t, w, apps);
            }
            finally { OpeningApp.IconForTest = null; w.Close(); }
        });
    }

    [Fact]
    public void Images_show_thumbnails_pdfs_and_videos_their_program_and_the_rest_their_file_type() => WithFolder((t, w, apps) =>
    {
        var view = w.View!;
        Sta.WaitUntil(() => Row(view, "photo.png").HasThumbnail, "image thumbnail", 20000);
        Assert.Equal(Colors.Red, Centre(Shown(Row(view, "photo.png"))));

        Assert.Same(apps[".pdf"], Row(view, "report.pdf").ShownIcon);
        Assert.Same(apps[".mp4"], Row(view, "clip.mp4").ShownIcon);
        Assert.Same(apps[".mkv"], Row(view, "movie.mkv").ShownIcon);
        foreach (var name in new[] { "song.mp3", "notes.txt", "data.csv", "folder" })
        {
            var row = Row(view, name);
            Assert.NotNull(row.ShownIcon);
            Assert.Same(row.Item!.Icon, row.ShownIcon); // the file-type icon (audio included: no program icon)
        }
        Assert.All(Rows(view).Where(r => r.Item!.Name != "photo.png"), r => Assert.False(r.HasThumbnail)); // no real thumbnails
        Sta.Render(w, "details-icons");

        // Thumbnail views are unchanged: PDFs and videos are not given the program icon there.
        w.SetView(96);
        Sta.WaitUntil(() => VisualTree.FindDescendants<ThumbnailImage>(view.List).Count(x => !x.ImageFilesOnly) == 8, "tiles");
        Assert.All(VisualTree.FindDescendants<ThumbnailImage>(view.List).Where(x => !x.ImageFilesOnly),
            x => Assert.False(ReferenceEquals(x.ShownIcon, apps[".pdf"]) || ReferenceEquals(x.ShownIcon, apps[".mp4"])));
        w.SetView(0);
    });

    [Fact]
    public void Without_a_known_program_pdfs_and_videos_keep_their_file_type_icon() => WithFolder((t, w, apps) =>
    {
        var view = w.View!;
        foreach (var name in new[] { "report.pdf", "clip.mp4", "movie.mkv" })
        {
            var row = Row(view, name);
            Assert.NotNull(row.ShownIcon); Assert.Same(row.Item!.Icon, row.ShownIcon);
        }
    }, lookup: _ => null);

    [Fact]
    public void A_changed_image_gets_a_new_thumbnail_and_a_late_icon_replaces_the_placeholder() => WithFolder((t, w, apps) =>
    {
        var view = w.View!;
        Sta.WaitUntil(() => Row(view, "photo.png").HasThumbnail, "first thumbnail", 20000);
        Assert.Equal(Colors.Red, Centre(Shown(Row(view, "photo.png"))));

        // rewritten in place by another program: the folder refreshes and the row shows the new picture, not the cached one
        MediaFixtures.Png(t["files/photo.png"], Solid(Colors.Lime));
        File.SetLastWriteTimeUtc(t["files/photo.png"], DateTime.UtcNow.AddMinutes(1));
        Sta.WaitUntil(() => Rows(view).SingleOrDefault(r => r.Item?.Name == "photo.png") is { HasThumbnail: true } r && Centre(Shown(r)) == Colors.Lime,
            "new thumbnail after the change", 20000);

        // an icon that arrives after the row is shown is displayed (no stale placeholder)
        var notes = Row(view, "notes.txt"); var late = Solid(Colors.Teal, 16);
        notes.Item!.Icon = late;
        Sta.WaitUntil(() => ReferenceEquals(notes.ShownIcon, late), "late icon shown");
    });

    [Fact]
    public void Recycled_rows_in_a_large_folder_always_match_their_own_file()
    {
        using var t = new TempDir();
        for (int i = 0; i < 400; i++)
            t.File($"many/{i:D3}.{(i % 3) switch { 0 => "pdf", 1 => "txt", _ => "mp4" }}", "x");
        var pdf = Solid(Colors.Orange, 16); var video = Solid(Colors.Purple, 16);
        Sta.Run(() =>
        {
            OpeningApp.IconForTest = ext => ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ? pdf : ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ? video : null;
            var w = MainWindowUiTests.OpenWindow(t, t["many"]);
            try
            {
                var view = w.View!;
                void Check()
                {
                    var rows = Rows(view).Where(r => r.IsVisible && r.Item != null).ToList();
                    Assert.NotEmpty(rows);
                    Assert.True(rows.Count < 200, $"{rows.Count} rows realized: virtualization lost");
                    foreach (var r in rows)
                    {
                        var expected = Path.GetExtension(r.Item!.Name) switch { ".pdf" => (ImageSource?)pdf, ".mp4" => video, _ => r.Item.Icon };
                        Assert.Same(expected, r.ShownIcon);
                    }
                }
                Check();
                var scroller = VisualTree.FindDescendants<ScrollViewer>(view.List).First();
                foreach (var offset in new[] { 4000.0, 1200, 9000, 0, 6000 })
                {
                    scroller.ScrollToVerticalOffset(offset); Sta.DoEvents(80); Check();
                }
            }
            finally { OpeningApp.IconForTest = null; w.Close(); }
        });
    }

    [Fact]
    public void The_real_lookup_answers_quickly_and_never_throws()
    {
        Sta.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var ext in new[] { ".pdf", ".mp4", ".mkv", ".zzz-no-such-type", "", "." })
                _ = OpeningApp.Icon(ext); // machine-dependent result: a program icon or null, never an exception
            Assert.Null(OpeningApp.Icon(".zzz-no-such-type"));
            Assert.True(sw.ElapsedMilliseconds < 5000, $"{sw.ElapsedMilliseconds} ms");
            var cached = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++) _ = OpeningApp.Icon(".pdf");
            Assert.True(cached.ElapsedMilliseconds < 200, $"cached lookups took {cached.ElapsedMilliseconds} ms");
        });
    }
}
