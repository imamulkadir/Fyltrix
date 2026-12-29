using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Tools;
using Fyltrix.UI;
using Microsoft.Web.WebView2.Core;

namespace Fyltrix.PlacementProbe;

/// <summary>
/// The README's screenshots: the real windows, invisible (cloaked) and never activated, with a profile of their own.
///   Fyltrix.PlacementProbe readme &lt;demo folder&gt; &lt;output folder&gt; &lt;empty profile folder&gt;
/// The demo folder needs Documents (some .txt files), Images, Projects and Welcome.md; see docs/screenshots/README.md.
/// </summary>
internal static class ReadmeShots
{
    internal static int Run(string demo, string output, string profile, Action<IntPtr> cloak, Action<int> wait)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppSettings.Folder = Path.Combine(profile, "settings");
        Preview.PreviewPane.WebDataFolder = Path.Combine(profile, "webview2");
        Core.Media.ThumbnailService.DiskCacheFolder = Path.Combine(profile, "thumbs");
        MainWindow.SuppressAutomaticChecksForTests = true;
        Theme.Use(Core.ThemeMode.Dark);
        Theme.Apply(app);
        string At(params string[] parts) => Path.Combine(parts.Prepend(demo).ToArray());

        var settings = new AppSettings
        {
            Theme = Core.ThemeMode.Dark, PreviewVisible = false, PreviewWidth = 460, WindowWidth = 1440, WindowHeight = 900, ConfirmCloseTabs = false,
            RestoreTabs = true, OpenTabs = new() { demo, At("Documents"), At("Images") }, Favourites = new() { demo, At("Documents"), At("Images"), At("Projects") },
            CollapsedSections = new() { "This PC" }, RememberSidebarState = true, // the drives are this computer's
        };
        TagStore.Shared.SetTags(new[] { At("Release checklist.md") }, new[] { "release" }, Array.Empty<string>());
        TagStore.Shared.SetLabel(new[] { At("Reports") }, ColorLabel.Green);
        var w = new MainWindow(settings, null);
        Show(w);
        wait(1500);
        w.ActivateTabForTest(0);
        wait(800);
        w.View!.SelectPaths(Array.Empty<string>());

        void Show(Window window)
        {
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.SourceInitialized += (_, _) => cloak(new WindowInteropHelper(window).Handle);
            window.Show();
        }
        void Shot(string name, Window? of = null, bool withPreview = false)
        {
            var window = of ?? w;
            wait(500);
            var content = (FrameworkElement)window.Content;
            var size = new Size();
            // a dialog's own frame belongs to Windows; its content is shown with the window's background and margins
            var picture = new DrawingVisual();
            using (var dc = picture.RenderOpen())
            {
                var area = of == null ? new Rect(0, 0, window.ActualWidth, window.ActualHeight) : new Rect(0, 0, content.ActualWidth + content.Margin.Left + content.Margin.Right, content.ActualHeight + content.Margin.Top + content.Margin.Bottom);
                dc.DrawRectangle(window.Background, null, area);
                if (of == null) dc.DrawRectangle(new VisualBrush(window) { Stretch = Stretch.None }, null, area);
                else dc.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None }, null, new Rect(content.Margin.Left, content.Margin.Top, content.ActualWidth, content.ActualHeight));
                if (withPreview)
                {
                    // the page is drawn by the browser engine, not by WPF: its own picture goes where it is shown
                    var web = w.PreviewForTest.Web;
                    using var page = new MemoryStream();
                    var done = web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, page);
                    while (!done.IsCompleted) wait(20);
                    done.GetAwaiter().GetResult();
                    page.Position = 0;
                    dc.DrawImage(BitmapFrame.Create(page, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), new Rect(web.TranslatePoint(new Point(), w), new Size(web.ActualWidth, web.ActualHeight)));
                }
                size = area.Size;
            }
            var target = new RenderTargetBitmap((int)Math.Round(size.Width), (int)Math.Round(size.Height), 96, 96, PixelFormats.Pbgra32);
            target.Render(picture);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(target));
            using var file = File.Create(Path.Combine(output, name + ".png"));
            png.Save(file);
        }

        Shot("main-window");

        w.View.Navigate(At("Images"));
        wait(700);
        w.SetView(160);
        wait(3500);
        Shot("file-views");
        w.SetView(0);
        w.View.Navigate(demo);
        wait(700);

        w.SetPreviewVisibleForTest(true);
        for (int i = 0; i < 100 && !w.PreviewForTest.IsReady; i++) wait(100);
        w.View.SelectPaths(new[] { At("Welcome.md") });
        wait(2500);
        Shot("preview", withPreview: true);

        // one window in four looks
        foreach (var (name, mode, colour) in new[] { ("look-1", Core.ThemeMode.Light, ThemeColour.Blue), ("look-2", Core.ThemeMode.Dark, ThemeColour.Green), ("look-3", Core.ThemeMode.Dark, ThemeColour.Amber), ("look-4", Core.ThemeMode.Light, ThemeColour.Green) })
        {
            Theme.Change(app, mode, colour, Density.Default);
            wait(900);
            Shot(name, withPreview: true);
        }
        Theme.Change(app, Core.ThemeMode.Dark, ThemeColour.Blue, Density.Default);
        w.SetPreviewVisibleForTest(false);
        wait(500);

        var search = new SearchDialog(w, w.Settings, demo, new SearchCriteria { Name = "report", NameMode = NameMatch.Contains, Extensions = "pdf, docx, md" });
        Show(search);
        Shot("advanced-search", search);
        search.Close();

        var rename = new BatchRenameWindow(w, Directory.GetFiles(At("Documents"), "*.txt").Order().ToList());
        Show(rename);
        wait(400);
        rename.SetTemplate("Document {n:000}");
        wait(800);
        Shot("file-tools", rename);
        rename.Close();

        w.OpenSettings("Toolbar");
        Shot("settings");
        w.SettingsTab!.Close();
        w.Close();
        return 0;
    }
}
