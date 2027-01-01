using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Buttons added to the toolbar: each with its own icon, and none there twice.</summary>
[Collection("UI")]
public sealed class ToolbarExtrasTests
{
    private static void With(Action<TempDir, MainWindow> check, Action<AppSettings>? configure = null)
    {
        using var t = new TempDir(); t.File("a.txt"); t.Dir("sub");
        Sta.Run(() => { var w = MainWindowUiTests.OpenWindow(t, t.Path, s => { s.Theme = Core.ThemeMode.Dark; configure?.Invoke(s); }); try { check(t, w); } finally { w.Close(); } });
    }
    private static SettingsPage Page(MainWindow w) => new(w, w.Settings, templates: new List<Core.Templates.FileTemplate>(), host: w.SettingsHostFor());
    private static UIElement Icon(Button b) => ((StackPanel)b.Content).Children[0];

    [Fact]
    public void Every_command_has_an_icon_of_its_own() => With((t, w) =>
    {
        var own = w.ToolbarForTest.Where(b => b.Id != null).Select(b => (b.Element as Button)?.Content).OfType<StackPanel>().Select(p => p.Children[0]).OfType<TextBlock>().Select(x => x.Text).ToHashSet();
        Assert.True(own.Count > 15);
        Assert.Equal(CommandIcons.Glyphs.Count, CommandIcons.Glyphs.Values.Append(CommandIcons.SavedSearch).Append(CommandIcons.Action).Distinct().Count() - 2);
        Assert.Empty(CommandIcons.Glyphs.Where(g => own.Contains(g.Value)).Select(g => g.Key));
        var fonts = Theme.IconFont.Split(',').SelectMany(f => new FontFamily(f.Trim()).GetTypefaces()).Select(f => f.TryGetGlyphTypeface(out var g) ? g : null).OfType<GlyphTypeface>().ToList();
        Assert.All(CommandIcons.Glyphs, g => Assert.True(fonts.Any(f => f.CharacterToGlyphMap.ContainsKey(g.Value[0])), g.Key));

        // whatever is offered here, with a file and with a folder selected, has one
        foreach (var name in new[] { "a.txt", "sub" })
        {
            w.View!.SelectPaths(new[] { t[name] });
            foreach (var id in w.ToolbarCommandChoices()) { var (image, glyph) = CommandIcons.For(id, w.Settings, new List<Core.Templates.FileTemplate>()); Assert.True(image != null || CommandIcons.Glyphs.ContainsKey(id) || id.StartsWith("New "), id); }
        }
        // the other way round: no entry for a command that is gone
        Assert.DoesNotContain(CommandIcons.Glyphs.Keys, ToolbarCommands.HasButton);
    });

    [Fact]
    public void Added_buttons_show_their_icons() => With((t, w) =>
    {
        var buttons = w.ToolbarExtrasForTest.Children.OfType<Button>().ToList(); Assert.Equal(6, buttons.Count);
        Assert.Equal(new[] { "\uE72D", "\uECC8", "\uEB05", "\uE773" }, new[] { 0, 1, 2, 5 }.Select(i => ((TextBlock)Icon(buttons[i])).Text));
        Assert.Same(ShellInfo.Icon(Terminal.CommandPrompt, false), ((Image)Icon(buttons[3])).Source);
        Assert.Same(ShellInfo.Icon(Terminal.WindowsPowerShell, false), ((Image)Icon(buttons[4])).Source);
        Assert.All(buttons, b => Assert.Equal(Visibility.Collapsed, ((StackPanel)b.Content).Children[1].Visibility)); // names only when switched on
        Assert.All(buttons, b => Assert.True(w.ToolbarRowForTest.Shows(b)));
        Sta.Render(w, "toolbar-extras", 1.5);
        w.Width = 560; w.UpdateLayout(); Sta.DoEvents(100);                                                             // no room: in the … menu, with name and icon
        var left = MainWindowUiTests.AllItems(w.BuildMoreMenu()).Single(i => i.Header as string == "Open PowerShell here"); Assert.IsType<Image>(left.Icon);
    }, s => { s.HiddenToolbarButtons = new() { "newfolder", "favourite", "explorer", "terminal", "cut", "copy", "paste", "rename", "delete", "undo", "tools", "quickview", "compare" }; s.ToolbarExtras = new() { "Active shares…", "New tab", "Folder sizes…", "Open Command Prompt here", "Open PowerShell here", "Run saved search: Big" }; });

    [Fact]
    public void A_button_that_is_there_twice_is_taken_out_when_the_settings_are_read()
    {
        using var t = new TempDir(); AppSettings.Folder = t.Dir("s");
        new AppSettings { HiddenToolbarButtons = { "compare" }, ToolbarExtras = new() { "New tab", "Copy", "Open terminal here", "Refresh", "Hide hidden files", "Show hidden files", "Undo: Rename 'x'", "New tab", "Folder sizes…" } }.Save();
        var read = AppSettings.Load();
        Assert.Equal(new[] { "New tab", "Hide hidden files", "Folder sizes…" }, read.ToolbarExtras);
        Assert.DoesNotContain("terminal", read.HiddenToolbarButtons);                                  // its own button was hidden: it comes instead, so the command isn't lost
        Assert.Contains("compare", read.HiddenToolbarButtons); Assert.Contains("newfolder", read.HiddenToolbarButtons); // the others stay hidden
        Assert.True(read.Save()); read = AppSettings.Load(); Assert.Equal(3, read.ToolbarExtras.Count); Assert.DoesNotContain("terminal", read.HiddenToolbarButtons);

        // an older copy that is still running writes one again: it doesn't come back here either
        var old = File.ReadAllText(Path.Combine(AppSettings.Folder, "settings.json")); File.WriteAllText(Path.Combine(AppSettings.Folder, "settings.json"), old.Replace("\"New tab\"", "\"New tab\", \"Copy\""));
        read.TakeOver(); Assert.Equal(3, read.ToolbarExtras.Count);
    }

    [Fact]
    public void Settings_offers_only_what_has_no_button_yet() => With((t, w) =>
    {
        var page = Page(w); var choose = page.ToolbarCommandChoice!; var added = page.ToolbarExtrasList!;
        string[] Offered() => choose.Items.OfType<string>().ToArray();
        Assert.DoesNotContain(Offered(), c => ToolbarCommands.HasButton(c)); Assert.DoesNotContain("New tab", Offered()); Assert.Contains("Folder sizes…", Offered());
        var add = ((Panel)choose.Parent).Children.OfType<Button>().Single();
        choose.SelectedItem = "Folder sizes…"; add.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.Equal(new[] { "New tab", "Folder sizes…" }, added.Items.OfType<string>()); Assert.DoesNotContain("Folder sizes…", Offered());
        add.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Assert.Equal(2, added.Items.Count);  // nothing chosen any more
        added.Items.Remove("New tab"); Assert.Contains("New tab", Offered());                            // removed: offered again
        page.CloseWithoutAsking = true; page.Close();
    }, s => s.ToolbarExtras = new() { "New tab" });
}
