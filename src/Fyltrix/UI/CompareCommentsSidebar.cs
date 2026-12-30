using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>The comments of the two PDFs in a Compare window, beside them in a column of its own: it never covers a document.
/// One document at a time, chosen with the tabs or the documents' headers.</summary>
internal sealed class CompareCommentsSidebar : DockPanel
{
    internal const double DefaultWidth = 344, SmallestWidth = 240;
    private readonly Button[] _tabs = new Button[2];
    private readonly MiddleTrimmedText[] _names = new MiddleTrimmedText[2];
    private readonly TextBlock[] _counts = new TextBlock[2];
    private readonly SideSign[] _signs = new SideSign[2];
    private readonly Grid _body = new();
    private readonly CompareCommentList[] _lists;
    internal Button CollapseButton { get; }
    internal IReadOnlyList<Button> Tabs => _tabs;
    internal string TabName(int side) => _names[side].Text;
    /// <summary>The document whose comments are shown: 0 left, 1 right.</summary>
    internal int Active { get; private set; }
    internal CompareCommentList this[int side] => _lists[side];
    internal event Action? ActiveChanged;

    internal CompareCommentsSidebar(CompareCommentList left, CompareCommentList right)
    {
        _lists = new[] { left, right };
        Background = Theme.Brush("Side");
        AutomationProperties.SetName(this, "Comments");

        var head = new DockPanel { Height = 40, LastChildFill = true };
        CollapseButton = Theme.SmallButton("\uE89F", "", "Hide the comments");
        CollapseButton.Margin = new Thickness(0, 0, 8, 0); CollapseButton.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(CollapseButton, "Hide the comments");
        CompareWindow.Reachable(CollapseButton);
        SetDock(CollapseButton, Dock.Right); head.Children.Add(CollapseButton);
        head.Children.Add(new TextBlock { Text = "Comments", FontWeight = FontWeights.SemiBold, Foreground = Theme.Brush("Fg1"), Margin = new Thickness(14, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }.TextSized(14));
        SetDock(head, Dock.Top); Children.Add(head);

        var tabs = new Grid { Margin = new Thickness(12, 0, 12, 0) };
        for (int i = 0; i < 2; i++)
        {
            int side = i;
            tabs.ColumnDefinitions.Add(new ColumnDefinition());
            _signs[i] = new SideSign(right: i == 1);
            _names[i] = new MiddleTrimmedText { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
            _counts[i] = new TextBlock { Foreground = Theme.Brush("Fg2"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) };
            var content = new DockPanel();
            SetDock(_signs[i], Dock.Left); content.Children.Add(_signs[i]);
            SetDock(_counts[i], Dock.Right); content.Children.Add(_counts[i]);
            content.Children.Add(_names[i]);
            _tabs[i] = new Button { Content = content, Height = 38, Padding = new Thickness(8, 0, 8, 0), BorderThickness = new Thickness(0, 0, 0, 2) };
            _tabs[i].Click += (_, _) => Show(side);
            CompareWindow.Reachable(_tabs[i]);
            Grid.SetColumn(_tabs[i], i); tabs.Children.Add(_tabs[i]);
        }
        var row = new Border { Child = tabs, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) };
        SetDock(row, Dock.Top); Children.Add(row);
        _body.Children.Add(left); _body.Children.Add(right);
        Children.Add(_body);
        Show(0);
    }

    internal void Show(int side)
    {
        Active = side;
        for (int i = 0; i < 2; i++)
        {
            bool on = i == side;
            _lists[i].Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _tabs[i].Background = on ? Theme.Brush("ReviewTint") : Brushes.Transparent;
            _tabs[i].BorderBrush = on ? Theme.Brush("Review") : Brushes.Transparent;
            _signs[i].Paint(on ? "Review" : "Fg2");
            _names[i].Foreground = Theme.Brush(on ? "Fg1" : "Fg2");
            _names[i].Bold = on;
            AutomationProperties.SetItemStatus(_tabs[i], on ? "Selected" : "");
        }
        ActiveChanged?.Invoke();
    }

    /// <summary>The documents changed sides: each list goes along with its document, also the one that is shown.</summary>
    internal void Swap()
    {
        (_lists[0], _lists[1]) = (_lists[1], _lists[0]);
        Show(1 - Active);
    }

    internal void Update(int side, string path)
    {
        var name = Path.GetFileName(path);
        var source = _lists[side].Source;
        _names[side].Text = name;
        _counts[side].Text = source.HasResult ? source.Comments.Count.ToString() : "";
        _tabs[side].ToolTip = path;
        AutomationProperties.SetName(_tabs[side], $"Comments of {name}, {(side == 0 ? "left" : "right")}: {source.Comments.Count}");
    }
}

/// <summary>A small window with its left or right half filled.</summary>
internal sealed class SideSign : Border
{
    private readonly Border _half = new() { Width = 5, Margin = new Thickness(1.5) };

    internal SideSign(bool right)
    {
        Width = 15; Height = 12; CornerRadius = new CornerRadius(2.5); BorderThickness = new Thickness(1); Child = _half; VerticalAlignment = VerticalAlignment.Center;
        Right = right;
        Paint("Fg2");
    }

    internal bool Right { set => _half.HorizontalAlignment = value ? HorizontalAlignment.Right : HorizontalAlignment.Left; }
    internal void Paint(string colour) => BorderBrush = _half.Background = Theme.Brush(colour);
}
