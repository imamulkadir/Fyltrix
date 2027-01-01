using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Fyltrix.UI;

/// <summary>
/// Tabs in the title bar, like Windows 11 File Explorer. The window keeps its native frame through WPF's WindowChrome, so
/// dragging, edge/corner resizing, Aero Snap, Win+arrows, Alt+Space, double-click to maximise and the system menu are all
/// Windows' own. On top of that: Snap Layouts on the maximise button (it answers WM_NCHITTEST with HTMAXBUTTON, as
/// Microsoft documents for apps that draw their own caption buttons) and an inset while maximised (a maximised window's
/// frame lies off-screen, and with the frame drawn as client area the content would be cut off at the edges).
/// </summary>
public sealed partial class MainWindow
{
    internal static double TitleBarHeight => Metrics.Now.TitleBarHeight;

    private readonly Border _frame = new();
    private readonly ScrollViewer _tabScroll = new();
    private Button _maxButton = null!, _overflowButton = null!;
    private Button _newTabButton = null!;
    private bool _maxHover, _maxPressed;
    private WindowChrome? _windowChrome;

    private static bool IsWindows11 => Environment.OSVersion.Version.Build >= 22000;

    private UIElement BuildTitleBar()
    {
        var bar = new Grid { Background = Theme.Brush("Strip") };
        Sized(() => bar.Height = TitleBarHeight);
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // tabs, then + right after the last tab, then the overflow list; whatever is left of the row is caption (drag area)
        _tabScroll.Content = _tabStrip;
        _tabScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
        _tabScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _tabScroll.Focusable = false;
        _tabScroll.PreviewMouseWheel += (_, e) => { _tabScroll.ScrollToHorizontalOffset(_tabScroll.HorizontalOffset - e.Delta / 3.0); e.Handled = true; };
        _tabStrip.Margin = new Thickness(Metrics.Now.TabCurve, 0, Metrics.Now.TabCurve, 0); // room for the curves of the first and last tab

        _newTabButton = Theme.SmallButton("", "", "New tab");
        ShowsKeys(() => _newTabButton.ToolTip = WithKeys("New tab", "New tab"));
        _newTabButton.Click += (_, _) => OpenNewTab();
        _newTabButton.VerticalAlignment = VerticalAlignment.Center;
        _newTabButton.Margin = new Thickness(0);
        AutomationProperties.SetName(_newTabButton, "New tab");

        _overflowButton = Theme.SmallButton("", "", "All tabs");
        _overflowButton.Click += (_, _) => ShowTabList();
        _overflowButton.VerticalAlignment = VerticalAlignment.Center;
        _overflowButton.Margin = new Thickness(2, 0, 0, 0);
        _overflowButton.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(_overflowButton, "All tabs");

        var tabs = new TabBarPanel { ReservedDragWidth = 48 };
        tabs.Children.Add(_tabScroll);
        tabs.Children.Add(_newTabButton);
        tabs.Children.Add(_overflowButton);
        // the tabs themselves are clickable too (AddTab), but not the strip around them: it moves and resizes the window
        WindowChrome.SetIsHitTestVisibleInChrome(_newTabButton, true);
        WindowChrome.SetIsHitTestVisibleInChrome(_overflowButton, true);
        tabs.SizeChanged += (_, e) => { if (e.WidthChanged) FitTabs(); };
        _tabBar = tabs;
        bar.Children.Add(tabs);

        // caption buttons (Windows 11 sizes: 46 × the bar height; glyphs from Segoe Fluent Icons / MDL2)
        var caption = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        Grid.SetColumn(caption, 1);
        var min = CaptionButton("", "Minimize", () => SystemCommands.MinimizeWindow(this));
        _maxButton = CaptionButton("", "Maximize", ToggleMaximize);
        var close = CaptionButton("", "Close", () => SystemCommands.CloseWindow(this), isClose: true);
        caption.Children.Add(min);
        caption.Children.Add(_maxButton);
        caption.Children.Add(close);
        bar.Children.Add(caption);

        StateChanged += (_, _) => UpdateWindowFrame();
        DpiChanged += (_, _) => UpdateWindowFrame();
        MouseMove += (_, _) => { if (_maxHover) SetMaxHover(false); }; // the pointer is in the client area, so not on the maximise button
        SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(Hwnd)?.AddHook(TitleBarHook);
            if (IsWindows11)
            {
                int round = 2; // DWMWCP_ROUND
                Core.Native.DwmSetWindowAttribute(Hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
            }
            UpdateWindowFrame();
        };
        return bar;
    }

