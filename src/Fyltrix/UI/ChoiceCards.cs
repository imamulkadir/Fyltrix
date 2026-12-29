using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>One choice as a card: a small picture of the result, and its name.</summary>
internal sealed class ChoiceCard : ListBoxItem
{
    public string Label { get; }

    public ChoiceCard(string label, object value, Func<UIElement> sample)
    {
        Label = label;
        Tag = value;
        SetResourceReference(StyleProperty, "FlChoiceCard");
        AutomationProperties.SetName(this, label);
        Content = new ChoiceSample(sample);
    }
}

/// <summary>Draws a sample, again whenever the look changes. Screen readers skip it: the card's name says what it is.</summary>
internal sealed class ChoiceSample : Decorator, ILookChanged
{
    private readonly Func<UIElement> _draw;
    public ChoiceSample(Func<UIElement> draw) { _draw = draw; IsHitTestVisible = false; Child = draw(); }
    public void LookChanged() => Child = _draw();
    protected override AutomationPeer OnCreateAutomationPeer() => new Silent(this);

    private sealed class Silent : FrameworkElementAutomationPeer
    {
        public Silent(FrameworkElement owner) : base(owner) { }
        protected override List<AutomationPeer>? GetChildrenCore() => null;
        protected override bool IsControlElementCore() => false;
        protected override bool IsContentElementCore() => false;
    }
}

/// <summary>Choices as cards. It is a list with one selected item, so the arrow keys, screen readers and Settings' list of changes
/// treat it like the drop-down lists.</summary>
internal sealed class ChoiceCards : ListBox
{
    public ChoiceCards(string name, double minCardWidth)
    {
        SetResourceReference(StyleProperty, "FlChoiceCards");
        var panel = new FrameworkElementFactory(typeof(CardPanel));
        panel.SetValue(CardPanel.MinCardWidthProperty, minCardWidth);
        ItemsPanel = new ItemsPanelTemplate(panel);
        AutomationProperties.SetName(this, name);
    }

    public ChoiceCards Add(string label, object value, Func<UIElement> sample) { Items.Add(new ChoiceCard(label, value, sample)); return this; }

    /// <summary>The first card if <paramref name="value"/> isn't offered.</summary>
    public ChoiceCards Choose(object value)
    {
        SelectedItem = Items.OfType<ChoiceCard>().FirstOrDefault(c => Equals(c.Tag, value)) ?? Items[0];
        return this;
    }

    /// <summary>Ctrl+click on the chosen card would leave nothing chosen.</summary>
    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        if (SelectedItem == null && e.RemovedItems.Count > 0) { e.Handled = true; SelectedItem = e.RemovedItems[0]; return; }
        base.OnSelectionChanged(e);
    }
}

/// <summary>Cards of one width, as many next to each other as fit, filling the row.</summary>
internal sealed class CardPanel : Panel
{
    private const double Gap = 12, MaxCardWidth = 320;
    public static readonly DependencyProperty MinCardWidthProperty = DependencyProperty.Register("MinCardWidth", typeof(double), typeof(CardPanel),
        new FrameworkPropertyMetadata(150.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private (int Columns, double Width) Fit(double available)
    {
        double min = (double)GetValue(MinCardWidthProperty);
        int count = Math.Max(1, InternalChildren.Count);
        if (double.IsInfinity(available)) return (count, min);
        int columns = Math.Clamp((int)((available + Gap) / (min + Gap)), 1, count);
        return (columns, Math.Floor(Math.Clamp((available - Gap * (columns - 1)) / columns, 0, MaxCardWidth)));
    }

    protected override Size MeasureOverride(Size available)
    {
        var (columns, width) = Fit(available.Width);
        double height = 0, row = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Measure(new Size(width, double.PositiveInfinity));
            if (i % columns == 0) { height += row + (i > 0 ? Gap : 0); row = 0; }
            row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
        }
        return new Size(columns * width + (columns - 1) * Gap, height + row);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (columns, width) = Fit(final.Width);
        double y = 0;
        for (int start = 0; start < InternalChildren.Count; start += columns)
        {
            int end = Math.Min(start + columns, InternalChildren.Count);
            double height = 0;
            for (int i = start; i < end; i++) height = Math.Max(height, InternalChildren[i].DesiredSize.Height);
            for (int i = start; i < end; i++) InternalChildren[i].Arrange(new Rect((i - start) * (width + Gap), y, width, height));
            y += height + Gap;
        }
        return final;
    }
}
