using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>A drive in the sidebar, in the look chosen under Settings > Appearance. The cards there use the same, so they show what one gets.</summary>
internal static class DriveLooks
{
    internal static readonly (DriveLook Look, string Name)[] All =
    {
        (DriveLook.Details, "Details"), (DriveLook.Simple, "Simple"), (DriveLook.FilledRow, "Filled row"), (DriveLook.Card, "Cards"), (DriveLook.Ring, "Ring"), (DriveLook.LargeRing, "Large ring"),
    };

    /// <summary>What is in the row. <paramref name="Show"/> puts in the drive's figures: new ones, or other colours when the row is marked.</summary>
    internal sealed record Row(FrameworkElement Content, TextBlock Usage, Action<FileItem, bool> Show, bool FillsRow);

    internal static Row Make(DriveLook look, FrameworkElement icon, string name, FileItem drive)
    {
        var m = Metrics.Now;
        icon.VerticalAlignment = VerticalAlignment.Center;
        if (icon is TextBlock) icon.RenderTransform = Lower(.7); // the font draws a drive that much above the middle of the text
        var title = new TextBlock { Text = name, Foreground = Theme.Brush("Fg1"), Margin = new Thickness(m.IconGap, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var usage = new TextBlock { FontSize = m.TextCaption, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ProgressBar? bar = null;
        DockPanel Line(params FrameworkElement[] parts) { var line = new DockPanel { LastChildFill = true }; foreach (var part in parts) line.Children.Add(part); return line; }
        FrameworkElement AtTheEnd(FrameworkElement part) { DockPanel.SetDock(part, Dock.Right); part.Margin = new Thickness(8, 0, 0, 0); return part; }
        string Free(FileItem d) => FileOps.FormatSize(d.DriveFree);
        static string Level(FileItem d) => d.IsLowSpace ? "Danger" : "Accent";
        // the smaller text on one line with the name, not in its middle
        void OnOneLine() => usage.RenderTransform = Lower(.9);
        (Grid Ring, Action<FileItem, bool, string> Show) RingWith(double size, double thick, double text)
        {
            var ring = new UsageRing(thick);
            var number = new TextBlock { FontSize = text, FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush("Fg1"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            return (new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, Children = { ring, number } },
                (d, marked, says) => { ring.Show(d.UsedFraction, Theme.Brush(Level(d)), Theme.Brush(marked ? "Fg3" : "Line")); number.Text = says; });
        }
        StackPanel TwoLines(double gap) { title.Margin = new Thickness(0); usage.Margin = new Thickness(0, 1, 0, 0); return new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(gap, 0, 0, 0), Children = { title, usage } }; }
        string Percent(FileItem d) => Math.Round(d.UsedFraction * 100).ToString();
        // little space is said by the text, too, not only by the bar
        void Text(FileItem d, bool marked, string text) { usage.Text = text; usage.Foreground = Theme.Brush(d.IsLowSpace ? "Danger" : marked ? "Fg1" : "Fg3"); }
        void Bar(FileItem d) { bar!.Value = d.UsedFraction; bar.Foreground = Theme.Brush(Level(d)); }

        Row made;
        switch (look)
        {
            case DriveLook.Simple:
                OnOneLine();
                made = new(Line(AtTheEnd(usage), icon, title), usage, (d, marked) => Text(d, marked, Free(d)), false);
                break;
            case DriveLook.Ring:
                OnOneLine();
                var ring = new UsageRing(3.5) { Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center };
                made = new(Line(AtTheEnd(usage), new Grid { Width = m.IconColumn, Children = { ring } }, title), usage, (d, marked) => { ring.Show(d.UsedFraction, Theme.Brush(Level(d)), Theme.Brush(marked ? "Fg3" : "Line")); Text(d, marked, Free(d)); }, false);
                break;
            case DriveLook.LargeRing:
                var large = RingWith(34, 4, 9.5);
                made = new(Line(large.Ring, TwoLines(10)), usage, (d, marked) => { large.Show(d, marked, Percent(d) + "%"); Text(d, marked, d.UsageText); }, false);
                break;
            case DriveLook.FilledRow:
                var full = new ColumnDefinition(); var rest = new ColumnDefinition();
                var fill = new Border();
                var share = new TextBlock { FontSize = m.TextCaption, Foreground = Theme.Brush("Fg1"), VerticalAlignment = VerticalAlignment.Center };
                if (icon is TextBlock glyph) glyph.Foreground = Theme.Brush("Fg1");
                made = new(new Border
                {
                    CornerRadius = m.RadiusControl, Background = Soft("Fg3", .13),
                    Child = new Grid { Children = { new Grid { ColumnDefinitions = { full, rest }, Children = { fill } }, new Border { Padding = new Thickness(6, m.RowPadding.Top + .5, 9, m.RowPadding.Bottom + .5), Child = Line(AtTheEnd(share), icon, TwoLines(m.IconGap)) } } },
                }, usage, (d, marked) =>
                {
                    (full.Width, rest.Width) = (new GridLength(d.UsedFraction, GridUnitType.Star), new GridLength(1 - d.UsedFraction, GridUnitType.Star));
                    double r = m.ControlRadius, end = d.UsedFraction > .98 ? r : 0;
                    fill.CornerRadius = new CornerRadius(r, end, end, r);
                    fill.Background = Soft(Level(d), .28);
                    share.Text = Percent(d) + "%";
                    // quiet grey and red are hard to read on the filling
                    (usage.Text, usage.Foreground, usage.Opacity) = (d.UsageText, Theme.Brush("Fg1"), .8);
                    usage.FontWeight = share.FontWeight = d.IsLowSpace ? FontWeights.SemiBold : FontWeights.Normal;
                }, true);
                break;
            case DriveLook.Card:
                var inCard = RingWith(32, 4, 9);
                made = new(new Border
                {
                    CornerRadius = m.RadiusField, BorderThickness = new Thickness(1), BorderBrush = Theme.Brush("Line"), Background = Soft("Fg3", .07), Padding = new Thickness(9, m.RowPadding.Top + 1.5, 9, m.RowPadding.Bottom + 1.5),
                    Child = Line(inCard.Ring, TwoLines(10)),
                }, usage, (d, marked) => { inCard.Show(d, marked, Percent(d)); Text(d, marked, d.UsageText); }, true);
                break;
            default:
                bar = FolderView.NewUsageBar(drive, m.UsageBarHeight);
                usage.Margin = new Thickness(0, 2, 0, 0);
                made = new(new StackPanel { Children = { Line(icon, title), new StackPanel { Margin = new Thickness(m.IconColumn + m.IconGap, 2, 0, 0), Children = { bar, usage } } } }, usage,
                    (d, marked) => { Bar(d); Text(d, marked, d.UsageText); }, false);
                break;
        }
        made.Show(drive, false);
        return made;
    }

    private static TranslateTransform Lower(double by) { var t = new TranslateTransform(0, by); t.Freeze(); return t; }
    private static SolidColorBrush Soft(string colour, double opacity) => new(Theme.Brush(colour).Color) { Opacity = opacity };

    /// <summary>How full a drive is, as a ring.</summary>
    internal sealed class UsageRing(double thick) : FrameworkElement
    {
        private double _used;
        private Brush? _level, _rest;
        internal void Show(double used, Brush level, Brush rest) { (_used, _level, _rest) = (used, level, rest); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            double r = (Math.Min(ActualWidth, ActualHeight) - thick) / 2;
            if (r <= 0 || _level == null) return;
            var centre = new Point(ActualWidth / 2, ActualHeight / 2);
            dc.DrawEllipse(null, new Pen(_rest, thick), centre, r, r);
            var pen = new Pen(_level, thick); // flat ends: round ones would close the ring of a nearly full drive
            if (_used >= .995) { dc.DrawEllipse(null, pen, centre, r, r); return; }
            if (_used <= .005) return;
            double angle = _used * 2 * Math.PI;
            var arc = new StreamGeometry();
            using (var g = arc.Open())
            {
                g.BeginFigure(new Point(centre.X, centre.Y - r), isFilled: false, isClosed: false);
                g.ArcTo(new Point(centre.X + r * Math.Sin(angle), centre.Y - r * Math.Cos(angle)), new Size(r, r), 0, _used > .5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }
            dc.DrawGeometry(null, pen, arc);
        }
    }
}
