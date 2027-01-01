using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Automation;
using Fyltrix.Core.Tools;
using Fyltrix.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Fyltrix.PlacementProbe;

/// <summary>
/// The README's screenshots: the real windows, invisible (cloaked) and never activated, with a profile and sample files of their own.
///   Fyltrix.PlacementProbe readme &lt;new sample folder&gt; &lt;output folder&gt; &lt;empty profile folder&gt;
/// See docs/screenshots/README.md.
/// </summary>
internal static class ReadmeShots
{
    /// <summary>Pixels for each unit: sharp on screens with scaling, too.</summary>
    private const double Sharp = 1.5;

    internal static int Run(string demo, string output, string profile, Action<IntPtr> cloak, Action<int> wait)
    {
        var log = new StringWriter();
        try { Take(demo, output, profile, cloak, wait, log); log.WriteLine("done"); return 0; }
        catch (Exception ex) { log.WriteLine(ex); return 1; }
        finally { File.WriteAllText(Path.Combine(output, "log.txt"), log.ToString()); }
    }

    /// <summary>The README's title picture with a new window and logo; its background and texts stay.
    ///   Fyltrix.PlacementProbe title &lt;title picture&gt; &lt;preview.png&gt; &lt;logo.png&gt; &lt;new title picture&gt;</summary>
    internal static int Title(string title, string window, string logo, string output)
    {
        static BitmapSource Read(string path) => BitmapFrame.Create(new Uri(Path.GetFullPath(path)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen())
        {
            dc.DrawImage(Read(title), new Rect(0, 0, 1920, 1080));
            dc.DrawImage(Read(logo), new Rect(90, 88, 144, 144));
            var inside = new Rect(756, 190, 1120, 700); // of the frame
            dc.PushClip(new RectangleGeometry(inside, 10, 10)); dc.DrawImage(Read(window), inside); dc.Pop();
        }
        var b = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32); b.Render(v);
        var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b));
        using var file = File.Create(output); png.Save(file);
        return 0;
    }

    private static void Take(string demo, string output, string profile, Action<IntPtr> cloak, Action<int> wait, TextWriter log)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppSettings.Folder = Path.Combine(profile, "settings");
        Preview.PreviewPane.WebDataFolder = Path.Combine(profile, "webview2");
        Core.Media.ThumbnailService.DiskCacheFolder = Path.Combine(profile, "thumbs");
        MainWindow.SuppressAutomaticChecksForTests = true;
        Metrics.Use(Density.Compact);
        Theme.Use(Core.ThemeMode.Dark);
        Theme.Apply(app);
        ReadmeSamples.Make(demo);
        string At(params string[] parts) => Path.Combine(parts.Prepend(demo).ToArray());
        const long GB = 1L << 30;
        List<FileItem> Drives() => new[] { (@"C:\", "System (C:)", 237L, 96L), (@"D:\", "Data (D:)", 931, 540), (@"E:\", "Backup (E:)", 466, 31) }
            .Select(d => new FileItem(d.Item1, true, -1, DateTime.MinValue, false, d.Item2) { IsDrive = true, DriveTotal = d.Item3 * GB, DriveFree = d.Item4 * GB, TypeName = "Local Disk" }).ToList(); // not this computer's

        var settings = new AppSettings
        {
            Theme = Core.ThemeMode.Dark, PreviewVisible = false, PreviewWidth = 470, WindowWidth = 1280, WindowHeight = 800, ConfirmCloseTabs = false, TrackRecent = false, ShowRecent = false,
            RestoreTabs = true, OpenTabs = new() { demo, At("Pictures"), At("Projects") }, Favourites = new() { At("Projects"), At("Pictures"), At("Invoices"), At("Travel") }, RememberSidebarState = true,
            CustomActions = new() { new CustomAction { Name = "Open in Notepad", Program = "notepad.exe", ForFolders = false }, new CustomAction { Name = "Make smaller pictures", Program = "notepad.exe", ForFolders = true } },
        };
        AutomationStore.Save(new[]
        {
            new AutomationRule { Name = "Sort invoices", WatchFolder = At("Documents"), Extensions = "pdf", NamePattern = "invoice*", Action = RuleAction.Move, TargetFolder = At("Invoices") },
            new AutomationRule { Name = "Pictures to WebP", WatchFolder = At("Pictures"), Extensions = "png", Action = RuleAction.ConvertImage, ConvertTo = Core.Imaging.ImageFormat.WebP, TargetFolder = At("Projects", "Website"), Enabled = false },
            new AutomationRule { Name = "Unpack downloads", WatchFolder = At("Books"), Extensions = "zip 7z", Action = RuleAction.ExtractArchive, TargetFolder = At("Projects") },
        });
        TagStore.Shared.SetTags(new[] { At("Release checklist.md"), At("Budget 2027.csv") }, new[] { "release" }, Array.Empty<string>());
        TagStore.Shared.SetLabel(new[] { At("Reports") }, ColorLabel.Green); TagStore.Shared.SetLabel(new[] { At("Invoices") }, ColorLabel.Orange);
        IdeCatalog.SetDetectedForTest(IdeCatalog.Detect().Select(i => { i.Program = i.Program.Replace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "%LocalAppData%", StringComparison.OrdinalIgnoreCase); return i; })); // no user name in the pictures
        var w = new MainWindow(settings, null);
        w.DriveQueryForTest = Drives;
        Show(w);
        Until(() => w.View is { Items.Count: > 0 });
        _ = w.RefreshSidebarDrivesForTest();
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
        void Until(Func<bool> ready, int limit = 20000) { for (int i = 0; i < limit / 50 && !ready(); i++) wait(50); }
        void Go(string folder) { w.View!.Navigate(folder); Until(() => w.View.CurrentPath == folder && w.View.Items.Count > 0); wait(500); }

        // ------------------------------------------------------------------ taking pictures

        BitmapSource Picture(Window window, ContextMenu? menu = null)
        {
            wait(400);
            bool main = window is MainWindow;
            var content = (FrameworkElement)window.Content;
            var target = default(RenderTargetBitmap);
            var picture = new DrawingVisual();
            Rect area;
            using (var dc = picture.RenderOpen())
            {
                // a dialog's own frame belongs to Windows; its content is shown with the window's background and margins
                area = main ? new Rect(0, 0, window.ActualWidth, window.ActualHeight) : new Rect(0, 0, content.ActualWidth + content.Margin.Left + content.Margin.Right, content.ActualHeight + content.Margin.Top + content.Margin.Bottom);
                dc.DrawRectangle(window.Background, null, area);
                if (main) dc.DrawRectangle(Exactly(window, area.Size), null, area);
                else dc.DrawRectangle(Exactly(content, content.RenderSize), null, new Rect(new Point(content.Margin.Left, content.Margin.Top), content.RenderSize));
                foreach (var web in VisualTree.FindDescendants<WebView2>(window).Where(x => x is { IsVisible: true, CoreWebView2: not null, ActualWidth: > 1, ActualHeight: > 1 }))
                {
                    // the page is drawn by the browser engine, not by WPF: its own picture goes where it is shown
                    var corner = web.TranslatePoint(new Point(), main ? window : content);
                    if (!main) corner.Offset(content.Margin.Left, content.Margin.Top);
                    dc.DrawImage(Page(web), new Rect(corner, new Size(web.ActualWidth, web.ActualHeight)));
                }
                if (menu != null)
                {
                    var from = window.PointToScreen(new Point());
                    foreach (var root in Popups(menu))
                    {
                        var at = root.PointToScreen(new Point()); var size = root.RenderSize;
                        dc.DrawRectangle(Exactly(root, size), null, new Rect(at.X - from.X, at.Y - from.Y, size.Width, size.Height));
                    }
                }
            }
            target = new RenderTargetBitmap((int)Math.Round(area.Width * Sharp), (int)Math.Round(area.Height * Sharp), 96 * Sharp, 96 * Sharp, PixelFormats.Pbgra32);
            target.Render(picture);
            target.Freeze();
            return target;
        }
        // from its own corner: a brush otherwise centres everything drawn, and parts that stick out move the rest
        static VisualBrush Exactly(Visual of, Size size) => new(of) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect((Point)VisualTreeHelper.GetOffset(of), size) };
        static IEnumerable<FrameworkElement> Popups(ContextMenu menu)
        {
            static FrameworkElement Root(Visual v) => (FrameworkElement)PresentationSource.FromVisual(v)!.RootVisual;
            yield return Root(menu);
            foreach (var open in menu.Items.OfType<MenuItem>().Where(i => i.IsSubmenuOpen && i.Items.Count > 0)) if (open.Items.OfType<MenuItem>().First() is { } first) yield return Root(first);
        }
        BitmapSource Page(WebView2 web)
        {
            // as sharp as the rest where the page allows it; the PDF viewer only gives its picture as it is shown
            string clip = JsonSerializer.Serialize(new { format = "png", clip = new { x = 0, y = 0, width = web.ActualWidth, height = web.ActualHeight, scale = Sharp } });
            bool pdf = web.Source?.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) == true;
            if (!pdf)
                try
                {
                    var shot = web.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", clip);
                    Until(() => shot.IsCompleted, 10000);
                    if (shot.IsCompletedSuccessfully) return BitmapFrame.Create(new MemoryStream(Convert.FromBase64String(JsonDocument.Parse(shot.Result).RootElement.GetProperty("data").GetString()!)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                }
                catch (Exception ex) { log.WriteLine("page: " + ex.Message); }
            using var page = new MemoryStream();
            var done = web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, page);
            Until(() => done.IsCompleted);
            done.GetAwaiter().GetResult();
            page.Position = 0;
            return BitmapFrame.Create(page, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        void Save(string name, BitmapSource picture)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(picture));
            using var file = File.Create(Path.Combine(output, name + ".png"));
            png.Save(file);
            log.WriteLine($"{name} {picture.PixelWidth}x{picture.PixelHeight}");
        }
        void Shot(string name, Window? of = null, ContextMenu? menu = null) => Save(name, Picture(of ?? w, menu));
        /// Several pictures on one, each with its name below.
        BitmapSource Sheet(int columns, double width, params (string Name, ImageSource Picture)[] all)
        {
            const double gap = 20, caption = 34;
            double high = all.Max(p => width * p.Picture.Height / p.Picture.Width);
            int rows = (all.Length + columns - 1) / columns;
            var size = new Size(gap + columns * (width + gap), gap + rows * (high + caption + gap));
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x24, 0x28, 0x31)), null, new Rect(size), 14, 14);
                for (int i = 0; i < all.Length; i++)
                {
                    double x = gap + i % columns * (width + gap), y = gap + i / columns * (high + caption + gap);
                    dc.PushClip(new RectangleGeometry(new Rect(x, y, width, high), 8, 8)); dc.DrawImage(all[i].Picture, new Rect(x, y, width, width * all[i].Picture.Height / all[i].Picture.Width)); dc.Pop();
                    var text = new FormattedText(all[i].Name, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 15, Brushes.White, 1);
                    dc.DrawText(text, new Point(x + (width - text.Width) / 2, y + high + 8));
                }
            }
            var b = new RenderTargetBitmap((int)(size.Width * Sharp), (int)(size.Height * Sharp), 96 * Sharp, 96 * Sharp, PixelFormats.Pbgra32);
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            b.Render(v); b.Freeze();
            return b;
        }
        BitmapSource Part(BitmapSource of, Rect r) { var c = new CroppedBitmap(of, new Int32Rect((int)(r.X * Sharp), (int)(r.Y * Sharp), (int)Math.Min(r.Width * Sharp, of.PixelWidth - (int)(r.X * Sharp)), (int)Math.Min(r.Height * Sharp, of.PixelHeight - (int)(r.Y * Sharp)))); c.Freeze(); return c; }
        Rect Where(FrameworkElement e) => new(e.TranslatePoint(new Point(), w), e.RenderSize);
        void Step(string name, Action take) { try { take(); } catch (Exception ex) { log.WriteLine($"FAILED {name}: {ex}"); } }

        // ------------------------------------------------------------------ the main window

        Shot("main-window");
        Step("dual-pane", () => { Go(At("Pictures")); w.ToggleSides(); wait(300); w.View!.Navigate(At("Travel")); wait(1200); w.View.SelectPaths(new[] { At("Travel", "Harbour at dawn (copy).png") }); Shot("dual-pane"); w.ToggleSides(); wait(300); });
        Step("file-views", () => { Go(At("Pictures")); w.SetView(160); wait(5000); Shot("file-views"); w.SetView(0); Go(demo); });
        Step("context-menu", () =>
        {
            w.View!.SelectPaths(new[] { At("Travel") }); wait(300);
            var menu = w.BuildContextMenu(w.View, w.View.SelectedItems.ToList());
            menu.PlacementTarget = w; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Relative; menu.HorizontalOffset = 420; menu.VerticalOffset = 190; menu.IsOpen = true; wait(500);
            menu.Items.OfType<MenuItem>().Single(i => i.Header as string == "Open in").IsSubmenuOpen = true; wait(600);
            Shot("context-menu", menu: menu);
            menu.Items.OfType<MenuItem>().Single(i => i.Header as string == "Open in").IsSubmenuOpen = false;
            menu.Items.OfType<MenuItem>().Single(i => i.Header as string == "Folder icon").IsSubmenuOpen = true; wait(600);
            var icons = Popups(menu).Last(); var alone = new DrawingVisual();
            using (var dc = alone.RenderOpen()) { dc.DrawRectangle(w.Background, null, new Rect(icons.RenderSize)); dc.DrawRectangle(Exactly(icons, icons.RenderSize), null, new Rect(icons.RenderSize)); }
            var b = new RenderTargetBitmap((int)(icons.ActualWidth * Sharp), (int)(icons.ActualHeight * Sharp), 96 * Sharp, 96 * Sharp, PixelFormats.Pbgra32); b.Render(alone); Save("folder-icon-menu", b);
            menu.IsOpen = false; wait(300);
        });
        Step("command-palette", () => { var p = new CommandPalette(w, w.PaletteEntries); Show(p); wait(400); p.SetText("new"); wait(500); log.WriteLine($"palette: {p.Visible.Count} commands"); Shot("command-palette", p); p.Close(); });
        Step("archive", () => { w.View!.Navigate(At("Website.zip")); Until(() => w.View.IsArchive && w.View.Items.Count == 1 && w.View.Items[0].Name == "Website"); w.OpenItem(w.View, w.View.Items[0]); wait(900); Shot("archive"); Go(demo); });

        // ------------------------------------------------------------------ previews

        Step("previews", () =>
        {
            w.SetPreviewVisibleForTest(true);
            Until(() => w.PreviewForTest.IsReady);
            w.View!.SelectPaths(new[] { At("Welcome.md") }); wait(3000);
            Shot("preview");
            var parts = new List<(string, ImageSource)>();
            foreach (var (name, file) in new[] { ("PDF", "Reports/Report final.pdf"), ("Code", "Projects/Website/PriceList.cs"), ("Table", "Budget 2027.csv"), ("JSON", "workspace.json"), ("Picture", "Pictures/Harbour at dawn.png"), ("Archive", "Website.zip") })
            {
                var path = Path.GetFullPath(At(file)); var folder = Path.GetDirectoryName(path)!;
                if (w.View!.CurrentPath != folder) Go(folder);
                w.View.SelectPaths(new[] { path }); wait(name == "PDF" ? 5000 : 2500);
                parts.Add((name, Part(Picture(w), Where(w.PreviewForTest))));
            }
            Save("previews", Sheet(3, 380, parts.ToArray()));
            Go(demo);
        });

        // ------------------------------------------------------------------ looks

        Step("themes", () =>
        {
            w.View!.SelectPaths(new[] { At("Welcome.md") }); wait(2000);
            var looks = new List<(string, ImageSource)>();
            foreach (var mode in new[] { Core.ThemeMode.Dark, Core.ThemeMode.Light })
                foreach (var colour in Enum.GetValues<ThemeColour>()) { Theme.Change(app, mode, colour, Density.Compact); wait(1200); looks.Add(($"{mode}, {colour.ToString().ToLowerInvariant()}", Picture(w))); }
            Save("themes", Sheet(3, 440, looks.ToArray()));
            Theme.Change(app, Core.ThemeMode.Dark, ThemeColour.Blue, Density.Compact);
            w.SetPreviewVisibleForTest(false); wait(800);
        });
        Step("drive-looks", () =>
        {
            var looks = new List<(string, ImageSource)>();
            foreach (var (look, name) in DriveLooks.All)
            {
                w.Settings.DriveLook = look; w.RebuildSidebarForTest(); wait(400);
                var first = w.SidebarRowElements.First(r => MainWindow.SidebarRowName(r) == "This PC"); var side = Where(w.SidebarPanelForTest); var top = Where(first).Top - 6;
                looks.Add((name, Part(Picture(w), new Rect(side.X, top, side.Width, 222))));
            }
            Save("drive-looks", Sheet(3, 250, looks.ToArray()));
            w.Settings.DriveLook = DriveLook.Details; w.RebuildSidebarForTest();
        });
        Step("folder-icons", () =>
        {
            var folders = Path.Combine(profile, "icons"); // folders only, one for each icon
            foreach (var n in new[] { "Work", "Projects", "Documents", "Invoices", "Downloads", "Pictures", "Music", "Videos", "Games", "Books", "School", "Travel", "Family", "Backup", "Important", "Other" }) Directory.CreateDirectory(Path.Combine(folders, n));
            Go(folders); w.SetView(96); wait(1500); w.View!.SelectPaths(Array.Empty<string>());
            var looks = new List<(string, ImageSource)>();
            foreach (var (style, name) in FolderIcons.Styles)
            {
                w.Settings.FolderIcons = style; w.ApplySettings(relist: false, refilter: false); wait(style == FolderIconStyle.Windows ? 3500 : 700);
                var tiles = VisualTree.FindDescendants<ListViewItem>(w.View!.List).Where(t => t.IsVisible).Select(Where).Aggregate(Rect.Union); looks.Add((name, Part(Picture(w), tiles)));
            }
            Save("folder-icons", Sheet(2, 560, looks.ToArray()));
            w.Settings.FolderIcons = FolderIconStyle.Flat; w.ApplySettings(relist: false, refilter: false); w.SetView(0); Go(demo); w.View!.SelectPaths(Array.Empty<string>());
        });
        Step("sizes", () =>
        {
            var looks = new List<(string, ImageSource)>();
            foreach (var d in new[] { Density.Compact, Density.Medium, Density.Large }) { Theme.Change(app, Core.ThemeMode.Dark, ThemeColour.Blue, d); wait(900); looks.Add((d.ToString(), Part(Picture(w), new Rect(0, 0, 760, 470)))); }
            Save("row-sizes", Sheet(3, 440, looks.ToArray()));
            Theme.Change(app, Core.ThemeMode.Dark, ThemeColour.Blue, Density.Compact); wait(500);
        });

        // ------------------------------------------------------------------ settings

        foreach (var (category, name) in new[] { ("Appearance", "settings-appearance"), ("Shortcuts", "settings-shortcuts"), ("Context menu", "settings-context-menu"), ("Toolbar", "settings-toolbar"), ("Sidebar", "settings-sidebar"), ("Navigation", "settings-navigation") })
            Step(name, () =>
            {
                w.OpenSettings(category); wait(1200); Shot(name);
                if (category == "Appearance" && (w.SettingsTab!.Tabs.SelectedItem as TabItem)?.Content is ScrollViewer all) { all.ScrollToVerticalOffset(w.SettingsTab!.FolderIconChoice.TranslatePoint(new Point(), (UIElement)all.Content).Y - 50); wait(500); Shot(name + "-more"); }
                w.SettingsTab!.CloseWithoutAsking = true; w.SettingsTab.Close(); wait(300);
            });

        // ------------------------------------------------------------------ comparing

        void Compare(string name, string left, string right, int patience, Action<CompareWindow>? then = null, double high = 800) => Step(name, () =>
        {
            var c = new CompareWindow(w, At(left), At(right), w.Settings) { Width = 1280, Height = high };
            Show(c); wait(patience); then?.Invoke(c); Shot(name, c); c.Close(); wait(400);
        });
        Compare("compare-text", "Projects/Website (old)/PriceList.cs", "Projects/Website/PriceList.cs", 5000, high: 480);
        Compare("compare-pdf", "Reports/Report draft.pdf", "Reports/Report final.pdf", 9000, c =>
        {
            if (VisualTree.FindDescendants<ListBox>(c).FirstOrDefault(l => l.IsVisible && l.Items.Count > 0) is { } list) { list.SelectedIndex = Math.Min(1, list.Items.Count - 1); wait(3500); }
        });
        Compare("compare-images", "Pictures/Harbour at dawn.png", "Pictures/Evening beach.png", 4000);
        Step("compare-folders", () => { var c = new FolderCompareWindow(w, At("Projects", "Website"), At("Projects", "Website (old)")) { Width = 1200, Height = 560 }; Show(c); wait(2500); Shot("compare-folders", c); c.Close(); });

        // ------------------------------------------------------------------ tools

        Step("advanced-search", () => { var s = new SearchDialog(w, w.Settings, demo, new SearchCriteria { Name = "report", NameMode = NameMatch.Contains, Extensions = "pdf, docx, md" }); Show(s); Shot("advanced-search", s); s.Close(); });
        Step("batch-rename", () =>
        {
            var r = new BatchRenameWindow(w, Directory.GetFiles(At("Documents"), "*.txt").Order().ToList()) { Width = 1120, Height = 620 };
            Show(r); wait(400); r.SetTemplate("Harbour {n:000}"); wait(900); Shot("batch-rename", r); r.Close();
        });
        Step("duplicates", () => { var d = new DuplicatesWindow(w, new[] { demo }) { Width = 1200, Height = 620 }; Show(d); var scan = d.ScanAsync(); Until(() => scan.IsCompleted); d.SelectAllBut(f => f.OrderBy(x => x.Path).First()); VisualTree.FindDescendants<ListView>(d).First().SelectedIndex = 1; wait(4000); Shot("duplicates", d); d.Close(); });
        Step("folder-sizes", () => { var f = new FolderSizeWindow(w, demo) { Width = 1200, Height = 720 }; Show(f); Until(() => f.Current != null); wait(900); Shot("folder-sizes", f); f.Close(); });
        Step("image-tools", () => { var i = new ImageToolsWindow(w, At("Pictures", "Harbour at dawn.png")) { Width = 1200, Height = 760 }; Show(i); wait(2500); Shot("image-tools", i); i.Close(); });
        Step("pdf-tools", () => { var p = new PdfToolsWindow(w, At("Reports", "Report final.pdf")) { Width = 1120, Height = 620 }; Show(p); wait(4000); Shot("pdf-tools", p); p.Close(); });
        Step("automation", () => { var a = new AutomationWindow(w, w.Settings, () => null, () => { }) { Width = 1120, Height = 680 }; Show(a); wait(900); Shot("automation", a); a.Close(); });
        Step("sharing", () =>
        {
            using var host = new Core.Sharing.ShareHost(Path.Combine(profile, "shares", "shares.json"), preferredPort: 0);
            var s = new ShareWindow(w, new[] { At("Reports", "Report final.pdf") }, host); Show(s); s.SelectDuration(TimeSpan.FromHours(1)); s.Start(); wait(1200); Shot("sharing", s); log.WriteLine("share address: " + s.Url); s.Stop(); wait(300); s.Close();
        });
        w.Close();
    }
}
