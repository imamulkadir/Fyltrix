using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Fyltrix.UI;

/// <summary>Dark or light theme. Colours live here; control templates are small XAML snippets loaded at startup (so the theme is
/// chosen once, when Fyltrix starts: <see cref="Use"/> before <see cref="Apply"/>).</summary>
public static class Theme
{
    private static readonly Dictionary<string, string> Dark = new()
    {
        ["Bg0"] = "#17191E",     // window / tab strip
        ["Bg1"] = "#20232A",     // content
        ["Bg2"] = "#262A32",     // bars, headers
        ["Bg3"] = "#2C313A",     // inputs, hover
        ["Hover"] = "#2E333D",
        ["Sel"] = "#274B73",     // selection (focused)
        ["SelInactive"] = "#2F3B4C",
        ["Line"] = "#323640",
        ["Fg1"] = "#ECEEF2",
        ["Fg2"] = "#A7ADBA",
        ["Fg3"] = "#7F8694",
        ["FgCell"] = "#B8ECEEF2", // secondary columns: see-through, so it stays readable on a selected row
        ["Scroll"] = "#4A505C",
        ["ScrollHover"] = "#6A7180",
        ["Strip"] = "#0F1115",   // tab strip, behind the active tab
        ["IconOrange"] = "#F0A05A",
        ["IconGreen"] = "#6FD08C",
        ["IconBlue"] = "#6CB2FF",
        ["IconPurple"] = "#C79BF2",
        ["IconPink"] = "#F08CC0",
        ["IconRed"] = "#FF8A80",
        ["IconGold"] = "#F5C451",
        ["IconTeal"] = "#5FC9C4",
        ["IconSlate"] = "#A5B4CA",
        ["Accent"] = "#5AA9FF",
        ["Drop"] = "#665AA9FF",   // what is being dragged would go here
        ["Danger"] = "#FF8A80",
        ["Star"] = "#F5C451",
        ["Ok"] = "#6FD08C",
    };

    private static readonly Dictionary<string, string> Light = new()
    {
        ["Bg0"] = "#ECEFF4",     // window / tab strip
        ["Bg1"] = "#FFFFFF",     // content
        ["Bg2"] = "#F6F8FB",     // bars, headers
        ["Bg3"] = "#EDF1F6",     // inputs, hover
        ["Hover"] = "#E9EEF5",
        ["Sel"] = "#D3E5FA",     // selection (focused)
        ["SelInactive"] = "#E3E8EF",
        ["Line"] = "#D8DDE5",
        ["Fg1"] = "#1B1E24",
        ["Fg2"] = "#565D6A",
        ["Fg3"] = "#747C8A",
        ["FgCell"] = "#B81B1E24",
        ["Scroll"] = "#C3C9D3",
        ["ScrollHover"] = "#9AA2AF",
        ["Strip"] = "#D7DEE8",   // tab strip, behind the active tab
        ["IconOrange"] = "#B85A00",
        ["IconGreen"] = "#107C10",
        ["IconBlue"] = "#0A64C2",
        ["IconPurple"] = "#7B3FB5",
        ["IconPink"] = "#B8327F",
        ["IconRed"] = "#C42B1C",
        ["IconGold"] = "#A06800",
        ["IconTeal"] = "#0B7A75",
        ["IconSlate"] = "#5B6B82",
        ["Accent"] = "#0A64C2",
        ["Drop"] = "#660A64C2",   // what is being dragged would go here
        ["Danger"] = "#C42B1C",
        ["Star"] = "#A86E00",
        ["Ok"] = "#107C10",
    };

    // Green and Amber replace the blue tones; what they don't name (warnings, icon colours) is shared.
    private static readonly Dictionary<string, string> GreenDark = new()
    {
        ["Bg0"] = "#0E1311",
        ["Bg1"] = "#171D1A",
        ["Bg2"] = "#1D2420",
        ["Bg3"] = "#232B27",
        ["Hover"] = "#26302B",
        ["Sel"] = "#1D4A34",
        ["SelInactive"] = "#263A30",
        ["Line"] = "#2A342F",
        ["Fg1"] = "#E5ECE8",
        ["Fg2"] = "#9AA7A0",
        ["Fg3"] = "#76837C",
        ["FgCell"] = "#B8E5ECE8",
        ["Scroll"] = "#3E4A44",
        ["ScrollHover"] = "#5D6B64",
        ["Strip"] = "#080B0A",
        ["Accent"] = "#4FD18B",
        ["Drop"] = "#664FD18B",   // what is being dragged would go here
    };

    private static readonly Dictionary<string, string> GreenLight = new()
    {
        ["Bg0"] = "#E8EDEA",
        ["Bg1"] = "#FFFFFF",
        ["Bg2"] = "#F5F8F6",
        ["Bg3"] = "#E9EFEB",
        ["Hover"] = "#E6ECE8",
        ["Sel"] = "#C9EAD7",
        ["SelInactive"] = "#DEE8E2",
        ["Line"] = "#CDD6D0",
        ["Fg1"] = "#16201B",
        ["Fg2"] = "#516058",
        ["Fg3"] = "#6D7C74",
        ["FgCell"] = "#B816201B",
        ["Scroll"] = "#BCC8C1",
        ["ScrollHover"] = "#93A199",
        ["Strip"] = "#D2DBD6",
        ["Accent"] = "#0B7A45",
        ["Drop"] = "#660B7A45",   // what is being dragged would go here
    };

    private static readonly Dictionary<string, string> AmberDark = new()
    {
        ["Bg0"] = "#191919",
        ["Bg1"] = "#242424",
        ["Bg2"] = "#2B2B2B",
        ["Bg3"] = "#313131",
        ["Hover"] = "#333333",
        ["Sel"] = "#4A3B17",
        ["SelInactive"] = "#3B3529",
        ["Line"] = "#3A3A3A",
        ["Fg1"] = "#F0EFED",
        ["Fg2"] = "#ADABA7",
        ["Fg3"] = "#868480",
        ["FgCell"] = "#B8F0EFED",
        ["Scroll"] = "#4C4C4C",
        ["ScrollHover"] = "#6E6E6E",
        ["Strip"] = "#111111",
        ["Accent"] = "#F2B93B",
        ["Drop"] = "#66F2B93B",   // what is being dragged would go here
    };

