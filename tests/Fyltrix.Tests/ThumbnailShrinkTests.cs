using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Fyltrix.Core.Media;

namespace Fyltrix.Tests;

/// <summary>Small pictures are made on threads of their own, while windows draw.</summary>
public class ThumbnailShrinkTests
{
    private static BitmapSource Picture(PixelFormat format, BitmapPalette? palette = null)
    {
        const int w = 200, h = 120; int stride = (w * format.BitsPerPixel + 31) / 32 * 4;
        var pixels = new byte[stride * h]; new Random(7).NextBytes(pixels);
        var b = BitmapSource.Create(w, h, 96, 96, format, palette, pixels, stride); b.Freeze();
        return b;
    }

    /// <summary>A thread that takes part in WPF's drawing can wait for a window that waits for the same picture: Fyltrix stood still.</summary>
    [Fact]
    public void Making_a_picture_smaller_keeps_away_from_the_drawing_of_windows()
    {
        object? Drawing(Action work)
        {
            object? found = null; Exception? error = null;
            var thread = new Thread(() =>
            {
                try { work(); found = typeof(Dispatcher).GetProperty("Reserved0", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Dispatcher.CurrentDispatcher); }
                catch (Exception ex) { error = ex; }
            });
            thread.Start(); Assert.True(thread.Join(20000)); Assert.Null(error);
            return found;
        }
        var source = Picture(PixelFormats.Bgra32);
        Assert.NotNull(Drawing(() => _ = new WriteableBitmap(source))); // this is what is looked for
        Assert.Null(Drawing(() => ThumbnailService.Shrink(source, 48)));
    }

    [Fact]
    public void The_smaller_picture_has_the_same_pixels_as_before()
    {
        foreach (var source in new[] { Picture(PixelFormats.Bgra32), Picture(PixelFormats.Pbgra32), Picture(PixelFormats.Bgr32), Picture(PixelFormats.Bgr24), Picture(PixelFormats.Gray8), Picture(PixelFormats.Indexed8, BitmapPalettes.Halftone256) })
        {
            var small = ThumbnailService.Shrink(source, 48);
            var scaled = new TransformedBitmap(source, new ScaleTransform(48 / 200.0, 48 / 200.0));
            Assert.True(small.IsFrozen);
            Assert.Equal((scaled.PixelWidth, scaled.PixelHeight, scaled.Format), (small.PixelWidth, small.PixelHeight, small.Format));
            int stride = scaled.PixelWidth * 4; byte[] a = new byte[stride * scaled.PixelHeight], b = new byte[a.Length];
            new WriteableBitmap(scaled).CopyPixels(a, stride, 0); small.CopyPixels(b, stride, 0);
            Assert.Equal(a, b);
        }
        var fits = Picture(PixelFormats.Bgra32);
        Assert.Same(fits, ThumbnailService.Shrink(fits, 256));
    }
}
