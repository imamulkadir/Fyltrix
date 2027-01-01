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
        (DriveLook.FineLine, "Fine line"), (DriveLook.Simple, "Simple"), (DriveLook.Ring, "Ring"), (DriveLook.FilledRow, "Filled row"), (DriveLook.Card, "Cards"), (DriveLook.Details, "Details"),
    };

    /// <summary>What is in the row. <paramref name="Show"/> puts in the drive's figures: new ones, or other colours when the row is marked.</summary>
    internal sealed record Row(FrameworkElement Content, TextBlock Usage, Action<FileItem, bool> Show, bool FillsRow);

    internal static Row Make(DriveLook look, FrameworkElement icon, string name, FileItem drive)
    {
        var m = Metrics.Now;
        icon.VerticalAlignment = VerticalAlignment.Center;
        var title = new TextBlock { Text = name, Foreground = Theme.Brush("Fg1"), Margin = new Thickness(m.IconGap, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var usage = new TextBlock { FontSize = m.TextCaption, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        ProgressBar? bar = null;
        DockPanel Line(params FrameworkElement[] parts) { var line = new DockPanel { LastChildFill = true }; foreach (var part in parts) line.Children.Add(part); return line; }
        FrameworkElement AtTheEnd(FrameworkElement part) { DockPanel.SetDock(part, Dock.Right); part.Margin = new Thickness(8, 0, 0, 0); return part; }
        string Free(FileItem d) => FileOps.FormatSize(d.DriveFree);
        static string Level(FileItem d) => d.IsLowSpace ? "Danger" : "Accent";
        // little space is said by the text, too, not only by the bar
        void Text(FileItem d, bool marked, string text) { usage.Text = text; usage.Foreground = Theme.Brush(d.IsLowSpace ? "Danger" : marked ? "Fg1" : "Fg3"); }
        void Bar(FileItem d) { bar!.Value = d.UsedFraction; bar.Foreground = Theme.Brush(Level(d)); }

        Row made;
        switch (look)
        {
            case DriveLook.Simple:
                made = new(Line(AtTheEnd(usage), icon, title), usage, (d, marked) => Text(d, marked, Free(d)), false);
                break;
            case DriveLook.Ring:
                var ring = new UsageRing { Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center };
                made = new(Line(AtTheEnd(usage), new Grid { Width = m.IconColumn, Children = { ring } }, title), usage, (d, marked) => { ring.Show(d.UsedFraction, Theme.Brush(Level(d)), Theme.Brush(marked ? "Fg3" : "Line")); Text(d, marked, Free(d)); }, false);
                break;
            case DriveLook.FilledRow:
                var full = new ColumnDefinition(); var rest = new ColumnDefinition();
                var fill = new Border { CornerRadius = m.RadiusControl };
                made = new(new Border
                {
                    CornerRadius = m.RadiusControl, Background = Soft("Fg3", .13),
                    Child = new Grid { Children = { new Grid { ColumnDefinitions = { full, rest }, Children = { fill } }, new Border { Padding = new Thickness(6, m.RowPadding.Top, 8, m.RowPadding.Bottom), Child = Line(AtTheEnd(usage), icon, title) } } },
                }, usage, (d, marked) =>
                {
                    (full.Width, rest.Width) = (new GridLength(d.UsedFraction, GridUnitType.Star), new GridLength(1 - d.UsedFraction, GridUnitType.Star));
                    fill.Background = Soft(Level(d), .28);
                    (usage.Text, usage.Foreground, usage.FontWeight) = (Free(d), Theme.Brush("Fg1"), d.IsLowSpace ? FontWeights.SemiBold : FontWeights.Normal); // quiet grey and red are hard to read on the filling
                }, true);
                break;
            case DriveLook.Card:
                bar = FolderView.NewUsageBar(drive, 5); bar.Margin = new Thickness(0, 6, 0, 5);
                var percent = new TextBlock { FontSize = m.TextCaption, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                title.Margin = new Thickness(0);
                made = new(new Border
                {
                    CornerRadius = m.RadiusField, BorderThickness = new Thickness(1), BorderBrush = Theme.Brush("Line"), Background = Soft("Fg3", .07), Padding = new Thickness(9, m.RowPadding.Top + 1, 9, m.RowPadding.Bottom + 1),
                    Child = new StackPanel { Children = { Line(AtTheEnd(percent), title), bar, usage } },
                }, usage, (d, marked) => { Bar(d); Text(d, marked, d.UsageText); percent.Text = d.UsedFraction.ToString("P0"); percent.Foreground = Theme.Brush(d.IsLowSpace ? "Danger" : marked ? "Fg1" : "Fg2"); }, true);
                break;
            case DriveLook.Details:
                bar = FolderView.NewUsageBar(drive, m.UsageBarHeight);
                usage.Margin = new Thickness(0, 2, 0, 0);
                made = new(new StackPanel { Children = { Line(icon, title), new StackPanel { Margin = new Thickness(m.IconColumn + m.IconGap, 2, 0, 0), Children = { bar, usage } } } }, usage,
                    (d, marked) => { Bar(d); Text(d, marked, d.UsageText); }, false);
                break;
            default:
                bar = FolderView.NewUsageBar(drive, 2.5); bar.Margin = new Thickness(0, 5, 0, 0);
                made = new(new StackPanel { Children = { Line(AtTheEnd(usage), icon, title), bar } }, usage, (d, marked) => { Bar(d); Text(d, marked, Free(d)); }, false);
                break;
        }
        made.Show(drive, false);
        return made;
    }

    private static SolidColorBrush Soft(string colour, double opacity) => new(Theme.Brush(colour).Color) { Opacity = opacity };

    /// <summary>How full a drive is, as a ring.</summary>
    internal sealed class UsageRing : FrameworkElement
    {
        private double _used;
        private Brush? _level, _rest;
        internal void Show(double used, Brush level, Brush rest) { (_used, _level, _rest) = (used, level, rest); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            const double thick = 3.5;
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
