using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Browser;

namespace Fyltrix.UI;

/// <summary>Settings → Downloads: which browsers hand their downloads to Fyltrix. The registry is the truth; the buttons act at once.</summary>
public sealed partial class SettingsPage
{
    internal sealed record BrowserRow(Button Switch, TextBlock State, FrameworkElement Steps, Button Open, Button CopyFolder, Action Show);
    internal Dictionary<string, BrowserRow> BrowserRows { get; } = new();
    /// <summary>Tests: instead of the clipboard and of starting the browser.</summary>
    internal Action<string>? CopyForTest { get; set; }
    internal Action<string>? StartForTest { get; set; }

    private void BuildDownloadsPage(AppSettings settings, SettingsHost? host, List<Func<AppSettings, bool, string?>> saves)
    {
        var page = Page("Downloads");
        var link = host?.BrowserLink;
        page.Children.Add(Dialogs.Heading("Downloads from your browser"));
        page.Children.Add(Dialogs.Note($"Files you download in the browser come into the download manager. {ProductBranding.Name} asks for the folder each time. When it can't get a file, the browser downloads it as usual."));
        foreach (var browser in BrowserLink.Browsers) page.Children.Add(BrowserRowOf(browser, link));

        page.Children.Add(Spaced(Dialogs.Heading("Clicks in the browser")));
        var clicks = Check(page, "A click on a link to a video or music downloads it (off: the browser plays it)", s => s.BrowserClicks, first: true);
        var types = new TextBox { Text = settings.BrowserClickTypes, TextWrapping = TextWrapping.Wrap };
        page.Children.Add(Spaced(Dialogs.Field("File types", types)));
        Track("File types", types, s => s.BrowserClickTypes);
        var hold = Dialogs.Combo(BrowserOptions.Keys.Select(k => (k == "None" ? "No key" : k, k)).ToArray(), BrowserOptions.From(settings).Key);
        hold.Width = 220; hold.HorizontalAlignment = HorizontalAlignment.Left;
        page.Children.Add(Spaced(Dialogs.Field("Hold this key while clicking to use the browser instead", hold)));
        Track("Hold this key while clicking to use the browser instead", hold, s => s.BrowserHoldKey);
        page.Children.Add(Dialogs.Note($"Right-click a link > \"Download with {ProductBranding.Name}\" always works. The add-on learns of changes here with the next download, or when you click its button in the browser."));
        saves.Add((s, _) =>
        {
            if (BrowserOptions.TypesIn(types.Text).Count == 0 && clicks.IsChecked == true) return "Downloads: enter at least one file type, or switch clicks off.";
            s.BrowserClicks = clicks.IsChecked == true;
            s.BrowserClickTypes = types.Text.Trim();
            s.BrowserHoldKey = Dialogs.Selected<string>(hold)!;
            return null;
        });

        page.Children.Add(Dialogs.Note($"For sites where you are signed in, the add-on also gives {ProductBranding.Name} the cookies of that one site, for that one download. They are never saved. After {ProductBranding.Name} was closed, such a download may have to be started again in the browser."));
        page.Children.Add(Dialogs.Note("With another download add-on in the same browser, such as Free Download Manager, both want the file. Switch one of them off."));

        // the add-on answers a moment after it was added: the page says so while the user looks at it
        var look = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1.5) };
        look.Tick += (_, _) => { foreach (var r in BrowserRows.Values) r.Show(); };
        page.IsVisibleChanged += (_, _) => { if (page.IsVisible) { foreach (var r in BrowserRows.Values) r.Show(); look.Start(); } else look.Stop(); };
        page.Unloaded += (_, _) => look.Stop();
    }

    private FrameworkElement BrowserRowOf(BrowserLink.Kind browser, BrowserLink? link)
    {
        var state = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextWrapping = TextWrapping.Wrap };
        var button = Dialogs.Button("Disconnect");
        button.MinWidth = 100;

        var steps = new StackPanel { Margin = new Thickness(112, 6, 0, 4) };
        steps.Children.Add(Dialogs.Note($"One step is left, and only you can do it: {browser.Name} doesn't let a program add an add-on. (Until it is in the browser's store.)", "Fg1"));
        var open = Dialogs.Button($"1. Copy the address and open {browser.Name}");
        steps.Children.Add(open);
        steps.Children.Add(Dialogs.Note($"Paste it into the browser's address bar ({browser.AddOnsPage}) and press Enter. Switch on Developer mode there."));
        var folder = Dialogs.Button("2. Copy the add-on's folder");
        steps.Children.Add(folder);
        steps.Children.Add(Dialogs.Note("In the browser choose \"Load unpacked\", paste the folder into the window that opens, and choose Select Folder. This page then says that the add-on works."));
        foreach (var b in new[] { open, folder }) { b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 0); }

        void Copy(string text)
        {
            if (CopyForTest is { } test) { test(text); return; }
            try { Clipboard.SetText(text); } catch (System.Runtime.InteropServices.ExternalException) { state.Text = "The clipboard is busy. Try again."; }
        }
        open.Click += (_, _) =>
        {
            Copy(browser.AddOnsPage);
            if (BrowserLink.ProgramOf(browser) is not { } exe) return;
            if (StartForTest is { } test) test(exe); else Shell.Open(exe);
        };
        folder.Click += (_, _) => Copy(link!.AddOnFolder);

        void Show()
        {
            bool on = link?.IsConnected(browser) == true, there = BrowserLink.IsInstalled(browser);
            var addOn = on ? link!.AddOnIn(browser) : null;
            button.Content = on ? "Disconnect" : "Connect";
            button.IsEnabled = link != null && (there || on);
            state.Text = !on ? there ? "Not connected" : "Not installed" : addOn == BrowserLink.Newest ? $"Works (add-on {addOn})" : addOn != null ? $"Works with add-on {addOn}. For {BrowserLink.Newest}, click ↻ beside it on {browser.AddOnsPage}, then reload open pages." : "The add-on isn't in the browser yet";
            state.Foreground = Theme.Brush(addOn == BrowserLink.Newest ? "Ok" : on ? "IconOrange" : "Fg2");
            steps.Visibility = on && addOn == null ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(button, $"{button.Content} {browser.Name}");
        }
        button.Click += (_, _) =>
        {
            try { if (link!.IsConnected(browser)) link.Disconnect(browser); else link.Connect(browser); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Diagnostics.Log("Browsers", ex); Dialogs.Error(Window.GetWindow(this), "Browser", "Windows didn't allow this.\n\n" + ex.Message); }
            Show();
        };
        BrowserRows[browser.Name] = new(button, state, steps, open, folder, Show);
        Show();

        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = true };
        DockPanel.SetDock(button, Dock.Left);
        row.Children.Add(button);
        var name = new TextBlock { Text = browser.Name, Margin = new Thickness(12, 0, 0, 0), MinWidth = 110, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(name, Dock.Left);
        row.Children.Add(name);
        row.Children.Add(state);
        return new StackPanel { Children = { row, steps } };
    }
}
