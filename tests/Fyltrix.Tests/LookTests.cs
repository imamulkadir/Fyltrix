using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>The colours (blue, green, amber; each dark and light), the sizes, and the tab close button.</summary>
[Collection("UI")]
public class LookTests
{
    private static readonly ThemeMode[] Modes = { ThemeMode.Dark, ThemeMode.Light };

    private static double Luminance(Color c)
    {
        static double F(byte v) { double x = v / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
        return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B);
    }

    /// <summary>What a see-through colour looks like on a background.</summary>
    private static Color Over(Color top, Color back)
    {
        byte Mix(byte t, byte b) => (byte)Math.Round((t * top.A + b * (255 - top.A)) / 255.0);
        return Color.FromRgb(Mix(top.R, back.R), Mix(top.G, back.G), Mix(top.B, back.B));
    }

    private static double Contrast(Color text, Color back)
    {
        double x = Luminance(Over(text, back)), y = Luminance(back);
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    [Fact]
    public void Every_colour_in_dark_and_light_is_complete_and_readable()
    {
        var problems = new List<string>();
        try
        {
            Theme.Use(ThemeMode.Dark);
            var keys = Theme.Colors.Keys.ToHashSet();
            foreach (var mode in Modes)
                foreach (var colour in Enum.GetValues<ThemeColour>())
                {
                    Theme.Use(mode, colour);
                    Assert.True(keys.SetEquals(Theme.Colors.Keys));
                    void Need(double least, string[] texts, params string[] backs)
                    {
                        foreach (var text in texts)
                            foreach (var back in backs)
                            {
                                var c = Contrast(Theme.Brush(text).Color, Theme.Brush(back).Color);
                                if (c < least) problems.Add($"{mode} {colour}: {text} on {back} is {c:0.00}, needs {least}");
                            }
                    }
                    Need(4.5, new[] { "Fg1" }, "Bg0", "Bg1", "Bg2", "Bg3", "Hover", "Sel", "SelInactive", "Strip");
                    Need(4.5, new[] { "Fg2" }, "Bg0", "Bg1", "Bg2", "Strip");
                    Need(4.5, new[] { "FgCell" }, "Bg1", "Hover", "Sel", "SelInactive");
                    Need(4.5, new[] { "Accent" }, "Bg1");
                    Need(3, new[] { "Fg3" }, "Bg0", "Bg1");
                    Need(3, Theme.Colors.Keys.Where(k => k.StartsWith("Icon") || k is "Accent" or "Danger" or "Star" or "Ok").ToArray(), "Bg0", "Bg1", "Sel");
                }
        }
        finally { Theme.Use(ThemeMode.Dark); }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void Blue_is_the_default_and_each_colour_has_its_own_accent()
    {
        try
        {
            Assert.Equal((ThemeColour.Blue, Density.Default), (new AppSettings().Colour, new AppSettings().Density));
            foreach (var mode in Modes)
            {
                var accents = Enum.GetValues<ThemeColour>().Select(c => { Theme.Use(mode, c); return Theme.Colors["Accent"]; }).ToList();
                Assert.Equal(3, accents.Distinct().Count());
                Theme.Use(mode);
                Assert.Equal(accents[0], Theme.Colors["Accent"]);
            }
        }
        finally { Theme.Use(ThemeMode.Dark); }
    }

    [Fact]
    public void Colour_and_size_are_chosen_in_Settings_and_saved()
    {
        using var t = new TempDir();
        t.File("a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                var dialog = new SettingsWindow(w, w.Settings, templates: new List<Core.Templates.FileTemplate>(), host: w.SettingsHostFor());
                Assert.Equal(0, dialog.ColourChoice.SelectedIndex);
                Assert.Equal(1, dialog.DensityChoice.SelectedIndex);
                dialog.ColourChoice.SelectedIndex = 2;
                dialog.DensityChoice.SelectedIndex = 0;
                Assert.True(dialog.TrySave());
                dialog.Close();
                var saved = AppSettings.Load();
                Assert.Equal((ThemeColour.Amber, Density.Compact), (saved.Colour, saved.Density));
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Sizes_change_the_height_of_rows_and_bars()
    {
        using var t = new TempDir();
        t.File("a.txt");
        Sta.Run(() =>
        {
            var heights = new List<(double File, double Sidebar, double Title)>();
            try
            {
                foreach (var density in new[] { Density.Compact, Density.Default, Density.Comfortable })
                {
                    Metrics.Use(density); // as App does at startup
                    Theme.Apply(Application.Current);
                    var w = MainWindowUiTests.OpenWindow(t, t.Path);
                    try
                    {
                        Sta.DoEvents(200);
                        var file = VisualTree.FindDescendants<ListViewItem>(w.View!).First();
                        heights.Add((file.ActualHeight, w.SidebarRowElements.First().ActualHeight, MainWindow.TitleBarHeight));
                        Sta.Render(w, "size-" + density.ToString().ToLowerInvariant());
                    }
                    finally { w.Close(); }
                }
            }
            finally
            {
                Metrics.Use(Density.Default);
                Theme.Apply(Application.Current);
            }
            for (int i = 1; i < 3; i++)
            {
                Assert.True(heights[i].File >= heights[i - 1].File + 6, $"file rows: {string.Join(", ", heights)}");
                Assert.True(heights[i].Sidebar >= heights[i - 1].Sidebar + 3, $"sidebar rows: {string.Join(", ", heights)}");
                Assert.True(heights[i].Title > heights[i - 1].Title);
            }
        });
    }

    [Fact]
    public void Tab_close_button_is_clearly_marked_under_the_pointer()
    {
        using var t = new TempDir();
        t.File("a.txt");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path);
            try
            {
                Sta.DoEvents(200);
                var close = VisualTree.FindDescendants<Button>(w).First(b => AutomationProperties.GetName(b) == "Close tab");
                Assert.True(close.ActualWidth >= 22 && close.ActualHeight >= 22, $"{close.ActualWidth} x {close.ActualHeight}");
                var hover = close.Template.Triggers.OfType<Trigger>().Single(x => x.Property == UIElement.IsMouseOverProperty);
                var box = ((SolidColorBrush)hover.Setters.OfType<Setter>().Single(s => s.Property == Border.BackgroundProperty).Value).Color;
                // visible on the active tab, and on the box an inactive tab gets under the pointer
                foreach (var back in new[] { "Bg1", "Hover" })
                    Assert.True(Contrast(box, Theme.Brush(back).Color) >= 1.4, $"on {back}: {Contrast(box, Theme.Brush(back).Color):0.00}");

                ((Border)close.Template.FindName("Bd", close)).Background = new SolidColorBrush(box); // as under the pointer
                close.Foreground = Theme.Brush("Fg1");
                Sta.DoEvents(50);
                Sta.Render(w, "tab-close-hover", 2);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void Previews_use_the_chosen_colour()
    {
        using var t = new TempDir();
        t.File("note.txt", "hello preview");
        Sta.Run(() =>
        {
            try
            {
                Theme.Use(ThemeMode.Dark, ThemeColour.Amber);
                var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.PreviewVisible = true);
                try
                {
                    Sta.WaitUntil(() => w.PreviewForTest.IsReady, "preview engine", 30000);
                    w.View!.SelectPaths(new[] { t["note.txt"] });
                    Sta.WaitUntil(() =>
                    {
                        var task = w.PreviewForTest.Web.CoreWebView2.ExecuteScriptAsync(
                            "(document.body?.innerText.includes('hello preview') ? getComputedStyle(document.documentElement).getPropertyValue('--accent') : '')");
                        while (!task.IsCompleted) Sta.DoEvents(10);
                        return task.Result.Contains(Theme.Colors["Accent"], StringComparison.OrdinalIgnoreCase);
                    }, "the preview page has the amber accent", 30000);

                    // changed while the page is open: new colours in the same page, not a reload
                    string Run(string script)
                    {
                        var task = w.PreviewForTest.Web.CoreWebView2.ExecuteScriptAsync(script);
                        while (!task.IsCompleted) Sta.DoEvents(10);
                        return task.Result;
                    }
                    Run("window.stillHere = 1");
                    Theme.Change(Application.Current, ThemeMode.Light, ThemeColour.Green, Density.Default);
                    Sta.WaitUntil(() => Run("getComputedStyle(document.documentElement).getPropertyValue('--accent')").Contains("#0B7A45", StringComparison.OrdinalIgnoreCase), "green accent", 10000);
                    Assert.Equal("true", Run("matchMedia('(prefers-color-scheme: light)').matches"));
                    Assert.Equal("1", Run("window.stillHere"));
                }
                finally { w.Close(); }
            }
            finally { Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Default); }
        });
    }
}
