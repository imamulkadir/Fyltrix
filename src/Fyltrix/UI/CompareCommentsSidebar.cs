using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Fyltrix.UI;

/// <summary>The comments of the two PDFs in a Compare window, beside them in a column of its own: it never covers a document.
/// One document at a time, chosen with the tabs.</summary>
internal sealed class CompareCommentsSidebar : DockPanel
{
    internal const double DefaultWidth = 344, SmallestWidth = 240;
    private readonly Button[] _tabs = new Button[2];
    private readonly TextBlock[] _names = new TextBlock[2], _counts = new TextBlock[2];
    private readonly Border[] _lists = new Border[2];
    private readonly PdfCommentsPanel[] _panels;
    internal Button CollapseButton { get; }
    internal IReadOnlyList<Button> Tabs => _tabs;
    /// <summary>The document whose comments are shown: 0 left, 1 right.</summary>
    internal int Active { get; private set; }

    internal CompareCommentsSidebar(PdfCommentsPanel left, PdfCommentsPanel right)
    {
        _panels = new[] { left, right };
        Background = Theme.Brush("Side");
        AutomationProperties.SetName(this, "Comments");

        var head = new DockPanel { Height = 40, LastChildFill = true };
        CollapseButton = Theme.SmallButton("\uE89F", "", "Hide the comments");
        CollapseButton.Margin = new Thickness(0, 0, 8, 0); CollapseButton.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(CollapseButton, "Hide the comments");
        SetDock(CollapseButton, Dock.Right); head.Children.Add(CollapseButton);
        head.Children.Add(new TextBlock { Text = "Comments", FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush("Fg1"), Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }.TextSized(14));
        SetDock(head, Dock.Top); Children.Add(head);

        var tabs = new Grid { Margin = new Thickness(12, 0, 12, 0) };
        for (int i = 0; i < 2; i++)
        {
            int side = i;
            tabs.ColumnDefinitions.Add(new ColumnDefinition());
            _names[i] = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
            _counts[i] = new TextBlock { Foreground = Theme.Brush("Fg2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
            var content = new DockPanel();
            var icon = SideIcon(right: i == 1); SetDock(icon, Dock.Left); content.Children.Add(icon);
            SetDock(_counts[i], Dock.Right); content.Children.Add(_counts[i]);
            content.Children.Add(_names[i]);
            _tabs[i] = new Button { Content = content, Height = 38, Padding = new Thickness(8, 0, 8, 0), BorderThickness = new Thickness(0, 0, 0, 2) };
            _tabs[i].Click += (_, _) => Show(side);
            Grid.SetColumn(_tabs[i], i); tabs.Children.Add(_tabs[i]);
        }
        var row = new Border { Child = tabs, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) };
        SetDock(row, Dock.Top); Children.Add(row);

        var body = new Grid();
        for (int i = 0; i < 2; i++) { _panels[i].Docked(); _lists[i] = new Border { Child = _panels[i], Margin = new Thickness(4, 6, 4, 4) }; body.Children.Add(_lists[i]); }
        Children.Add(body);
        Show(0);
    }

    /// <summary>A small window with its left or right half filled.</summary>
    internal static FrameworkElement SideIcon(bool right)
    {
        var half = new Border { Background = Theme.Brush("Fg2"), Width = 5, HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(1.5) };
        return new Border { Width = 15, Height = 12, CornerRadius = new CornerRadius(2.5), BorderBrush = Theme.Brush("Fg2"), BorderThickness = new Thickness(1), Child = half, VerticalAlignment = VerticalAlignment.Center };
    }

    internal void Show(int side)
    {
        Active = side;
        for (int i = 0; i < 2; i++)
        {
            bool on = i == side;
            _lists[i].Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _tabs[i].Background = on ? Theme.Brush("ReviewTint") : System.Windows.Media.Brushes.Transparent;
            _tabs[i].BorderBrush = on ? Theme.Brush("Review") : System.Windows.Media.Brushes.Transparent;
            _names[i].Foreground = Theme.Brush(on ? "Fg1" : "Fg2");
            _names[i].FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            AutomationProperties.SetItemStatus(_tabs[i], on ? "Selected" : "");
        }
        _panels[side].RestorePosition();
    }

    internal void Update(int side, string path)
    {
        var name = Path.GetFileName(path);
        int count = _panels[side].Comments.Count;
        _names[side].Text = name;
        _counts[side].Text = _panels[side].HasResult ? count.ToString() : "";
        _tabs[side].ToolTip = path;
        AutomationProperties.SetName(_tabs[side], $"Comments of {name}, {(side == 0 ? "left" : "right")}: {count}");
    }
}
