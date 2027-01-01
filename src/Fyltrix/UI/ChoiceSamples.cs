using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.UI;

/// <summary>The small pictures on the cards in Settings. They are drawn with the palettes of <see cref="Theme"/> and the sizes of
/// <see cref="Metrics"/>, never with numbers of their own for what they show, so they can't differ from the window.</summary>
internal static class ChoiceSamples
{
    private static readonly Dictionary<string, SolidColorBrush> Brushes = new();
    /// <summary>A colour of any palette. Not one of <see cref="Theme.Brush"/>'s brushes: those are repainted when the theme changes.</summary>
    private static SolidColorBrush Paint(string hex)
    {
        if (Brushes.TryGetValue(hex, out var b)) return b;
        b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return Brushes[hex] = b;
    }

    private static IReadOnlyDictionary<string, string> Now => Theme.Colors;
    private static readonly string[] FileNames = { "Design", "Invoices", "Budget 2027.xlsx", "Harbour.jpg", "Notes.md" };
    private const int SelectedFile = 2;

    private static Border Box(string? fill, UIElement? child = null, double radius = 0, string? line = null, Thickness padding = default, Thickness margin = default) => new()
    {
        Background = fill == null ? null : Paint(fill), Child = child, CornerRadius = new CornerRadius(radius), Padding = padding, Margin = margin,
        BorderBrush = line == null ? null : Paint(line), BorderThickness = new Thickness(line == null ? 0 : 1),
    };

    private static Border Bar(string fill, double width, double height = 4) =>
        new() { Background = Paint(fill), Width = width, Height = height, CornerRadius = new CornerRadius(height / 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };

    private static TextBlock Text(string text, string colour, double size) =>
        new() { Text = text, Foreground = Paint(colour), FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    private static TextBlock Glyph(string glyph, string colour, double size) =>
        new() { Text = glyph, Foreground = Paint(colour), FontFamily = new FontFamily(Theme.IconFont), FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    private static StackPanel Row(double gap, params UIElement[] parts)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var part in parts)
        {
            if (row.Children.Count > 0) ((FrameworkElement)part).Margin = new Thickness(gap, 0, 0, 0);
            row.Children.Add(part);
        }
        return row;
    }

    private static StackPanel Column(params UIElement[] parts)
    {
        var column = new StackPanel();
        foreach (var part in parts) column.Children.Add(part);
        return column;
    }

    /// <summary>The frame of every sample: rounded, with what doesn't fit cut off.</summary>
    private static UIElement Frame(UIElement content, double height, string fill)
    {
        var inside = new Grid { Height = height, Children = { content } };
        inside.SizeChanged += (_, e) => inside.Clip = new RectangleGeometry(new Rect(e.NewSize), 5, 5);
        return Box(fill, inside, 6, Now["Line"]);
    }

    // ------------------------------------------------------------------ theme

    internal static UIElement ForTheme(ThemeMode mode)
    {
        UIElement content;
        if (mode == ThemeMode.System)
        {
            var halves = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
            halves.Children.Add(MiniWindow(false));
            var light = MiniWindow(true);
            Grid.SetColumn(light, 1);
            halves.Children.Add(light);
            content = halves;
        }
        else content = MiniWindow(mode == ThemeMode.Light);
        return Frame(content, 104, Now["Bg1"]);
    }

    private static UIElement MiniWindow(bool light)
    {
        var p = Theme.Palette(light, Theme.Colour);
        UIElement File(double width, bool selected) => Box(selected ? p["Sel"] : null,
            Row(5, new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(2), Background = Paint(p["IconGold"]) }, Bar(p[selected ? "Fg1" : "Fg2"], width)), 3, null, new Thickness(5, 3, 5, 3));
        var dock = new DockPanel { Background = Paint(p["Bg0"]) };
        void Top(UIElement e) { DockPanel.SetDock(e, Dock.Top); dock.Children.Add(e); }
        var tab = Box(p["Bg0"], Bar(p["Accent"], 30, 3), 0, null, new Thickness(6, 4, 12, 4));
        tab.CornerRadius = new CornerRadius(4, 4, 0, 0);
        tab.HorizontalAlignment = HorizontalAlignment.Left;
        Top(Box(p["Strip"], tab, 0, null, new Thickness(5, 4, 5, 0)));
        Top(Box(p["Bg3"], Bar(p["Fg3"], 44), 4, null, new Thickness(6, 4, 6, 4), new Thickness(6, 5, 6, 4)));
        dock.Children.Add(Box(p["Bg1"], Column(File(34, false), File(42, true), File(26, false)), 5, p["Line"], new Thickness(3), new Thickness(6, 0, 6, 6)));
        return dock;
    }

