using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>What is seen of a tab's new window while the tab is dragged, and until that window, another process, is there: a picture of
/// it, at the place where it will be. The mouse goes through it.</summary>
internal sealed class StandInWindow : Window
{
    private double _width, _height;
    private readonly TextBlock _glyph = Theme.Icon("", 13, LocationIcons.Brush);
    private readonly TextBlock _caption = new() { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 };
    private readonly Border _tab = new() { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 0, 0) };
    private readonly Border _row = new();
    private readonly System.Windows.Shapes.Rectangle _rest = new();

    /// <summary>Making a window takes a tenth of a second and more, so it is made once, ahead of time, and only shown when it is needed.</summary>
    internal StandInWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = ShowActivated = Focusable = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = ProductBranding.Name;
        var name = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 12, 0), Children = { _glyph, _caption } };
        _tab.Child = name;
        _row.Child = _tab;
        DockPanel.SetDock(_row, Dock.Top);
        Content = new DockPanel { Children = { _row, _rest } };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, GetWindowLongPtr(hwnd, GWL_EXSTYLE) | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
            int round = 2;
            Native.DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        };
    }

    /// <param name="now">The content of the window the tab is in; it shows the tab's folder.</param>
    internal void Picture(FrameworkElement now, string glyph, string caption, double width, double height)
    {
        (_width, _height) = (width, height);
        double title = Metrics.Now.TitleBarHeight;
        Background = Theme.Brush("Bg0");
        (_glyph.Text, _caption.Text, _caption.Foreground) = (glyph, caption, Theme.Brush("Fg1"));
        (_tab.Width, _tab.Background, _tab.CornerRadius) = (Metrics.Now.TabWidth, Theme.Brush("Bg1"), new CornerRadius(Metrics.Now.TabCurve, Metrics.Now.TabCurve, 0, 0));
        (_row.Height, _row.Background) = (title, Theme.Brush("Strip"));
        // below the tabs, the two windows look the same; a maximised one is wider, and is shown as far as it fits
        _rest.Fill = new VisualBrush(now)
        {
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, title, Math.Max(1, Math.Min(width, now.ActualWidth)), Math.Max(1, Math.Min(height, now.ActualHeight) - title)),
            Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top,
        };
        See(235); // while it is dragged, a little of what is below shows
    }

    /// <summary>To where the window would be if the tab was let go here.</summary>
    internal void MoveTo(int x, int y)
    {
        if (WindowPlacement.OffscreenForTest) return;
        WindowPlacement.Place(this, WindowPlacement.UnderPoint(x, y, _width, _height));
        if (!IsVisible) Show();
    }

    /// <summary>The tab was let go: from now on it looks like the window it stands for.</summary>
    internal void Settle() => See(255);

    private void See(byte alpha) { if (new WindowInteropHelper(this).Handle is var hwnd && hwnd != IntPtr.Zero) SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA); }

    /// <summary>Ready for the next tab: showing a window again would take a tenth of a second, so it waits unseen outside the screen. It
    /// doesn't hold on to the picture, which would be drawn again and again.</summary>
    internal void PutAway()
    {
        _rest.Fill = null;
        if (!IsVisible) return;
        See(0);
        Park();
    }

    /// <summary>Ahead of time: from then on it only has to be moved.</summary>
    /// <param name="width">As large as it will probably be.</param>
    internal void WarmUp(double width, double height)
    {
        if (WindowPlacement.OffscreenForTest) return;
        (_width, _height) = (width, height);
        Park();
        Show();
        See(0);
    }

    private void Park()
    {
        double scale = WindowPlacement.ScaleOf(new WindowInteropHelper(this).EnsureHandle());
        WindowPlacement.Place(this, new WindowPlacement.RECT { Left = -32000, Top = -32000, Right = -32000 + (int)(_width * scale), Bottom = -32000 + (int)(_height * scale) });
    }

    private const int GWL_EXSTYLE = -20, LWA_ALPHA = 2;
    private const nint WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOOLWINDOW = 0x80;
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtr(nint window, int index);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
}