    private static readonly Dictionary<string, string> AmberLight = new()
    {
        ["Bg0"] = "#EFEFF1",
        ["Bg1"] = "#FFFFFF",
        ["Bg2"] = "#F7F7F8",
        ["Bg3"] = "#F0F0F2",
        ["Hover"] = "#EBEBED",
        ["Sel"] = "#FCE9BE",
        ["SelInactive"] = "#EFEAE0",
        ["Line"] = "#DADADD",
        ["Fg1"] = "#1D1D1F",
        ["Fg2"] = "#5C5C61",
        ["Fg3"] = "#77777D",
        ["FgCell"] = "#B81D1D1F",
        ["Scroll"] = "#C6C6CA",
        ["ScrollHover"] = "#9C9CA2",
        ["Strip"] = "#DADADD",
        ["Accent"] = "#8A5A00",
        ["Drop"] = "#668A5A00",   // what is being dragged would go here
    };

    public static Dictionary<string, string> Colors { get; private set; } = Palette(false, Core.ThemeColour.Blue);
    public static bool IsLight { get; private set; }

    private static Core.ThemeColour _colour;

    /// <summary>Chooses the palette (before <see cref="Apply"/>). For windows that are already open, see <see cref="Change"/>.</summary>
    public static void Use(Core.ThemeMode mode, Core.ThemeColour colour = Core.ThemeColour.Blue)
    {
        IsLight = mode == Core.ThemeMode.Light || (mode == Core.ThemeMode.System && WindowsUsesLightTheme());
        Colors = Palette(IsLight, colour);
        _colour = colour;
    }

    public static Core.ThemeColour Colour => _colour;

    /// <summary>All colours of a theme, also one that isn't in use (the samples in Settings).</summary>
    internal static Dictionary<string, string> Palette(bool light, Core.ThemeColour colour)
    {
        var tones = colour switch
        {
            Core.ThemeColour.Green => light ? GreenLight : GreenDark,
            Core.ThemeColour.Amber => light ? AmberLight : AmberDark,
            _ => null,
        };
        var all = new Dictionary<string, string>(light ? Light : Dark);
        if (tones != null) foreach (var (key, value) in tones) all[key] = value;
        // Comparing: what is active is green in every theme (the owner's choice); the greys lie between those of the theme.
        all["Review"] = light ? "#0B7A45" : "#41D98A";
        all["ReviewTint"] = !light && colour == Core.ThemeColour.Amber ? "#28392F" : Mix(all["Bg1"], all["Review"], .12); // the design's own value for its greys
        (all["Check"], all["CheckMark"]) = (all["Sel"], all["Fg1"]);
        all["OnReview"] = light ? "#FFFFFF" : "#10231A";
        all["TextSelection"] = light ? "#4C9BE8" : "#0A84E0";
        all["ReviewRow"] = Mix(all["Line"], all["Review"], .04);
        all["Side"] = Mix(all["Bg1"], all["Bg2"], .55);
        all["SideDetails"] = Mix(all["Bg2"], all["Bg3"], .33);
        return all;
    }

    private static string Mix(string a, string b, double part)
    {
        var (x, y) = ((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b));
        byte M(byte p, byte q) => (byte)Math.Round(p + (q - p) * part);
        return $"#{M(x.R, y.R):X2}{M(x.G, y.G):X2}{M(x.B, y.B):X2}";
    }

    private static (Dictionary<string, string> For, Metrics Sizes, ResourceDictionary Look)? _review;

    /// <summary>The styles with the green of comparing in place of the theme's accent, for a window's own resources.</summary>
    internal static ResourceDictionary ReviewLook()
    {
        if (_review is { } made && made.For == Colors && made.Sizes == Metrics.Now) return made.Look;
        var look = new ResourceDictionary { ["AccentBrush"] = Brush("Review"), ["SelBrush"] = Brush("ReviewTint"), [SystemColors.HighlightBrushKey] = Brush("ReviewTint") };
        var theme = Colors;
        Colors = new(theme) { ["Accent"] = theme["Review"], ["Sel"] = theme["ReviewTint"], ["Check"] = theme["Review"], ["CheckMark"] = theme["OnReview"] };
        try { AddStyles(look); } finally { Colors = theme; }
        _review = (theme, Metrics.Now, look);
        return look;
    }

    /// <summary>The palette for the preview pages, appended to their style sheet so that they match the window.</summary>
    internal static string ViewerVariables() => "\n:root { " + string.Concat(ViewerColours.Select(c => $"{c.Name}: {c.Value}; ")) + "}\n";

    internal static IEnumerable<(string Name, string Value)> ViewerColours =>
        new[] { ("--bg", "Bg1"), ("--bg2", "Bg2"), ("--bg3", "Bg3"), ("--line", "Line"), ("--fg", "Fg1"), ("--fg2", "Fg2"), ("--accent", "Accent"), ("--sel", "Sel") }
            .Select(c => (c.Item1, Colors[c.Item2]));