    // ------------------------------------------------------------------ colour: a tab, a selected row and a button

    internal static UIElement ForColour(ThemeColour colour)
    {
        var p = Theme.Palette(Theme.IsLight, colour);
        var tab = Box(p["Bg1"], Row(6, Glyph(LocationIcons.Folder, p["Accent"], 12), Text("Tab", p["Fg1"], Metrics.Now.TextSmall)), 0, null, new Thickness(10, 5, 12, 5));
        tab.CornerRadius = new CornerRadius(6, 6, 0, 0);
        tab.HorizontalAlignment = HorizontalAlignment.Left;
        var button = Box(null, Text("Button", p["Accent"], Metrics.Now.TextSmall), 5, p["Accent"], new Thickness(9, 4, 9, 4), new Thickness(8, 0, 0, 0));
        DockPanel.SetDock(button, Dock.Right);
        var body = Box(p["Bg1"], new DockPanel { Children = { button, Box(p["Sel"], Text("Selected", p["Fg1"], Metrics.Now.TextSmall), 5, null, new Thickness(8, 4, 8, 4)) } }, 0, null, new Thickness(8));
        body.CornerRadius = new CornerRadius(0, 6, 6, 6);
        return Frame(new StackPanel { Margin = new Thickness(8, 7, 8, 0), Children = { tab, body } }, 92, p["Strip"]);
    }

    // ------------------------------------------------------------------ sizes: tab, address and rows as high as in the window

    internal static UIElement ForDensity(Density density)
    {
        var (p, m) = (Now, Metrics.For(density, Metrics.Now.TextSize));
        var tab = Box(p["Bg0"], Row(6, Glyph(LocationIcons.Folder, p["Accent"], m.IconSize), Text("Work", p["Fg1"], m.TextBody)), 0, null, new Thickness(12, 0, 16, 0), new Thickness(8, 6, 0, 0));
        tab.CornerRadius = new CornerRadius(m.TabCurve, m.TabCurve, 0, 0);
        tab.HorizontalAlignment = HorizontalAlignment.Left;
        var strip = Box(p["Strip"], tab);
        strip.Height = m.TitleBarHeight;
        var address = Box(p["Bg1"], Text("This PC  \u203A  Work", p["Fg2"], m.TextBody), m.RadiusField.TopLeft, p["Line"], new Thickness(10, 0, 10, 0), new Thickness(8, 6, 8, 6));
        address.Height = m.FieldHeight;
        return Frame(Column(strip, address, Files(p, m, 4)), 190, p["Bg0"]);
    }

    private static UIElement Files(IReadOnlyDictionary<string, string> p, Metrics m, int count)
    {
        var rows = new StackPanel();
        for (int i = 0; i < count; i++)
        {
            var row = Box(i == SelectedFile ? p["Sel"] : null, Row(8, FileIcon(i, p, 16), Text(FileNames[i], p["Fg1"], m.TextBody)), m.ControlRadius, null, new Thickness(9, 0, 9, 0));
            row.Height = m.FileRowHeight;
            rows.Children.Add(row);
        }
        return Box(p["Bg1"], rows, m.RadiusPanel.TopLeft, p["Line"], new Thickness(4), new Thickness(8, 0, 8, 0));
    }

    private static TextBlock FileIcon(int file, IReadOnlyDictionary<string, string> p, double size) => file switch
    {
        0 or 1 => Glyph("\uE8D5", p["IconGold"], size), // a filled folder
        3 => Glyph("\uE91B", p["IconPurple"], size),
        _ => Glyph("\uE8A5", p["IconSlate"], size),
    };

    // ------------------------------------------------------------------ text size

