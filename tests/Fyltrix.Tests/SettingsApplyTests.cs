using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Fyltrix.Core;
using Fyltrix.UI;
using Xunit.Abstractions;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>Settings: changes show at once, are kept only by Apply or Save, and closing with changes left asks.</summary>
[Collection("UI")]
public class SettingsApplyTests(ITestOutputHelper output)
{
    /// <summary>A main window with its Settings tab open, off-screen, in a known look that is restored afterwards.</summary>
    private static void WithSettings(Action<MainWindow, SettingsPage> check)
    {
        using var t = new TempDir();
        t.File("report.txt"); t.Dir("Folder");
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t.Path, s => s.Theme = ThemeMode.Dark);
            try
            {
                Assert.True(w.Settings.Save());
                var dialog = w.OpenSettings(null);
                Sta.DoEvents(100);
                try { check(w, dialog); }
                finally { dialog.CloseWithoutAsking = true; dialog.Close(); }
            }
            finally { w.Close(); ResetLook(); }
        });
    }

    private static void ResetLook() => Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact);

    private static CheckBox Box(SettingsPage d, string text) =>
        VisualTree.FindDescendants<CheckBox>(d).First(c => c.Content is TextBlock t && t.Text.StartsWith(text));

    [Fact]
    public void A_change_shows_at_once_but_is_not_saved_and_Discard_takes_it_back()
    {
        WithSettings((w, d) =>
        {
            Assert.Empty(d.UnsavedChanges);
            Assert.False(d.ApplyButton.IsEnabled);
            var bar = w.MaxButton.ActualHeight;
            Assert.Equal("Settings \u2013 Fyltrix", w.Title);

            d.ColourChoice.SelectedIndex = 2;   // Amber
            d.DensityChoice.SelectedIndex = 2;  // Large
            Box(d, "Show file extensions").IsChecked = false;
            Sta.DoEvents(300);

            Assert.Equal("#F2B93B", Theme.Colors["Accent"]);
            Assert.Equal("#FF242424", ((SolidColorBrush)VisualTree.FindDescendants<DockPanel>(w).First(p => p.Height == Metrics.Now.FieldHeight + 12).Background).Color.ToString());
            Assert.True(w.MaxButton.ActualHeight > bar);
            Assert.True(FileItem.HideExtensions);
            Assert.True(d.ApplyButton.IsEnabled);
            Assert.Equal(new[] { "Colour: Blue \u2192 Amber", "Size of rows and bars: Compact \u2192 Large", "Show file extensions: on \u2192 off" }, d.UnsavedChanges);
            Assert.StartsWith("Not applied yet (3)", d.ChangesText);

            // the main window may save its settings at any time (a visited folder, a pane width): the preview must not get in
            Assert.True(w.Settings.Save());
            var saved = AppSettings.Load();
            Assert.Equal((ThemeColour.Blue, Density.Compact, true), (saved.Colour, saved.Density, saved.ShowExtensions));

            IReadOnlyList<string>? asked = null;
            d.AskAboutChanges = c => { asked = c; return false; };
            d.Close();
            Sta.DoEvents(200);
            Assert.Equal(3, asked!.Count);
            Assert.Equal("#5AA9FF", Theme.Colors["Accent"]);
            Assert.Equal(bar, w.MaxButton.ActualHeight);
            Assert.False(FileItem.HideExtensions);
            Assert.Equal((ThemeColour.Blue, Density.Compact, true), (w.Settings.Colour, w.Settings.Density, w.Settings.ShowExtensions));
            Assert.Null(w.Settings.AppliedValues);
        });
    }

    [Fact]
    public void Apply_keeps_the_changes_and_Settings_stays_open_showing_what_was_applied()
    {
        WithSettings((w, d) =>
        {
            d.ColourChoice.SelectedIndex = 1; // Green
            Sta.DoEvents(200);
            d.ApplyButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.True(d.IsLoaded);
            Assert.Equal(ThemeColour.Green, AppSettings.Load().Colour);
            Assert.False(d.ApplyButton.IsEnabled);
            Assert.Equal("Applied: Colour: Blue \u2192 Green", d.ChangesText);

            // back to amber without applying: only that is dropped, green stays
            d.ColourChoice.SelectedIndex = 2;
            Sta.DoEvents(200);
            Assert.Equal(new[] { "Colour: Green \u2192 Amber" }, d.UnsavedChanges);
            var question = d.UnsavedDialog(d.UnsavedChanges, _ => { });
            Sta.ShowOffscreen(question);
            Sta.DoEvents(100);
            Sta.Render(question, "settings-unsaved-question");
            question.Close();
            Sta.Render(d, "settings-apply");
            d.AskAboutChanges = _ => false;
            d.Close();
            Sta.DoEvents(200);
            Assert.Equal("#4FD18B", Theme.Colors["Accent"]);
            Assert.Equal(ThemeColour.Green, w.Settings.Colour);
            Assert.True(w.Settings.Save());
            Assert.Equal(ThemeColour.Green, AppSettings.Load().Colour);
        });
    }

    [Fact]
    public void Closing_with_changes_asks_and_can_save_or_stay_open()
    {
        WithSettings((w, d) =>
        {
            int asked = 0;
            bool? answer = null;
            d.AskAboutChanges = _ => { asked++; return answer; };
            var tabIcons = Box(d, "Show folder icons in tabs");
            bool before = tabIcons.IsChecked == true;
            tabIcons.IsChecked = !before;
            d.Close();                       // Keep editing
            Assert.True(d.IsLoaded);
            tabIcons.IsChecked = before;     // changed back: nothing to ask about
            Assert.Empty(d.UnsavedChanges);
            tabIcons.IsChecked = !before;
            answer = true;                   // Save
            d.Close();
            Sta.WaitUntil(() => !d.IsLoaded, "Settings closed");
            Assert.Equal(2, asked);
            Assert.Equal(!before, AppSettings.Load().ShowTabIcons);
        });
    }

    [Fact]
    public void Saving_from_the_question_with_an_invalid_value_keeps_Settings_open()
    {
        WithSettings((w, d) =>
        {
            d.AskAboutChanges = _ => true;
            d.StartupFolderBox.Text = @"C:\no such folder here";
            d.ColourChoice.SelectedIndex = 1;
            Assert.Contains(d.UnsavedChanges, c => c.StartsWith("Start in: Desktop"));
            d.Close();
            Assert.True(d.IsLoaded);
            Assert.Equal(ThemeColour.Blue, AppSettings.Load().Colour); // all or nothing
        });
    }

    /// <summary>The look of the drives is seen in the sidebar as soon as it is chosen, and kept only when it is applied.</summary>
    [Fact]
    public void The_look_of_the_drives_is_shown_at_once_and_kept_with_Apply()
    {
        WithSettings((w, d) =>
        {
            var disk = new FileItem(@"P:\", true, -1, DateTime.MinValue, false, "Disk (P:)") { IsDrive = true, DriveFree = 90L << 30, DriveTotal = 400L << 30 };
            w.ShowDrivesForTest([disk]);
            string Text() => w.DriveRowForTest("Disk (P:)")!.Usage.Text;
            Assert.Equal("90 GB free of 400 GB", Text()); // Details
            d.DriveLookChoice.SelectedIndex = 1; Sta.DoEvents(200);
            Assert.Equal("90 GB", Text());
            Assert.Equal(new[] { "Drives in the sidebar: Details \u2192 Simple" }, d.UnsavedChanges);
            Assert.True(w.Settings.Save()); Assert.Equal(DriveLook.Details, AppSettings.Load().DriveLook);
            d.DriveLookChoice.SelectedIndex = 0; Sta.DoEvents(200);
            Assert.Equal("90 GB free of 400 GB", Text()); Assert.Empty(d.UnsavedChanges);
            d.DriveLookChoice.SelectedIndex = 4; d.ApplyButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Sta.DoEvents(200);
            Assert.Equal("90 GB", Text()); Assert.Equal(DriveLook.Ring, AppSettings.Load().DriveLook);
            File.WriteAllText(Path.Combine(AppSettings.Folder, "settings.json"), "{\"DriveLook\":5}"); Assert.Equal(DriveLook.Details, AppSettings.Load().DriveLook); // of a test build
        });
    }

    [Theory]
    [InlineData(ThemeMode.Light, ThemeColour.Green, Density.Medium)]
    [InlineData(ThemeMode.Dark, ThemeColour.Amber, Density.Large)]
    public void An_open_window_looks_the_same_as_one_opened_in_that_look(ThemeMode mode, ThemeColour colour, Density density)
    {
        using var t = new TempDir();
        t.File("report.txt"); t.File("photo.png"); t.Dir("Folder");
        Sta.Run(() =>
        {
            ResetLook();
            void Configure(AppSettings s) { s.TrackRecent = false; s.ToolbarExtras = new List<string> { "Undo" }; }
            var open = MainWindowUiTests.OpenWindow(t, t.Path, Configure);
            try
            {
                open.AddTabForTest(t["Folder"]);
                open.ActivateTabForTest(0);
                Sta.DoEvents(500);
                var time = Stopwatch.StartNew();
                Theme.Change(Application.Current, mode, colour, density);
                open.UpdateLayout();
                output.WriteLine($"change: {time.ElapsedMilliseconds} ms");
                Sta.DoEvents(500);
                var changed = Pixels(open);
                Sta.Render(open, $"look-changed-{colour}");
                open.Close();

                var fresh = MainWindowUiTests.OpenWindow(t, t.Path, Configure);
                try
                {
                    fresh.AddTabForTest(t["Folder"]);
                    fresh.ActivateTabForTest(0);
                    Sta.DoEvents(1000);
                    var expected = Pixels(fresh);
                    Sta.Render(fresh, $"look-fresh-{colour}");
                    Assert.Equal(expected.Length, changed.Length);
                    int different = 0;
                    for (int i = 0; i < expected.Length; i++) if (expected[i] != changed[i]) different++;
                    output.WriteLine($"different: {different} of {expected.Length}");
                    Assert.True(different < expected.Length / 1000, $"{different} of {expected.Length} pixels differ"); // a drive's free space may change
                }
                finally { fresh.Close(); }
            }
            finally { open.Close(); ResetLook(); }
        });
    }

    /// <summary>The window without what depends on whether it happens to be the active one: the focused row, and the window buttons,
    /// whose colour is checked on its own.</summary>
    private static int[] Pixels(MainWindow e)
    {
        foreach (var button in VisualTree.FindDescendants<Button>(e).Where(b => System.Windows.Automation.AutomationProperties.GetName(b) is "Minimize" or "Maximize" or "Close"))
        {
            var icon = VisualTree.FindDescendants<TextBlock>(button).First();
            Assert.Contains(((SolidColorBrush)icon.Foreground).Color, new[] { Theme.Brush("Fg1").Color, Theme.Brush("Fg3").Color });
            button.Visibility = Visibility.Hidden;
        }
        System.Windows.Input.Keyboard.ClearFocus();
        Sta.DoEvents(50);
        e.UpdateLayout();
        int w = (int)e.ActualWidth, h = (int)e.ActualHeight;
        var picture = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        picture.Render(e);
        var pixels = new int[w * h];
        picture.CopyPixels(pixels, w * 4, 0);
        return pixels;
    }
}