    /// <summary>Windows' "app mode" (Settings → Personalisation → Colours).</summary>
    public static bool WindowsUsesLightTheme()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return false; }
    }

    /// <summary>The content background as a System.Drawing colour (WebView2 and WinForms hosts paint it before content loads).</summary>
    public static System.Drawing.Color DrawingColor(string key)
    {
        var c = (Color)ColorConverter.ConvertFromString(Colors[key]);
        return System.Drawing.Color.FromArgb(c.R, c.G, c.B);
    }

    public const string IconFont = "Segoe Fluent Icons, Segoe MDL2 Assets";
    private static readonly Dictionary<(bool Light, Core.ThemeColour Colour, string Key), SolidColorBrush> Brushes = new();
    /// <summary>Which colour each brush was handed out for, so that <see cref="Repaint"/> can replace it.</summary>
    private static readonly Dictionary<SolidColorBrush, string> BrushKeys = new(ReferenceEqualityComparer.Instance);

    public static SolidColorBrush Brush(string key)
    {
        if (Brushes.TryGetValue((IsLight, _colour, key), out var b)) return b;
        b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Colors[key]));
        b.Freeze();
        Brushes[(IsLight, _colour, key)] = b;
        BrushKeys[b] = key;
        return b;
    }

    private static string C(string key) => Colors[key];

    /// <summary>XAML snippets that failed to load (the control then falls back to the default look).</summary>
    public static List<string> SnippetErrors { get; } = new();

    public static void Apply(Application app)
    {
        TextMenu.Register();
        var look = new ResourceDictionary();
        foreach (var key in Colors.Keys) look[key + "Brush"] = Brush(key);
        foreach (var size in TextSizes) look[TextKey(size)] = Metrics.Now.Scaled(size);
        look[SystemColors.HighlightBrushKey] = Brush("Sel");
        look[SystemColors.ControlBrushKey] = Brush("Bg2");
        look[SystemColors.WindowBrushKey] = Brush("Bg1");
        look[SystemColors.ControlTextBrushKey] = Brush("Fg1");
        look[SystemColors.WindowTextBrushKey] = Brush("Fg1");
        look[SystemColors.MenuBrushKey] = Brush("Bg2");
        look[SystemColors.MenuTextBrushKey] = Brush("Fg1");

        AddStyles(look);
        // in one step: every open window looks its styles up again only once
        var all = app.Resources.MergedDictionaries;
        int at = _look == null ? -1 : all.IndexOf(_look);
        if (at >= 0) all[at] = look; else all.Add(look);
        _look = look;
    }

    private static void AddStyles(ResourceDictionary look)
    {
        foreach (var snippet in Snippets())
        {
            try
            {
                var xaml = "<ResourceDictionary xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                           "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" + snippet + "</ResourceDictionary>";
                look.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(xaml));
            }
            catch (Exception ex)
            {
                SnippetErrors.Add(ex.Message);
                System.Diagnostics.Debug.WriteLine("Theme snippet failed: " + ex.Message);
            }
        }
    }

    private static ResourceDictionary? _look;

    private static readonly double[] TextSizes = { 11, 11.5, 12, 13, 14, 15 };
    private static string TextKey(double size) => FormattableString.Invariant($"Text{size}");

    /// <summary>Gives text a size that follows the text size chosen in Settings, also while it is shown.</summary>
    /// <param name="size">The size at normal text size, one of <see cref="TextSizes"/>.</param>
    internal static T TextSized<T>(this T element, double size) where T : FrameworkElement
    {
        element.SetResourceReference(System.Windows.Documents.TextElement.FontSizeProperty, TextKey(size));
        return element;
    }
    internal static void TextSized(this FrameworkElementFactory element, double size) => element.SetResourceReference(System.Windows.Documents.TextElement.FontSizeProperty, TextKey(size));

    /// <summary>WPF draws two white lines where a list's scroll bars meet, whatever the theme.</summary>
    private static void HideScrollCorner(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is not ScrollViewer { ComputedHorizontalScrollBarVisibility: Visibility.Visible, ComputedVerticalScrollBarVisibility: Visibility.Visible } scroller
            || VisualTreeHelper.GetChildrenCount(scroller) == 0 || VisualTreeHelper.GetChild(scroller, 0) is not Grid grid) return;
        foreach (var corner in grid.Children.OfType<DockPanel>().Where(p => Grid.GetRow(p) == 1 && Grid.GetColumn(p) == 1))
            foreach (var line in corner.Children.OfType<System.Windows.Shapes.Rectangle>()) line.Fill = null;
    }

    static Theme() => EventManager.RegisterClassHandler(typeof(ListView), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(HideScrollCorner));

    /// <summary>Changes colours and sizes while Fyltrix runs: styles are replaced, and every open window is repainted.</summary>
    internal static void Change(Application app, Core.ThemeMode mode, Core.ThemeColour colour, Core.Density density, Core.TextSize text = Core.TextSize.Normal)
    {
        Metrics.Use(density, text);
        Use(mode, colour);
        Apply(app);
        BreadcrumbBar.ForgetStyles();
        foreach (var window in app.Windows.OfType<Window>().ToList())
        {
            Repaint(window);
            Shell.UseDarkTitleBar(window);
        }
    }

    /// <summary>Gives everything in and under <paramref name="root"/> that was painted with a palette brush the same colour of the
    /// present palette. Styles and templates follow by themselves; this is for colours set in code.</summary>
    internal static void Repaint(DependencyObject root) => Repaint(root, new HashSet<DependencyObject>(ReferenceEqualityComparer.Instance));

    private static void Repaint(DependencyObject o, HashSet<DependencyObject> seen)
    {
        if (o is Freezable || !seen.Add(o)) return;
        List<(DependencyProperty Property, Brush New)>? brushes = null;
        List<DependencyObject>? parts = null;
        for (var values = o.GetLocalValueEnumerator(); values.MoveNext();)
        {
            var (property, value) = (values.Current.Property, values.Current.Value);
            if (value is SolidColorBrush b)
            {
                if (!property.ReadOnly && BrushKeys.TryGetValue(b, out var key) && Brush(key) is var now && now != b) (brushes ??= new()).Add((property, now));
            }
            else if (value is DependencyObject part and not Freezable and not Window) (parts ??= new()).Add(part); // content, menus, tooltips, columns
        }
        if (brushes != null) foreach (var (property, brush) in brushes) o.SetValue(property, brush);
        if (parts != null) foreach (var part in parts) Repaint(part, seen);
        if (o is GridView grid) foreach (var column in grid.Columns) Repaint(column, seen);
        if (o is Visual or System.Windows.Media.Media3D.Visual3D)
            for (int i = 0, n = VisualTreeHelper.GetChildrenCount(o); i < n; i++) Repaint(VisualTreeHelper.GetChild(o, i), seen);
        if (o is FrameworkElement or FrameworkContentElement)
            foreach (var child in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>().ToList()) if (child is not Window) Repaint(child, seen);
        (o as ILookChanged)?.LookChanged();
    }

    /// <summary>Text in menus: 14 at normal text size (the owner's choice), or what Windows uses where that is set larger.</summary>
    private static string MenuText => FormattableString.Invariant($"{Metrics.Now.Scaled(Math.Max(14, SystemFonts.MenuFontSize))}");

    /// <summary>Tooltips have the text size of Windows; a size chosen in Settings makes them larger or smaller by as much.</summary>
    private static string SystemText(double size) => Metrics.Now.TextSize == Core.TextSize.Normal ? ""
        : FormattableString.Invariant($"\n  <Setter Property=\"FontSize\" Value=\"{Metrics.Now.Scaled(size)}\"/>");

    private static IEnumerable<string> Snippets()
    {
        // Buttons: flat, rounded
        yield return $@"
<Style TargetType=""Button"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Background"" Value=""Transparent""/>
  <Setter Property=""BorderBrush"" Value=""Transparent""/>
  <Setter Property=""BorderThickness"" Value=""1""/>
  <Setter Property=""Padding"" Value=""8,4""/>
  <Setter Property=""Cursor"" Value=""Hand""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""Button"">
        <Border x:Name=""Bd"" Background=""{{TemplateBinding Background}}"" BorderBrush=""{{TemplateBinding BorderBrush}}""
                BorderThickness=""{{TemplateBinding BorderThickness}}"" CornerRadius=""{Metrics.Now.ControlRadius}"" Padding=""{{TemplateBinding Padding}}"">
          <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Sel")}""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.4""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // A tab's close button: its box is an overlay, so it also shows on the active tab and on a tab under the pointer
        yield return $@"
<Style x:Key=""FlTabClose"" TargetType=""Button"">
  <Setter Property=""Cursor"" Value=""Hand""/>
  <Setter Property=""Focusable"" Value=""False""/>
  <Setter Property=""Foreground"" Value=""{C("Fg2")}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""Button"">
        <Border x:Name=""Bd"" Width=""22"" Height=""22"" CornerRadius=""5"" Background=""Transparent"">
          <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True"">
            <Setter TargetName=""Bd"" Property=""Background"" Value=""{(IsLight ? "#2B000000" : "#38FFFFFF")}""/>
            <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
          </Trigger>
          <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{(IsLight ? "#45000000" : "#55FFFFFF")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Text boxes
        yield return $@"
<Style TargetType=""TextBox"">
  <Setter Property=""Background"" Value=""{C("Bg3")}""/>
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""BorderBrush"" Value=""{C("Line")}""/>
  <Setter Property=""CaretBrush"" Value=""{C("Fg1")}""/>
  <Setter Property=""SelectionBrush"" Value=""{C("Accent")}""/>
  <Setter Property=""Padding"" Value=""6,3""/>
  <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""TextBox"">
        <Border x:Name=""Bd"" Background=""{{TemplateBinding Background}}"" BorderBrush=""{{TemplateBinding BorderBrush}}""
                BorderThickness=""1"" CornerRadius=""{Metrics.Now.ControlRadius}"">
          <ScrollViewer x:Name=""PART_ContentHost"" Margin=""{{TemplateBinding Padding}}"" VerticalAlignment=""{{TemplateBinding VerticalContentAlignment}}""
                        Focusable=""False"" HorizontalScrollBarVisibility=""Hidden"" VerticalScrollBarVisibility=""Hidden""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // List view rows
        yield return $@"
<Style TargetType=""ListViewItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Background"" Value=""Transparent""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ListViewItem"">
        <!-- the row ends at the last column (as in Explorer): the highlight stops there and the space to the right is background -->
        <Border x:Name=""Bd"" HorizontalAlignment=""Left"" Background=""{{TemplateBinding Background}}"" BorderThickness=""1"" BorderBrush=""Transparent"" CornerRadius=""{Metrics.Now.ControlRadius}"" MinHeight=""{Metrics.Now.FileRowHeight}"" Padding=""0,2"" SnapsToDevicePixels=""True"">
          <GridViewRowPresenter VerticalAlignment=""Center"" Columns=""{{TemplateBinding GridView.ColumnCollection}}"" Content=""{{TemplateBinding Content}}""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Sel")}""/></Trigger>
          <MultiTrigger>
            <MultiTrigger.Conditions>
              <Condition Property=""IsSelected"" Value=""True""/>
              <Condition Property=""Selector.IsSelectionActive"" Value=""False""/>
            </MultiTrigger.Conditions>
            <Setter TargetName=""Bd"" Property=""Background"" Value=""{C("SelInactive")}""/>
          </MultiTrigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
          <DataTrigger Binding=""{{Binding IsDropTarget, FallbackValue=False}}"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Drop")}""/><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/></DataTrigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Column headers
        yield return $@"
