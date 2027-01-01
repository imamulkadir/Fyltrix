using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>The cards in Settings, the text size, and the width of the sidebar as a setting.</summary>
[Collection("UI")]
public class ChoiceCardsTests
{
    private static void WithSettings(Action<TempDir, MainWindow, SettingsPage> check)
    {
        using var t = new TempDir();
        t.File("Budget 2027.xlsx", "x"); t.File("b.txt", "x"); t.Dir("Work");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.Theme = ThemeMode.Dark);
            w.AnimationsEnabled = () => false;
            try
            {
                var page = w.OpenSettings(null);
                Sta.DoEvents(150);
                check(t, w, page);
            }
            finally
            {
                if (w.SettingsTab is { } open) open.CloseWithoutAsking = true;
                w.Close();
                Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
            }
        });
    }

    private static ChoiceCards[] All(SettingsPage p) => new[] { p.ThemeChoice, p.ColourChoice, p.DensityChoice, p.TextSizeChoice, p.FolderIconChoice, p.DriveLookChoice, p.SidebarIconChoice, p.SidebarWidthChoice, p.DefaultView };
    private static void Show(SettingsPage p, string category) { p.Tabs.SelectedItem = p.Tabs.Items.OfType<TabItem>().Single(t => (string)t.Header == category); Sta.DoEvents(80); }

    [Fact]
    public void Every_card_has_a_picture_and_a_name_for_screen_readers() => WithSettings((t, w, page) =>
    {
        foreach (var cards in All(page))
        {
            Assert.NotEmpty(AutomationProperties.GetName(cards));
            foreach (ChoiceCard card in cards.Items)
            {
                Assert.Equal(card.Label, AutomationProperties.GetName(card));
                var sample = Assert.IsType<ChoiceSample>(card.Content);
                Assert.NotNull(sample.Child);
                Assert.Null(UIElementAutomationPeer.CreatePeerForElement(sample).GetChildren()); // file names in the picture are not read out
            }
            Assert.IsType<ChoiceCard>(cards.SelectedItem);
        }
        Assert.Equal(new[] { "Light", "Dark", "Same as Windows" }, page.ThemeChoice.Items.Cast<ChoiceCard>().Select(c => c.Label));
        Assert.Equal(new[] { "Small", "Normal", "Large" }, page.TextSizeChoice.Items.Cast<ChoiceCard>().Select(c => c.Label));
        Assert.Empty(page.UnsavedChanges);
    });

    [Fact]
    public void A_card_is_always_chosen_and_the_search_knows_names_but_not_pictures() => WithSettings((t, w, page) =>
    {
        page.ColourChoice.SelectedIndex = 1;
        page.ColourChoice.SelectedItem = null; // Ctrl+click on the chosen card
        Assert.Equal(1, page.ColourChoice.SelectedIndex);

        page.Search("amber");
        Assert.True(page.Tabs.Items.OfType<TabItem>().Single(i => i.IsVisible).Header is "Appearance");
        page.Search("harbour"); // a file name on a card
        Assert.NotNull(page.NoMatchText);
        page.Search("text size");
        Assert.Null(page.NoMatchText);
        Sta.DoEvents(50);
        Assert.True(page.TextSizeChoice.IsVisible);
        Assert.False(page.ThemeChoice.IsVisible);
        page.Search("");
    });

    [Fact]
    public void Arrow_keys_choose_and_cards_wrap_in_a_narrow_window() => WithSettings((t, w, page) =>
    {
        var cards = page.ThemeChoice;
        double Top(int i) => ((ChoiceCard)cards.Items[i]).TranslatePoint(default, cards).Y;
        Assert.Equal(Top(0), Top(2)); // three next to each other
        Assert.Equal(((ChoiceCard)cards.Items[0]).ActualWidth, ((ChoiceCard)cards.Items[2]).ActualWidth);
        ((ChoiceCard)cards.SelectedItem).Focus();
        Sta.WaitUntil(() => ((ChoiceCard)cards.Items[1]).IsKeyboardFocused, "card focused");
        var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(cards)!, 0, Key.Left) { RoutedEvent = Keyboard.KeyDownEvent };
        ((ChoiceCard)cards.SelectedItem).RaiseEvent(e);
        Assert.Equal(0, cards.SelectedIndex);
        Sta.WaitUntil(() => Theme.IsLight, "light at once");

        w.Width = 540;
        Sta.DoEvents(150);
        foreach (var name in new[] { "Appearance", "Sidebar", "Views" })
        {
            Show(page, name);
            foreach (var list in All(page).Where(c => c.IsVisible))
                foreach (ChoiceCard card in list.Items)
                {
                    double right = card.TranslatePoint(new Point(card.ActualWidth, 0), page).X;
                    Assert.True(right <= page.ActualWidth, $"{name}, {card.Label}: {right} of {page.ActualWidth}");
                }
            Sta.Render(w, "cards-narrow-" + name);
        }
    });

    [Fact]
    public void Pictures_have_the_colours_and_sizes_of_the_window_and_follow_changes() => WithSettings((t, w, page) =>
    {
        List<double> Heights(ChoiceCards cards, int i) => VisualTree.FindDescendants<Border>((ChoiceCard)cards.Items[i]).Where(b => !double.IsNaN(b.Height)).Select(b => b.Height).ToList();
        foreach (var (density, i) in new[] { (Density.Compact, 0), (Density.Medium, 1), (Density.Large, 2) })
        {
            var m = Metrics.For(density, TextSize.Normal);
            var heights = Heights(page.DensityChoice, i);
            Assert.Contains(m.TitleBarHeight, heights);
            Assert.Contains(m.FieldHeight, heights);
            Assert.Contains(m.FileRowHeight, heights);
        }
        HashSet<Color> Colours(ChoiceCards cards, int i) => VisualTree.FindDescendants<Border>(((ChoiceSample)((ChoiceCard)cards.Items[i]).Content)).Select(b => b.Background).OfType<SolidColorBrush>().Select(b => b.Color).ToHashSet();
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        Assert.Contains(C(Theme.Palette(true, ThemeColour.Blue)["Sel"]), Colours(page.ThemeChoice, 0));
        Assert.Contains(C(Theme.Palette(false, ThemeColour.Amber)["Sel"]), Colours(page.ColourChoice, 2));

        page.ColourChoice.SelectedIndex = 2;
        page.ThemeChoice.SelectedIndex = 0;
        Sta.WaitUntil(() => Theme.IsLight && Theme.Colour == ThemeColour.Amber, "shown");
        Sta.DoEvents(80);
        Assert.Contains(C(Theme.Palette(true, ThemeColour.Amber)["Sel"]), Colours(page.ThemeChoice, 0)); // the theme cards in the chosen colour
        Assert.Contains(C(Theme.Palette(true, ThemeColour.Green)["Sel"]), Colours(page.ColourChoice, 1)); // the colour cards in the chosen theme
    });

    [Fact]
    public void Text_size_shows_at_once_is_dropped_on_discard_and_kept_on_apply() => WithSettings((t, w, page) =>
    {
        Assert.Equal(13, w.FontSize);
        var normal = new ContextMenu();
        normal.BeginInit(); normal.EndInit();
        Assert.Equal(14, normal.FontSize); // the owner's choice for menus
        page.TextSizeChoice.SelectedIndex = 2;
        Sta.WaitUntil(() => w.FontSize == 15, "large text");
        Assert.Contains("Text size: Normal \u2192 Large", page.UnsavedChanges);
        Assert.Equal(TextSize.Normal, AppSettings.Load().TextSize); // nothing kept yet
        Assert.Equal(15, (double)page.GetValue(System.Windows.Documents.TextElement.FontSizeProperty));
        var menu = new ContextMenu();
        menu.BeginInit(); menu.EndInit(); // finds its style
        Assert.Equal(16, menu.FontSize);
        page.CloseWithoutAsking = true;
        page.Close();
        Sta.WaitUntil(() => w.FontSize == 13, "back to normal");

        page = w.OpenSettings(null);
        page.TextSizeChoice.SelectedIndex = 2;
        Assert.True(page.TrySave());
        Assert.Equal(TextSize.Large, AppSettings.Load().TextSize);
        Sta.DoEvents(100);
        page.ResetPage("Appearance");
        Assert.Contains("Text size: Large \u2192 Normal", page.UnsavedChanges);
        page.CloseWithoutAsking = true;
        page.Close();
        Sta.WaitUntil(() => w.FontSize == 15, "applied text size again");
    });

    [Fact]
    public void Large_text_fits_rows_columns_and_thumbnails()
    {
        using var t = new TempDir();
        t.File("A rather long name for a file that wraps.txt", "x"); t.File("b.txt", "x");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                double Column(string name) => ((GridView)w.View!.List.View).Columns.Single(c => (c.Header as GridViewColumnHeader)?.Tag?.ToString() == name).Width;
                double before = Column("Modified");
                Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact, TextSize.Large);
                Sta.DoEvents(100);
                Assert.True(Column("Modified") > before);
                foreach (var text in VisualTree.FindDescendants<TextBlock>(w.View!.List).Where(x => x.IsVisible && x.Text.Length > 0 && x.Text.Contains(':')))
                    Assert.True(Natural(text) <= text.ActualWidth + 1, $"'{text.Text}' is cut off");
                Sta.Render(w, "text-large-compact");
                Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
                Assert.Equal(before, Column("Modified"), 1.0);

                w.View.SetViewMode(ViewMode.Tiles, 96);
                Sta.DoEvents(100);
                Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Medium, TextSize.Large);
                Sta.WaitUntil(() => VisualTree.FindDescendants<TextBlock>(w.View.List).Any(x => x.Text == "b.txt" && x.FontSize > 14), "large names under thumbnails");
                var name = VisualTree.FindDescendants<TextBlock>(w.View.List).First(x => x.Text.StartsWith("A rather"));
                Assert.True(name.ActualHeight >= 2 * name.FontSize * 1.3 - 1, "two whole lines");
                Sta.Render(w, "text-large-tiles");
            }
            finally { w.Close(); Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact); }
        });
    }

    private static double Natural(TextBlock t)
    {
        var copy = new TextBlock { Text = t.Text, FontSize = t.FontSize, FontFamily = t.FontFamily, FontWeight = t.FontWeight };
        copy.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return copy.DesiredSize.Width;
    }

    [Fact]
    public void Sidebar_width_is_a_setting_and_its_own_button_still_applies_at_once() => WithSettings((t, w, page) =>
    {
        Show(page, "Sidebar");
        page.SidebarWidthChoice.SelectedIndex = 1;
        Sta.WaitUntil(() => w.SidebarColumnWidth == Metrics.Now.RailWidth, "collapsed at once");
        Assert.False(AppSettings.Load().SidebarCollapsed);
        w.ToggleSidebar(); // opened with the button: applies at once, and is what Settings shows
        Assert.False(w.Settings.SidebarCollapsed);
        Assert.Equal(0, page.SidebarWidthChoice.SelectedIndex);
        Assert.Empty(page.UnsavedChanges);
        w.ToggleSidebar();
        Assert.True(AppSettings.Load().SidebarCollapsed);
        Assert.Equal(1, page.SidebarWidthChoice.SelectedIndex);
        Assert.Empty(page.UnsavedChanges);
        w.ToggleSidebar();

        page.SidebarWidthChoice.SelectedIndex = 1;
        Sta.WaitUntil(() => w.SidebarColumnWidth == Metrics.Now.RailWidth, "collapsed again");
        page.CloseWithoutAsking = true;
        page.Close();
        Sta.WaitUntil(() => w.SidebarColumnWidth > Metrics.Now.SidebarMinWidth, "open again: discarded");
        Assert.False(AppSettings.Load().SidebarCollapsed);
    });

    [Fact]
    public void Settings_of_an_older_version_get_normal_text()
    {
        using var t = new TempDir();
        AppSettings.Folder = t.Dir("s");
        string file = Path.Combine(AppSettings.Folder, "settings.json");
        foreach (var (number, size) in new[] { (0, Density.Medium), (2, Density.Large), (1, Density.Compact) }) // the sizes chosen in older versions stay
        {
            File.WriteAllText(file, "{\"Density\":" + number + "}"); Assert.Equal(size, AppSettings.Load().Density);
        }
        Assert.Equal(TextSize.Normal, AppSettings.Load().TextSize);
        Assert.Equal(13, Metrics.For(Density.Compact, TextSize.Normal).TextBody);
    }

    [Theory]
    [InlineData(ThemeMode.Dark, ThemeColour.Blue, Density.Medium, TextSize.Normal)]
    [InlineData(ThemeMode.Light, ThemeColour.Green, Density.Large, TextSize.Large)]
    [InlineData(ThemeMode.Dark, ThemeColour.Amber, Density.Compact, TextSize.Small)]
    public void Pages_with_cards_can_be_looked_at(ThemeMode mode, ThemeColour colour, Density density, TextSize text) => WithSettings((t, w, page) =>
    {
        Theme.Change(Application.Current, mode, colour, density, text);
        foreach (var name in new[] { "Appearance", "Sidebar", "Views" })
        {
            Show(page, name);
            Sta.DoEvents(name == "Sidebar" ? 600 : 100);
            Sta.Render(w, $"cards-{mode}-{colour}-{name}");
            if (name == "Appearance") Sta.Render(w, $"cards-{mode}-{colour}-{name}-150", 1.5);
        }
    });
}