    internal static UIElement ForText(TextSize size)
    {
        var (p, m) = (Now, Metrics.For(Metrics.Now.Density, size));
        return Frame(new StackPanel { Margin = new Thickness(11, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center,
            Children = { Text(FileNames[SelectedFile], p["Fg1"], m.TextBody), Text("Today, 48 KB", p["Fg2"], m.TextSmall) } }, 58, p["Bg1"]);
    }

    // ------------------------------------------------------------------ sidebar

    /// <summary>Two drives as the sidebar draws them, one of them nearly full.</summary>
    internal static UIElement ForDrives(DriveLook look)
    {
        const long GB = 1L << 30;
        var rows = new StackPanel { Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var (name, free, total) in new[] { ("System (C:)", 96L, 237L), ("Data (D:)", 31L, 465L) })
        {
            var drive = new FileItem(name, true, -1, DateTime.MinValue, false, name) { IsDrive = true, DriveFree = free * GB, DriveTotal = total * GB };
            var icon = Theme.Icon(LocationIcons.Drive, Metrics.Now.IconSize, "Fg2"); icon.Width = Metrics.Now.IconColumn; icon.TextAlignment = TextAlignment.Center;
            var made = DriveLooks.Make(look, icon, name, drive);
            rows.Children.Add(new Border { Padding = made.FillsRow ? new Thickness(0) : Metrics.Now.RowPadding, Margin = new Thickness(0, made.FillsRow ? 1.5 : 0, 0, made.FillsRow ? 1.5 : 0), Child = made.Content });
        }
        return Frame(rows, 150, Now["Bg1"]);
    }

    /// <summary>Folders as the file list shows them.</summary>
    internal static UIElement ForFolderIcons(FolderIconStyle style)
    {
        var rows = new StackPanel { Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var name in new[] { "Work", "Pictures", "Music", "New folder" })
        {
            var source = style == FolderIconStyle.Windows ? ShellInfo.Icon("folder", true, assumeType: true) : FolderIcons.Draw(style, FolderIcons.ByName(name), Theme.IsLight);
            rows.Children.Add(new Border { Height = Metrics.Now.FileRowHeight - 2, Child = Row(8, new Image { Source = source, Width = 17, Height = 17, VerticalAlignment = VerticalAlignment.Center }, Text(name, Now["Fg1"], Metrics.Now.TextBody)) });
        }
        return Frame(rows, 4 * Metrics.Now.FileRowHeight + 12, Now["Bg1"]);
    }

    /// <summary>The first places of this PC's own Quick access, with the icons of the style.</summary>
    internal static UIElement ForSidebarIcons(SidebarIconStyle style)
    {
        var (p, m) = (Now, Metrics.Now);
        var rows = new StackPanel { Margin = new Thickness(4) };
        foreach (var place in LocationIcons.QuickAccess().Take(5))
        {
            FrameworkElement icon = style == SidebarIconStyle.Windows && SidebarIcons.TryGetWindows(place.Path, out var image) && image != null
                ? new Image { Source = image, Width = 16, Height = 16 }
                : Glyph(place.Glyph, p[style == SidebarIconStyle.ThemeColour ? place.Brush : SidebarIcons.Colour(place.Glyph, place.Brush)], m.IconSize);
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            rows.Children.Add(new Border { Padding = m.RowPadding, Child = Row(m.IconGap, new Grid { Width = m.IconColumn, Children = { icon } }, Text(place.Name, p["Fg1"], m.TextBody)) });
        }
        return Frame(rows, 142, p["Bg1"]);
    }

    internal static UIElement ForSidebarWidth(bool collapsed)
    {
        var p = Now;
        var rows = new StackPanel { Margin = new Thickness(collapsed ? 7 : 8, 8, 8, 8) };
        foreach (var length in new[] { 34.0, 26, 38, 30, 22 })
        {
            var icon = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(2), Background = Paint(p["Accent"]), HorizontalAlignment = HorizontalAlignment.Left };
            var row = collapsed ? new Border { Child = icon } : new Border { Child = Row(6, icon, Bar(p["Fg2"], length)) };
            row.Margin = new Thickness(0, 0, 0, 8);
            rows.Children.Add(row);
        }
        var side = Box(p[collapsed ? "Bg0" : "Bg1"], rows, 5, p[collapsed ? "Bg0" : "Line"]);
        side.Width = collapsed ? 24 : 74;
        DockPanel.SetDock(side, Dock.Left);
        return Frame(new DockPanel { Margin = new Thickness(6), Children = { side, Box(p["Bg1"], null, 5, p["Line"], default, new Thickness(6, 0, 0, 0)) } }, 104, p["Bg0"]);
    }

    // ------------------------------------------------------------------ views

    /// <param name="tile">The picture's size in the thumbnail view; 0 for Details. Shown smaller, all by the same factor.</param>
    internal static UIElement ForView(int tile)
    {
        var p = Now;
        if (tile == 0)
        {
            var rows = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
            for (int i = 0; i < 4; i++) rows.Children.Add(new Border { Padding = new Thickness(0, 4, 0, 4), Child = Row(7, FileIcon(i, p, 11), Bar(p["Fg2"], new[] { 34.0, 42, 56, 46 }[i])) });
            return Frame(rows, 112, p["Bg1"]);
        }
        double size = Math.Max(14, tile * 0.34);
        var icon = FileIcon(0, p, size);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        return Frame(icon, 112, p["Bg1"]);
    }
}