<Style TargetType=""GridViewColumnHeader"">
  <Setter Property=""Foreground"" Value=""{C("Fg2")}""/>
  <Setter Property=""Background"" Value=""{C("Bg1")}""/>
  <Setter Property=""HorizontalContentAlignment"" Value=""Left""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""GridViewColumnHeader"">
        <Grid>
          <Border x:Name=""Bd"" Background=""{{TemplateBinding Background}}"" BorderBrush=""{C("Line")}"" BorderThickness=""0,0,0,1"" MinHeight=""{Metrics.Now.FileRowHeight}"" Padding=""8,5"">
            <ContentPresenter HorizontalAlignment=""{{TemplateBinding HorizontalContentAlignment}}"" VerticalAlignment=""Center""/>
          </Border>
          <Thumb x:Name=""PART_HeaderGripper"" HorizontalAlignment=""Right"" Width=""6"" Margin=""0,0,-3,0"" Cursor=""SizeWE"">
            <Thumb.Template><ControlTemplate TargetType=""Thumb""><Border Background=""Transparent""><Border x:Name=""Line"" Width=""1"" Margin=""0,8"" Background=""{C("Line")}"" Opacity=""0""/></Border>
              <ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Line"" Property=""Opacity"" Value=""1""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template>
          </Thumb>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Bg2")}""/></Trigger>
          <Trigger Property=""Role"" Value=""Padding""><Setter TargetName=""Bd"" Property=""BorderThickness"" Value=""0,0,0,1""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Thin dark scrollbars
        yield return $@"