    /// <summary>Applies the custom frame (called from the constructor, and again after the preview's full screen ends).</summary>
    private void ApplyWindowChrome()
    {
        _windowChrome ??= new WindowChrome
        {
            CaptionHeight = TitleBarHeight,
            ResizeBorderThickness = SystemParameters.WindowResizeBorderThickness,
            // a 1-pixel strip of DWM frame at the bottom keeps the system drop shadow (it is painted over by the status bar)
            GlassFrameThickness = new Thickness(0, 0, 0, 1),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
            NonClientFrameEdges = NonClientFrameEdges.None,
        };
        WindowChrome.SetWindowChrome(this, _windowChrome);
    }

    private void RemoveWindowChrome() => WindowChrome.SetWindowChrome(this, null);

    private Button CaptionButton(string glyph, string name, Action onClick, bool isClose = false)
    {
        var icon = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily(Theme.IconFont), FontSize = 10, Foreground = Theme.Brush("Fg1"),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var face = new Border { Background = Brushes.Transparent, Child = icon };
        var b = new Button
        {
            Content = face, Width = 46, Focusable = false, ToolTip = name,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) },
        };
        Sized(() => b.Height = TitleBarHeight);
        AutomationProperties.SetName(b, name);
        WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        var closeHover = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
        var closePressed = new SolidColorBrush(Color.FromRgb(0xB2, 0x27, 0x1A));
        void Paint()
        {
            bool over = b.IsMouseOver || (b == _maxButton && _maxHover);
            bool down = b.IsPressed || (b == _maxButton && _maxPressed);
            face.Background = down ? (isClose ? closePressed : Theme.Brush("Bg3")) : over ? (isClose ? closeHover : Theme.Brush("Hover")) : Brushes.Transparent;
            icon.Foreground = isClose && over ? Brushes.White : Theme.Brush(IsActive ? "Fg1" : "Fg3");
        }
        b.MouseEnter += (_, _) => Paint();
        b.MouseLeave += (_, _) => Paint();
        b.PreviewMouseLeftButtonDown += (_, _) => Paint();
        b.PreviewMouseLeftButtonUp += (_, _) => Paint();
        Activated += (_, _) => Paint();
        Deactivated += (_, _) => Paint();
        b.Tag = (Action)Paint;
        b.Click += (_, _) => onClick();
        return b;
    }

    private void RepaintMax() => (_maxButton.Tag as Action)?.Invoke();

    private void SetMaxHover(bool on)
    {
        if (_maxHover == on) return;
        _maxHover = on;
        if (!on) _maxPressed = false;
        RepaintMax();
    }

    internal Button MaxButton => _maxButton;
    internal Button OverflowButton => _overflowButton;
    internal Button NewTabButton => _newTabButton;
    internal void AddTabForTest(string path) => AddTab(path, activate: true);

    /// <summary>Tests: what maximise/restore does (the real one changes the window state on screen).</summary>
    internal Action? ToggleMaximizeForTest;

    private void ToggleMaximize()
    {
        if (ToggleMaximizeForTest != null) { ToggleMaximizeForTest(); return; }
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    /// <summary>Glyph and name of the maximise button, and the inset that keeps a maximised window's content on screen.</summary>
    private void UpdateWindowFrame()
    {
        bool max = WindowState == WindowState.Maximized && _fullScreen == null;
        _frame.Padding = max ? MaximizedInset() : new Thickness(0);
        // Windows 11 draws a thin border around the window itself; Windows 10 doesn't, so draw one while not maximised
        _frame.BorderThickness = !IsWindows11 && !max && _fullScreen == null ? new Thickness(1) : new Thickness(0);
        _frame.BorderBrush = Theme.Brush("Line");
        if (_maxButton == null) return;
        ((TextBlock)((Border)_maxButton.Content).Child).Text = max ? "" : "";
        var name = max ? "Restore" : "Maximize";
        _maxButton.ToolTip = name;
        AutomationProperties.SetName(_maxButton, name);
    }

    /// <summary>The part of a maximised window that lies outside the monitor: the sizing frame plus padding, at this window's DPI.</summary>
    internal Thickness MaximizedInset()
    {
        var hwnd = Hwnd;
        uint dpi = hwnd != IntPtr.Zero ? GetDpiForWindow(hwnd) : 0;
        if (dpi == 0) dpi = 96;
        double scale = dpi / 96.0;
        double x = (GetSystemMetricsForDpi(SM_CXSIZEFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi)) / scale;
        double y = (GetSystemMetricsForDpi(SM_CYSIZEFRAME, dpi) + GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi)) / scale;
        return new Thickness(x, y, x, y);
    }

    // ------------------------------------------------------------------ Snap Layouts on the maximise button

    private IntPtr TitleBarHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_NCHITTEST:
                if (IsTopRightCorner(lParam)) { handled = true; return (IntPtr)HTTOPRIGHT; }
                if (IsOverMaxButton(lParam)) { handled = true; return (IntPtr)HTMAXBUTTON; }
                break;
            case WM_NCMOUSEMOVE:
                SetMaxHover(wParam.ToInt32() == HTMAXBUTTON);
                if (_maxHover)
                {
                    var tme = new TRACKMOUSEEVENT { cbSize = Marshal.SizeOf<TRACKMOUSEEVENT>(), dwFlags = TME_LEAVE | TME_NONCLIENT, hwndTrack = hwnd };
                    TrackMouseEvent(ref tme);
                }
                break;
            case WM_NCMOUSELEAVE:
                SetMaxHover(false);
                break;
            case WM_NCLBUTTONDOWN:
            case WM_NCLBUTTONDBLCLK:
                EndRenames(RenameEnd.Leave);
                LeaveTextBoxes(null);
                if (wParam.ToInt32() == HTMAXBUTTON)
                {
                    // handled here, or DefWindowProc would draw and track a classic Windows 95-style button
                    _maxPressed = true;
                    RepaintMax();
                    handled = true;
                    return IntPtr.Zero;
                }
                break;
            case WM_NCLBUTTONUP:
                if (wParam.ToInt32() == HTMAXBUTTON)
                {
                    bool click = _maxPressed;
                    _maxPressed = false;
                    RepaintMax();
                    handled = true;
                    if (click) ToggleMaximize();
                    return IntPtr.Zero;
                }
                _maxPressed = false;
                break;
        }
        return IntPtr.Zero;
    }

    /// <summary>The Close button reaches into the corner, where the window must still be resizable (maximized, the corner closes).</summary>
    private bool IsTopRightCorner(IntPtr lParam)
    {
        if (WindowState != WindowState.Normal || _fullScreen != null || PresentationSource.FromVisual(_frame) == null) return false;
        int x = unchecked((short)(long)lParam), y = unchecked((short)((long)lParam >> 16));
        var corner = _frame.PointToScreen(new Point(_frame.ActualWidth, 0));
        double reach = 6 * System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        return x >= corner.X - reach && y < corner.Y + reach;
    }

    private bool IsOverMaxButton(IntPtr lParam)
    {
        if (_maxButton == null || !_maxButton.IsVisible || _fullScreen != null || PresentationSource.FromVisual(_maxButton) == null) return false;
        int x = unchecked((short)(long)lParam), y = unchecked((short)((long)lParam >> 16));
        var topLeft = _maxButton.PointToScreen(new Point(0, 0));
        var bottomRight = _maxButton.PointToScreen(new Point(_maxButton.ActualWidth, _maxButton.ActualHeight));
        return x >= topLeft.X && x < bottomRight.X && y >= topLeft.Y && y < bottomRight.Y;
    }

    // ------------------------------------------------------------------ tab overflow

    private TabBarPanel? _tabBar;

    /// <summary>Tabs share the width: full size while there is room, then narrower together. Only when they would get too
    /// narrow to read do they scroll, and the list of all tabs appears.</summary>
    private void FitTabs()
    {
        if (_tabBar is not { ActualWidth: > 0 } bar || _tabs.Count == 0) return;
        double plus = _newTabButton.ActualWidth + _newTabButton.Margin.Left + _newTabButton.Margin.Right;
        double pinned = 0;
        foreach (var t in _tabs.Where(t => t.Pinned)) pinned += t.Header.Width = PinnedWidth(t);
        double each = Math.Floor((bar.ActualWidth - bar.ReservedDragWidth - plus - 2 * Metrics.Now.TabCurve - pinned) / Math.Max(1, _tabs.Count(t => !t.Pinned)));
        double width = Math.Clamp(each, Metrics.Now.TabMinWidth, Metrics.Now.TabWidth);
        foreach (var t in _tabs) { if (!t.Pinned) t.Header.Width = width; ShowTabClose(t); }
        // decided here, not from the scroll extent: the button itself takes room, so it would keep itself visible
        _overflowButton.Visibility = each < Metrics.Now.TabMinWidth ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>As in File Explorer: the active tab has the colour of the address row and runs into it; the others are only their
    /// names on the darker strip, with a line between two of them, and a box under the pointer.</summary>
    private void PaintTabs()
    {
        for (int i = 0; i < _tabs.Count; i++)
        {
            var t = _tabs[i];
            bool on = t == _active, over = t.Header.IsMouseOver;
            System.Windows.Automation.AutomationProperties.SetItemStatus(t.Header, (on ? "selected" : "") + (t.Pinned ? " pinned" : ""));
            t.Header.Background = on ? Theme.Brush("Bg1") : Brushes.Transparent;
            t.Plate.Visibility = !on && over ? Visibility.Visible : Visibility.Hidden;
            foreach (var curve in t.Curves) curve.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            Panel.SetZIndex(t.Header, _pressedTab is { Moving: true } pressed && pressed.Tab == t ? 2 : on ? 1 : 0); // the curves lie over the neighbours
            t.Title.Foreground = Theme.Brush(on ? "Fg1" : "Fg2");
            var next = i + 1 < _tabs.Count ? _tabs[i + 1] : null;
            t.Divider.Visibility = on || over || next == _active || next?.Header.IsMouseOver == true ? Visibility.Hidden : Visibility.Visible;
            ShowTabClose(t);
        }
    }

    /// <summary>One of the two outward curves at the foot of the active tab.</summary>
    private static System.Windows.Shapes.Path TabCurve(bool left)
    {
        double r = Metrics.Now.TabCurve;
        var figure = new PathFigure { StartPoint = new Point(left ? r : 0, 0), IsClosed = true };
        figure.Segments.Add(new LineSegment(new Point(left ? r : 0, r), false));
        figure.Segments.Add(new LineSegment(new Point(left ? 0 : r, r), false));
        figure.Segments.Add(new ArcSegment(new Point(left ? r : 0, 0), new Size(r, r), 0, false, left ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, false));
        var shape = new PathGeometry(new[] { figure });
        shape.Freeze();
        return new System.Windows.Shapes.Path
        {
            Data = shape, Fill = Theme.Brush("Bg1"), Width = r, Height = r, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right, Margin = left ? new Thickness(-r, 0, 0, 0) : new Thickness(0, 0, -r, 0),
        };
    }

    /// <summary>Below this width the name needs the room: only the active tab and the one under the pointer show their close button.</summary>
    private const double TabCloseAlways = 130;
    private void ShowTabClose(Tab tab) =>
        tab.Close.Visibility = !tab.Pinned && (tab.Header.Width >= TabCloseAlways || tab == _active || tab.Header.IsMouseOver) ? Visibility.Visible : Visibility.Collapsed;

    private void ShowTabList()
    {
        var menu = new ContextMenu { PlacementTarget = _overflowButton, Placement = PlacementMode.Bottom };
        foreach (var t in _tabs)
        {
            var tab = t;
            var mi = Theme.MenuItem(tab.Caption, tab == _active ? "" : null, () => ActivateTab(tab));
            mi.ToolTip = tab.Header.ToolTip;
            menu.Items.Add(mi);
        }
        menu.IsOpen = true;
    }

    /// <summary>Tabs, then the + and overflow buttons right after them. The tabs get what is left of the row (minus a strip kept free for
    /// dragging the window) and scroll when they don't fit, so + is always visible next to the last tab.</summary>
    private sealed class TabBarPanel : Panel
    {
        public double ReservedDragWidth { get; set; }

        protected override Size MeasureOverride(Size available)
        {
            double fixedWidth = 0, height = 0;
            for (int i = 1; i < InternalChildren.Count; i++)
            {
                InternalChildren[i].Measure(new Size(double.PositiveInfinity, available.Height));
                fixedWidth += InternalChildren[i].DesiredSize.Width;
                height = Math.Max(height, InternalChildren[i].DesiredSize.Height);
            }
            double room = double.IsInfinity(available.Width) ? double.PositiveInfinity : Math.Max(0, available.Width - fixedWidth - ReservedDragWidth);
            if (InternalChildren.Count > 0)
            {
                InternalChildren[0].Measure(new Size(room, available.Height));
                height = Math.Max(height, InternalChildren[0].DesiredSize.Height);
            }
            double width = InternalChildren.Cast<UIElement>().Sum(c => c.DesiredSize.Width);
            return new Size(double.IsInfinity(available.Width) ? width : Math.Min(width, available.Width), double.IsInfinity(available.Height) ? height : available.Height);
        }

        protected override Size ArrangeOverride(Size final)
        {
            double x = 0;
            foreach (UIElement c in InternalChildren)
            {
                double w = c.DesiredSize.Width;
                c.Arrange(new Rect(x, 0, w, final.Height));
                x += w;
            }
            return final;
        }
    }

    // ------------------------------------------------------------------ Win32

    private const int WM_NCHITTEST = 0x0084, WM_NCMOUSEMOVE = 0x00A0, WM_NCLBUTTONDOWN = 0x00A1, WM_NCLBUTTONUP = 0x00A2, WM_NCLBUTTONDBLCLK = 0x00A3,
        WM_NCMOUSELEAVE = 0x02A2, HTMAXBUTTON = 9, HTTOPRIGHT = 14, TME_LEAVE = 0x2, TME_NONCLIENT = 0x10,
        SM_CXSIZEFRAME = 32, SM_CYSIZEFRAME = 33, SM_CXPADDEDBORDER = 92;

    [StructLayout(LayoutKind.Sequential)]
    private struct TRACKMOUSEEVENT { public int cbSize; public uint dwFlags; public IntPtr hwndTrack; public uint dwHoverTime; }

    [DllImport("user32.dll")] private static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT e);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
