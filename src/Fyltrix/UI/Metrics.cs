using System.Windows;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The sizes the main window is built from: spacing, corner radii, text sizes and bar heights. Colours are in
/// <see cref="Theme"/>. A value belongs here when more than one place must agree on it, or when a density setting will
/// change it; everything reads <see cref="Now"/>.</summary>
internal sealed record Metrics
{
    public static Metrics Now { get; private set; } = For(ApplicationDefaults.Density, TextSize.Normal);

    /// <summary>Chooses the density and the text size (before <see cref="Theme.Apply"/>, whose styles read them).</summary>
    public static void Use(Density density, TextSize text = TextSize.Normal) => Now = For(density, text);

    /// <summary>The sizes of any density and text size, for the samples in Settings.</summary>
    public static Metrics For(Density density, TextSize text)
    {
        var m = Of(density) with { Density = density, TextSize = text };
        return text switch
        {
            TextSize.Small => m with { TextBody = 12, TextSmall = 11.5, TextCaption = 10.5 },
            TextSize.Large => m with { TextBody = 15, TextSmall = 14, TextCaption = 13 },
            _ => m,
        };
    }

    public Density Density { get; private init; }
    public TextSize TextSize { get; private init; }
    /// <summary>A size meant for normal text, at the chosen text size.</summary>
    public double Scaled(double size) => TextSize == TextSize.Normal ? size : Math.Round(size * TextBody / 13 * 2) / 2;

    private static Metrics Of(Density density) => density switch
    {
        Density.Compact => new()
        {
            TitleBarHeight = 36, FieldHeight = 30, ToolbarButtonHeight = 28, StatusBarHeight = 26, FileRowHeight = 26,
            RowPadding = new(8, 3.5, 8, 3.5), RailRowHeight = 28,
        },
        Density.Large => new()
        {
            TitleBarHeight = 44, FieldHeight = 38, ToolbarButtonHeight = 36, StatusBarHeight = 34, FileRowHeight = 42,
            RowPadding = new(8, 8.5, 8, 8.5), RailRowHeight = 38,
        },
        _ => new(),
    };

    // ---- text ----
    public double TextBody { get; init; } = 13;
    public double TextSmall { get; init; } = 12;
    public double TextCaption { get; init; } = 11;

    // ---- corners ----
    /// <summary>Buttons, rows, inputs.</summary>
    public double ControlRadius { get; init; } = 6;
    public CornerRadius RadiusControl => new(ControlRadius);
    /// <summary>Tabs, the address and the search box.</summary>
    public CornerRadius RadiusField { get; init; } = new(8);
    /// <summary>The sidebar and the file panel.</summary>
    public CornerRadius RadiusPanel { get; init; } = new(10);

    // ---- bars ----
    public double TitleBarHeight { get; init; } = 40;
    public double TabWidth { get; init; } = 200;
    /// <summary>Tabs shrink to this before they scroll: the icon, a readable part of the name, and the close button.</summary>
    public double TabMinWidth { get; init; } = 96;
    /// <summary>The active tab's top corners, and the curves that join it to the row below.</summary>
    public double TabCurve { get; init; } = 8;
    /// <summary>The address and the search box.</summary>
    public double FieldHeight { get; init; } = 34;
    public double StatusBarHeight { get; init; } = 30;
    public double ToolbarButtonHeight { get; init; } = 32;
    public double ToolbarButtonWidth { get; init; } = 34;
    /// <summary>Between the window edge and what is on a bar.</summary>
    public double BarInset { get; init; } = 10;
    /// <summary>Text on the status bar starts here.</summary>
    public double StatusInset { get; init; } = 18;

    // ---- panes ----
    public double SplitterWidth { get; init; } = 8;
    public double FileRowHeight { get; init; } = 34;
    /// <summary>The Name column to start with (the owner's choice); the user can drag it.</summary>
    public double NameColumnWidth { get; init; } = 300;
    public double FileListMinWidth { get; init; } = 260;
    public double SidebarMinWidth { get; init; } = 120;
    public Thickness SidebarPadding { get; init; } = new(5, 0, 5, 6);

    // ---- sidebar rows ----
    public Thickness RowPadding { get; init; } = new(8, 5.5, 8, 5.5);
    public double IconSize { get; init; } = 14;
    /// <summary>The width reserved for a row's icon, so labels line up whatever the glyph.</summary>
    public double IconColumn { get; init; } = 20;
    public double IconGap { get; init; } = 6;
    public double UsageBarHeight { get; init; } = 4;

    // ---- collapsed sidebar ----
    public double RailWidth { get; init; } = 48;
    public double RailRowWidth { get; init; } = 36;
    public double RailRowHeight { get; init; } = 32;
    public double RailIconSize { get; init; } = 16;
    public Duration SidebarMoveTime { get; init; } = new(TimeSpan.FromMilliseconds(180));
}