<Style x:Key=""FlScrollThumb"" TargetType=""Thumb"">
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""Thumb"">
        <Border x:Name=""T"" Background=""{C("Scroll")}"" CornerRadius=""4""/>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""T"" Property=""Background"" Value=""{C("ScrollHover")}""/></Trigger>
          <Trigger Property=""IsDragging"" Value=""True""><Setter TargetName=""T"" Property=""Background"" Value=""{C("ScrollHover")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style x:Key=""FlScrollPage"" TargetType=""RepeatButton"">
  <Setter Property=""Focusable"" Value=""False""/>
  <Setter Property=""Template"">
    <Setter.Value><ControlTemplate TargetType=""RepeatButton""><Border Background=""Transparent""/></ControlTemplate></Setter.Value>
  </Setter>
</Style>
<Style TargetType=""ScrollBar"">
  <Setter Property=""Background"" Value=""Transparent""/>
  <Setter Property=""Width"" Value=""10""/>
  <Setter Property=""MinWidth"" Value=""10""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ScrollBar"">
        <Border Background=""{{TemplateBinding Background}}"" Padding=""2"">
          <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
            <Track.DecreaseRepeatButton><RepeatButton Style=""{{StaticResource FlScrollPage}}"" Command=""ScrollBar.PageUpCommand""/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Style=""{{StaticResource FlScrollPage}}"" Command=""ScrollBar.PageDownCommand""/></Track.IncreaseRepeatButton>
            <Track.Thumb><Thumb Style=""{{StaticResource FlScrollThumb}}""/></Track.Thumb>
          </Track>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property=""Orientation"" Value=""Horizontal"">
      <Setter Property=""Width"" Value=""Auto""/>
      <Setter Property=""MinWidth"" Value=""0""/>
      <Setter Property=""Height"" Value=""10""/>
      <Setter Property=""MinHeight"" Value=""10""/>
      <Setter Property=""Template"">
        <Setter.Value>
          <ControlTemplate TargetType=""ScrollBar"">
            <Border Background=""{{TemplateBinding Background}}"" Padding=""2"">
              <Track x:Name=""PART_Track"" IsDirectionReversed=""False"">
                <Track.DecreaseRepeatButton><RepeatButton Style=""{{StaticResource FlScrollPage}}"" Command=""ScrollBar.PageLeftCommand""/></Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton><RepeatButton Style=""{{StaticResource FlScrollPage}}"" Command=""ScrollBar.PageRightCommand""/></Track.IncreaseRepeatButton>
                <Track.Thumb><Thumb Style=""{{StaticResource FlScrollThumb}}""/></Track.Thumb>
              </Track>
            </Border>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Trigger>
  </Style.Triggers>
</Style>";

        // Context menus (flat, no submenus)
        yield return $@"
<Style TargetType=""ContextMenu"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""FontSize"" Value=""{MenuText}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ContextMenu"">
        <Border Background=""{C("Bg2")}"" BorderBrush=""{C("Line")}"" BorderThickness=""1"" CornerRadius=""6"" Padding=""4"">
          <ScrollViewer VerticalScrollBarVisibility=""Auto"" Focusable=""False""><StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Cycle""/></ScrollViewer>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""MenuItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""MenuItem"">
        <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""4"" Padding=""8,5"" MinWidth=""220"">
          <Grid>
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width=""26""/>
              <ColumnDefinition Width=""*""/>
              <ColumnDefinition Width=""Auto""/>
              <ColumnDefinition Width=""14""/>
            </Grid.ColumnDefinitions>
            <ContentPresenter Grid.Column=""0"" ContentSource=""Icon"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""/>
            <ContentPresenter Grid.Column=""1"" ContentSource=""Header"" RecognizesAccessKey=""True"" VerticalAlignment=""Center""/>
            <TextBlock Grid.Column=""2"" Text=""{{TemplateBinding InputGestureText}}"" Foreground=""{C("Fg3")}"" Margin=""24,0,0,0"" VerticalAlignment=""Center""/>
            <Path x:Name=""Arrow"" Grid.Column=""3"" Data=""M0,0 L4,4 L0,8"" Stroke=""{C("Fg2")}"" StrokeThickness=""1.4"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
            <Popup x:Name=""PART_Popup"" Placement=""Right"" HorizontalOffset=""10"" VerticalOffset=""-9"" IsOpen=""{{TemplateBinding IsSubmenuOpen}}""
                   AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""None"">
              <Border Background=""{C("Bg2")}"" BorderBrush=""{C("Line")}"" BorderThickness=""1"" CornerRadius=""6"" Padding=""4"">
                <ScrollViewer VerticalScrollBarVisibility=""Auto"" MaxHeight=""640"">
                  <StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Cycle"" Grid.IsSharedSizeScope=""True""/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""Role"" Value=""SubmenuHeader""><Setter TargetName=""Arrow"" Property=""Visibility"" Value=""Visible""/></Trigger>
          <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsSubmenuOpen"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.4""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style x:Key=""{{x:Static MenuItem.SeparatorStyleKey}}"" TargetType=""Separator"">
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""Separator""><Border Height=""1"" Background=""{C("Line")}"" Margin=""6,4""/></ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Tooltips
        yield return $@"
<Style TargetType=""ToolTip"">{SystemText(SystemFonts.StatusFontSize)}
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Background"" Value=""{C("Bg3")}""/>
  <Setter Property=""BorderBrush"" Value=""{C("Line")}""/>
  <Setter Property=""Padding"" Value=""8,5""/>
</Style>";

        // Combo boxes (non-editable)
        yield return $@"
<Style x:Key=""FlComboToggle"" TargetType=""ToggleButton"">
  <Setter Property=""Focusable"" Value=""False""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ToggleButton"">
        <Border x:Name=""Bd"" Background=""{C("Bg3")}"" BorderBrush=""{C("Line")}"" BorderThickness=""1"" CornerRadius=""4"">
          <Path HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,9,0"" Data=""M0,0 L4,4 L8,0"" Stroke=""{C("Fg2")}"" StrokeThickness=""1.4""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
          <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""ComboBox"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Padding"" Value=""8,4,28,4""/>
  <Setter Property=""MinHeight"" Value=""28""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ComboBox"">
        <Grid>
          <ToggleButton Style=""{{StaticResource FlComboToggle}}"" ClickMode=""Press""
                        IsChecked=""{{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={{RelativeSource TemplatedParent}}}}""/>
          <ContentPresenter x:Name=""Shown"" IsHitTestVisible=""False"" Margin=""{{TemplateBinding Padding}}"" VerticalAlignment=""Center"" HorizontalAlignment=""Left""
                            Content=""{{TemplateBinding SelectionBoxItem}}"" ContentTemplate=""{{TemplateBinding SelectionBoxItemTemplate}}""/>
          <TextBox x:Name=""PART_EditableTextBox"" Style=""{{x:Null}}"" Visibility=""Collapsed"" Margin=""6,1,28,1"" Padding=""0"" VerticalContentAlignment=""Center""
                   Background=""{C("Bg3")}"" BorderThickness=""0"" Foreground=""{{TemplateBinding Foreground}}"" CaretBrush=""{C("Fg1")}"" SelectionBrush=""{C("Accent")}""
                   IsReadOnly=""{{TemplateBinding IsReadOnly}}""/>
          <Popup x:Name=""PART_Popup"" Placement=""Bottom"" IsOpen=""{{TemplateBinding IsDropDownOpen}}"" AllowsTransparency=""True"" Focusable=""False"">
            <Border Background=""{C("Bg2")}"" BorderBrush=""{C("Line")}"" BorderThickness=""1"" CornerRadius=""4"" Padding=""3""
                    MinWidth=""{{Binding ActualWidth, RelativeSource={{RelativeSource TemplatedParent}}}}"" MaxHeight=""{{TemplateBinding MaxDropDownHeight}}"">
              <ScrollViewer VerticalScrollBarVisibility=""Auto""><StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Contained""/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
          <Trigger Property=""IsKeyboardFocusWithin"" Value=""True""><Setter Property=""Foreground"" Value=""{C("Fg1")}""/></Trigger>
          <Trigger Property=""IsEditable"" Value=""True"">
            <Setter Property=""IsTabStop"" Value=""False""/>
            <Setter TargetName=""PART_EditableTextBox"" Property=""Visibility"" Value=""Visible""/>
            <Setter TargetName=""Shown"" Property=""Visibility"" Value=""Collapsed""/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""ComboBoxItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Padding"" Value=""8,5""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ComboBoxItem"">
        <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""3"" Padding=""{{TemplateBinding Padding}}""><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Sel")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Check boxes and radio buttons
        yield return $@"
<Style TargetType=""CheckBox"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""CheckBox"">
        <StackPanel Orientation=""Horizontal"" Background=""Transparent"">
          <Border x:Name=""Box"" Width=""16"" Height=""16"" CornerRadius=""3"" Background=""{C("Bg3")}"" BorderBrush=""{C("Fg3")}"" BorderThickness=""1"" VerticalAlignment=""Center"">
            <Path x:Name=""Mark"" Data=""M3,8 L6.5,11.5 L13,4.5"" Stroke=""{C("CheckMark")}"" StrokeThickness=""1.8"" Visibility=""Collapsed""/>
          </Border>
          <ContentPresenter Margin=""8,0,0,0"" VerticalAlignment=""Center""/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsChecked"" Value=""True"">
            <Setter TargetName=""Mark"" Property=""Visibility"" Value=""Visible""/>
            <Setter TargetName=""Box"" Property=""Background"" Value=""{C("Check")}""/>
            <Setter TargetName=""Box"" Property=""BorderBrush"" Value=""{C("Accent")}""/>
          </Trigger>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Box"" Property=""BorderBrush"" Value=""{C("Accent")}""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Box"" Property=""BorderBrush"" Value=""{C("Accent")}""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""RadioButton"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""RadioButton"">
        <StackPanel Orientation=""Horizontal"" Background=""Transparent"">
          <Grid Width=""16"" Height=""16"" VerticalAlignment=""Center"">
            <Ellipse x:Name=""Ring"" Fill=""{C("Bg3")}"" Stroke=""{C("Fg3")}"" StrokeThickness=""1""/>
            <Ellipse x:Name=""Dot"" Width=""8"" Height=""8"" Fill=""{C("Accent")}"" Visibility=""Collapsed""/>
          </Grid>
          <ContentPresenter Margin=""8,0,0,0"" VerticalAlignment=""Center""/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""Dot"" Property=""Visibility"" Value=""Visible""/><Setter TargetName=""Ring"" Property=""Stroke"" Value=""{C("Accent")}""/></Trigger>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Ring"" Property=""Stroke"" Value=""{C("Accent")}""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Ring"" Property=""Stroke"" Value=""{C("Accent")}""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value=""0.45""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Progress bars (determinate fill, pulsing when indeterminate)
        yield return $@"
<Style TargetType=""ProgressBar"">
  <Setter Property=""Height"" Value=""6""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ProgressBar"">
        <Grid>
          <Border x:Name=""PART_Track"" Background=""{C("Bg3")}"" CornerRadius=""3""/>
          <Border x:Name=""PART_Indicator"" Background=""{C("Accent")}"" CornerRadius=""3"" HorizontalAlignment=""Left""/>
          <Border x:Name=""Pulse"" Background=""{C("Accent")}"" CornerRadius=""3"" Opacity=""0"" Visibility=""Collapsed""/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsIndeterminate"" Value=""True"">
            <Setter TargetName=""PART_Indicator"" Property=""Visibility"" Value=""Collapsed""/>
            <Setter TargetName=""Pulse"" Property=""Visibility"" Value=""Visible""/>
            <Trigger.EnterActions>
              <BeginStoryboard x:Name=""PulseSb"">
                <Storyboard RepeatBehavior=""Forever"" AutoReverse=""True"">
                  <DoubleAnimation Storyboard.TargetName=""Pulse"" Storyboard.TargetProperty=""Opacity"" From=""0.15"" To=""0.85"" Duration=""0:0:0.8""/>
                </Storyboard>
              </BeginStoryboard>
            </Trigger.EnterActions>
            <Trigger.ExitActions><StopStoryboard BeginStoryboardName=""PulseSb""/></Trigger.ExitActions>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Sliders (seek / volume)
        yield return $@"
<Style x:Key=""FlSliderDecrease"" TargetType=""RepeatButton"">
  <Setter Property=""Focusable"" Value=""False""/>
  <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""RepeatButton""><Border Height=""4"" CornerRadius=""2"" Background=""{C("Accent")}""/></ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key=""FlSliderIncrease"" TargetType=""RepeatButton"">
  <Setter Property=""Focusable"" Value=""False""/>
  <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""RepeatButton""><Border Height=""4"" CornerRadius=""2"" Background=""{C("Bg3")}""/></ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType=""Slider"">
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""IsMoveToPointEnabled"" Value=""True""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""Slider"">
        <Grid Background=""Transparent"" MinHeight=""18"">
          <Track x:Name=""PART_Track"" VerticalAlignment=""Center"">
            <Track.DecreaseRepeatButton><RepeatButton Style=""{{StaticResource FlSliderDecrease}}"" Command=""Slider.DecreaseLarge""/></Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton><RepeatButton Style=""{{StaticResource FlSliderIncrease}}"" Command=""Slider.IncreaseLarge""/></Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template><ControlTemplate TargetType=""Thumb""><Ellipse x:Name=""E"" Width=""12"" Height=""12"" Fill=""{C("Fg1")}""/>
                  <ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""E"" Property=""Fill"" Value=""{C("Accent")}""/></Trigger></ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Tabs (tool windows)
        yield return $@"
<Style TargetType=""TabControl"">
  <Setter Property=""Background"" Value=""{C("Bg1")}""/>
  <Setter Property=""BorderThickness"" Value=""0""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""TabControl"">
        <DockPanel>
          <Border DockPanel.Dock=""Top"" BorderBrush=""{C("Line")}"" BorderThickness=""0,0,0,1"">
            <StackPanel IsItemsHost=""True"" Orientation=""Horizontal""/>
          </Border>
          <ContentPresenter ContentSource=""SelectedContent"" Margin=""0,6,0,0""/>
        </DockPanel>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""TabItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg2")}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""TabItem"">
        <Border x:Name=""Bd"" Padding=""14,6"" Margin=""0,0,2,0"" BorderThickness=""0,0,0,2"" BorderBrush=""Transparent"" Background=""Transparent"" Cursor=""Hand"">
          <ContentPresenter ContentSource=""Header""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsSelected"" Value=""True"">
            <Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/>
            <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
          </Trigger>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // Settings: categories in a list on the left, or in one row on top when there is little room
        yield return $@"
<Style x:Key=""FlSettingsTab"" TargetType=""TabItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""TabItem"">
        <Border x:Name=""Bd"" Padding=""12,7"" Margin=""0,1"" CornerRadius=""{Metrics.Now.ControlRadius}"" BorderThickness=""1"" BorderBrush=""Transparent"" Background=""Transparent"" Cursor=""Hand"">
          <ContentPresenter ContentSource=""Header"" HorizontalAlignment=""Left""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Sel")}""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<ControlTemplate x:Key=""FlSettingsWide"" TargetType=""TabControl"">
  <DockPanel>
    <Border DockPanel.Dock=""Left"" Width=""190"" BorderBrush=""{C("Line")}"" BorderThickness=""0,0,1,0"" Padding=""8,8"">
      <ScrollViewer VerticalScrollBarVisibility=""Auto"" Focusable=""False""><StackPanel IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Contained"" KeyboardNavigation.TabNavigation=""Once""/></ScrollViewer>
    </Border>
    <ContentPresenter ContentSource=""SelectedContent""/>
  </DockPanel>
</ControlTemplate>
<ControlTemplate x:Key=""FlSettingsNarrow"" TargetType=""TabControl"">
  <DockPanel>
    <Border DockPanel.Dock=""Top"" BorderBrush=""{C("Line")}"" BorderThickness=""0,0,0,1"" Padding=""8,4"">
      <ScrollViewer HorizontalScrollBarVisibility=""Auto"" VerticalScrollBarVisibility=""Disabled"" Focusable=""False""><StackPanel Orientation=""Horizontal"" IsItemsHost=""True"" KeyboardNavigation.DirectionalNavigation=""Contained"" KeyboardNavigation.TabNavigation=""Once""/></ScrollViewer>
    </Border>
    <ContentPresenter ContentSource=""SelectedContent""/>
  </DockPanel>
</ControlTemplate>";

        // Settings: choices as cards
        yield return $@"
<Style x:Key=""FlCardFocus""><Setter Property=""Control.Template""><Setter.Value><ControlTemplate>
  <Rectangle Margin=""-3"" RadiusX=""12"" RadiusY=""12"" Stroke=""{C("Fg1")}"" StrokeThickness=""1.5""/>
</ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key=""FlChoiceCards"" TargetType=""ListBox"">
  <Setter Property=""KeyboardNavigation.TabNavigation"" Value=""Once""/>
  <Setter Property=""KeyboardNavigation.DirectionalNavigation"" Value=""Contained""/>
  <Setter Property=""Margin"" Value=""0,2,0,6""/>
  <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ListBox""><ItemsPresenter/></ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key=""FlChoiceCard"" TargetType=""ListBoxItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""Cursor"" Value=""Hand""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{StaticResource FlCardFocus}}""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ListBoxItem"">
        <Border x:Name=""Bd"" Background=""{C("Bg2")}"" BorderBrush=""{C("Line")}"" BorderThickness=""2"" CornerRadius=""10"" Padding=""7,7,7,8"">
          <DockPanel>
            <DockPanel DockPanel.Dock=""Bottom"" Margin=""3,8,3,0"">
              <Grid Width=""14"" Height=""14"" VerticalAlignment=""Center"" DockPanel.Dock=""Left"">
                <Ellipse x:Name=""Ring"" Stroke=""{C("Fg3")}"" StrokeThickness=""1.5""/>
                <Ellipse x:Name=""Dot"" Width=""8"" Height=""8"" Fill=""{C("Accent")}"" Visibility=""Collapsed""/>
              </Grid>
              <TextBlock x:Name=""Name"" Text=""{{Binding Label, RelativeSource={{RelativeSource TemplatedParent}}}}"" Margin=""8,0,0,0"" VerticalAlignment=""Center"" TextWrapping=""Wrap""/>
            </DockPanel>
            <ContentPresenter VerticalAlignment=""Top""/>
          </DockPanel>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
          <Trigger Property=""IsSelected"" Value=""True"">
            <Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/>
            <Setter TargetName=""Ring"" Property=""Stroke"" Value=""{C("Accent")}""/>
            <Setter TargetName=""Dot"" Property=""Visibility"" Value=""Visible""/>
            <Setter TargetName=""Name"" Property=""FontWeight"" Value=""SemiBold""/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // List boxes (used by tool windows)
        yield return $@"
