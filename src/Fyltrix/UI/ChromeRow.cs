using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>A tab, or a row or title of the sidebar: can have the keyboard, and tells a screen reader what it is and that it can be
/// pressed. The main window decides what the keys do (MainWindow.Keyboard.cs).</summary>
internal sealed class ChromeRow : Border
{
    /// <summary>What a click does.</summary>
    public Action? Press { get; set; }
    /// <summary>Its right-click menu.</summary>
    public Func<ContextMenu>? Menu { get; set; }
    public AutomationControlType Kind { get; init; } = AutomationControlType.ListItem;

    public ChromeRow()
    {
        Focusable = true;
        // Windows shows this only when the keyboard brought the focus, not after a click
        var line = new FrameworkElementFactory(typeof(Border));
        line.SetValue(BorderBrushProperty, Theme.Brush("Accent"));
        line.SetValue(BorderThicknessProperty, new Thickness(2));
        line.SetValue(CornerRadiusProperty, Metrics.Now.RadiusControl);
        line.SetValue(MarginProperty, new Thickness(1));
        FocusVisualStyle = new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = line }) } };
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(ChromeRow row) : FrameworkElementAutomationPeer(row), IInvokeProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => row.Kind;
        protected override string GetClassNameCore() => nameof(ChromeRow);
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke && row.Press != null ? this : base.GetPattern(pattern);
        public void Invoke() => row.Dispatcher.BeginInvoke(() => row.Press?.Invoke());
    }
}