<Style TargetType=""ListBox"">
  <Setter Property=""Background"" Value=""{C("Bg1")}""/>
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""BorderBrush"" Value=""{C("Line")}""/>
  <Setter Property=""BorderThickness"" Value=""1""/>
</Style>
<Style TargetType=""ListBoxItem"">
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""ListBoxItem"">
        <Border x:Name=""Bd"" Background=""Transparent"" CornerRadius=""3"" Padding=""6,4"" BorderThickness=""1"" BorderBrush=""Transparent"">
          <ContentPresenter HorizontalAlignment=""{{TemplateBinding HorizontalContentAlignment}}""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Hover")}""/></Trigger>
          <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Bd"" Property=""Background"" Value=""{C("Sel")}""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Fg3")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType=""PasswordBox"">
  <Setter Property=""Background"" Value=""{C("Bg3")}""/>
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""BorderBrush"" Value=""{C("Line")}""/>
  <Setter Property=""CaretBrush"" Value=""{C("Fg1")}""/>
  <Setter Property=""Padding"" Value=""6,4""/>
  <Setter Property=""Template"">
    <Setter.Value>
      <ControlTemplate TargetType=""PasswordBox"">
        <Border x:Name=""Bd"" Background=""{{TemplateBinding Background}}"" BorderBrush=""{{TemplateBinding BorderBrush}}"" BorderThickness=""1"" CornerRadius=""4"">
          <ScrollViewer x:Name=""PART_ContentHost"" Margin=""{{TemplateBinding Padding}}"" VerticalAlignment=""Center""/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Bd"" Property=""BorderBrush"" Value=""{C("Accent")}""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        // List view itself
        yield return $@"
<Style TargetType=""ListView"">
  <Setter Property=""FocusVisualStyle"" Value=""{{x:Null}}""/>
  <Setter Property=""Background"" Value=""{C("Bg1")}""/>
  <Setter Property=""Foreground"" Value=""{C("Fg1")}""/>
  <Setter Property=""BorderThickness"" Value=""0""/>
</Style>
<Style TargetType=""GridSplitter"">
  <Setter Property=""Background"" Value=""{C("Line")}""/>
</Style>";
    }

    // ---------------- helpers for building UI in code ----------------

    public static TextBlock Icon(string glyph, double size = 14, string brush = "Fg1") => new()
    {
        Text = glyph,
        FontFamily = new FontFamily(IconFont),
        FontSize = size,
        Foreground = Brush(brush),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Icon + optional label button.</summary>
    public static Button SmallButton(string glyph, string label, string tooltip)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(Icon(glyph, 14));
        if (!string.IsNullOrEmpty(label))
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Brush("Fg1") });
        return new Button { Content = panel, ToolTip = tooltip, Margin = new Thickness(1, 0, 1, 0), Padding = new Thickness(8, 5, 8, 5), Focusable = false };
    }

    public static void SetButtonText(Button b, string text)
    {
        if (b.Content is StackPanel p && p.Children.Count > 1 && p.Children[1] is TextBlock t) t.Text = text;
    }

    /// <summary>A menu item that opens a submenu.</summary>
    public static MenuItem SubMenu(string header, string? glyph, IEnumerable<object> items, bool enabled = true)
    {
        var mi = new MenuItem { Header = header, IsEnabled = enabled };
        if (glyph != null) mi.Icon = Icon(glyph, 13, "Fg2");
        foreach (var i in items) mi.Items.Add(i);
        return mi;
    }

    /// <summary>Menu item showing an image (e.g. a file-type icon from the shell) instead of a glyph.</summary>
    public static MenuItem ImageMenuItem(string header, ImageSource? image, Action onClick, string? gesture = null, bool enabled = true)
    {
        var mi = new MenuItem { Header = header, IsEnabled = enabled };
        if (image != null)
            mi.Icon = new System.Windows.Controls.Image { Source = image, Width = 16, Height = 16, Stretch = Stretch.Uniform };
        if (gesture != null) mi.InputGestureText = gesture;
        mi.Click += (_, _) => onClick();
        return mi;
    }

    public static MenuItem MenuItem(string header, string? glyph, Action onClick, string? gesture = null, bool enabled = true)
    {
        var mi = new MenuItem { Header = header, IsEnabled = enabled };
        if (glyph != null) mi.Icon = Icon(glyph, 13, "Fg2");
        if (gesture != null) mi.InputGestureText = gesture;
        mi.Click += (_, _) => onClick();
        return mi;
    }
}

/// <summary>For elements with more to do than new colours when the theme, colour or density changes while they are open.</summary>
internal interface ILookChanged
{
    void LookChanged();
}
