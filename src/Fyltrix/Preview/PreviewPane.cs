using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using System.Windows.Media;
using Fyltrix.Core;
using Fyltrix.Core.Web;
using Fyltrix.UI;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Fyltrix.Preview;

/// <summary>
/// The preview surface: a WebView2 (PDF, HTML, Markdown, JSON, Word, Excel, images, code...)
/// plus a Windows preview-handler host for formats like PowerPoint and Outlook .msg.
/// </summary>
public sealed class PreviewPane : Grid, ILookChanged
{
    private static Task<CoreWebView2Environment>? _envTask;
    public static AppSettings? Settings { get; set; }

    private WebView2 _web;
    private readonly Grid _body = new();
    /// <summary>Windows' own preview handlers (PowerPoint, Outlook .msg…) in a WinForms host. Made on first use: loading
    /// WinForms for it cost ~0.2 s at every startup.</summary>
    private WindowsFormsHost? _formsHost;
    private ShellPreviewHost? _shellHost;
    /// <summary>Made on first use: only videos WebView2 can't decode need it, and building it took ~1 s at startup.</summary>
    private NativeMediaPlayer? _native;
    private readonly Border _info = new();
    private readonly TextBlock _infoTitle = new();
    private readonly TextBlock _infoText = new();
    private readonly TextBlock _title = new();
    private readonly DockPanel _header = new() { Height = 42, Background = Theme.Brush("Bg1"), LastChildFill = true };
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal };
    private readonly Button _btnSlideText, _btnScripts, _btnUnblock, _btnDownload, _btnOpen, _btnPopOut, _btnRetry;

    private bool _ready, _failed, _initializing, _disposed;
    /// <summary>What the web view should be showing (null while a message, native player or shell handler is shown);
    /// re-shown after the preview engine is recovered.</summary>
    private string? _lastUrl;
    /// <summary>WebView2's id of the navigation to <see cref="_expectedUrl"/>, so the watchdog can tell when it finished.</summary>
    private ulong _expectedNav;
    private string _failTitle = "", _failText = "";
    /// <summary>When the engine was recovered automatically; bounded by <see cref="MaxRecoveries"/> per <see cref="RecoveryWindow"/>.</summary>
    private readonly List<DateTime> _recoveries = new();
    /// <summary>Fires when an issued preview neither finished loading nor started the engine in time (hung page or engine).</summary>
    private System.Windows.Threading.DispatcherTimer? _watchdog;
    internal const int MaxRecoveries = 3;
    internal static TimeSpan RecoveryWindow = TimeSpan.FromSeconds(60);
    /// <summary>How long a preview may take to start loading before the engine is considered hung (tests shorten it).</summary>
    internal static TimeSpan NavigationTimeout = TimeSpan.FromSeconds(30);
    /// <summary>The WebView2 Runtime version in use, recorded with every engine problem written to the log.</summary>
    private static string? _runtimeVersion;
    internal int RecoveryCount { get; private set; }
    internal bool IsFailed => _failed;
    private readonly bool _nativePdfInput;
    private bool _pdfInputMode, _hostInputEnabled;
    /// <summary>Bumped when the engine is released, so an initialisation still running for the old one stops.</summary>
    private int _engine;
    private string? _pendingUrl, _expectedUrl;
    private int _version;
    private string? _currentPath;
    private PreviewKind _currentKind;

    public event EventHandler? EscapePressed;
    public event EventHandler? SpacePressed;
    public event EventHandler<string>? PopOutRequested;
    public event EventHandler<string>? StatusMessage;
    /// <summary>The previewed file changed (null: nothing, a folder, a message or a text diff is shown).</summary>
    public event EventHandler<string?>? FileShown;
    /// <summary>-1 / +1 when the viewer asks for the previous / next file (arrow keys in the image viewer).</summary>
    public event EventHandler<int>? StepRequested;
    public event EventHandler<string>? ImageToolsRequested;
    /// <summary>The preview entered or left fullscreen (video/image fullscreen button, F, Esc).</summary>
    public event EventHandler<bool>? FullScreenChanged;
    /// <summary>The user scrolled the page (left, top in CSS pixels); only raised while <see cref="ReportsScroll"/> is on.</summary>
    public event EventHandler<Point>? Scrolled;

    /// <summary>Compare uses this to scroll two previews together: each page reports its scroll position and can be scrolled to one.</summary>
    private bool _reportsScroll;
    public bool ReportsScroll
    {
        get => _reportsScroll;
        set { _reportsScroll = value; if (!value) _scrollPoll?.Stop(); }
    }

    public string? CurrentPath => _currentPath;
    internal WebView2 Web => _web;
    internal bool IsReady => _ready;
    internal event EventHandler? NativePdfLoaded;
    private PdfLoadWatch? _pdfLoad;
    internal PdfLoadWatch PdfLoad => _pdfLoad ??= new PdfLoadWatch(this);
    internal bool HasNativePdfInput => _hostInputEnabled && _currentKind == PreviewKind.Pdf;
    /// <summary>The native PDF viewer is showing <see cref="CurrentPath"/> (so its page layout can be read).</summary>
    internal bool ShowsNativePdf => _ready && !_failed && _currentKind == PreviewKind.Pdf && _currentPath != null && _web.Visibility == Visibility.Visible;
    private UI.SideSign? _sideSign;
    private Border? _activeLine;
    /// <summary>Compare: the header was clicked, beside its buttons.</summary>
    internal event Action? HeaderClicked;

    /// <summary>Compare: a lower header with a sign for the side, which shows whether this is the document being worked on.</summary>
    internal void UseCompareHeader(bool right)
    {
        _header.Height = 36;
        _sideSign = new UI.SideSign(right) { Margin = new Thickness(14, 0, 0, 0) };
        DockPanel.SetDock(_sideSign, Dock.Left);
        _activeLine = new Border { Height = 2 };
        DockPanel.SetDock(_activeLine, Dock.Top);
        _header.Children.Insert(0, _activeLine);
        _header.Children.Insert(_header.Children.IndexOf(_title), _sideSign);
        _header.MouseLeftButtonDown += (_, e) => { HeaderClicked?.Invoke(); e.Handled = true; };
    }

    /// <param name="active">Null where there is nothing to choose (files without comments).</param>
    internal void ShowCompareSide(bool right, bool? active)
    {
        if (_sideSign == null) return;
        _sideSign.Right = right;
        _sideSign.Paint(active == true ? "Review" : "Fg2");
        _activeLine!.Background = active == true ? Theme.Brush("Review") : Brushes.Transparent;
        _header.Background = Theme.Brush(active == true ? "ReviewTint" : "Bg1");
        _title.Foreground = Theme.Brush(active == false ? "Fg2" : "Fg1");
    }

    internal void AddHeaderAction(Button button) => _actions.Children.Insert(0, button);

    public PreviewPane(bool showHeader = true, bool showPopOut = true, bool nativePdfInput = false)
    {
        _nativePdfInput = nativePdfInput;
        Background = Theme.Brush("Bg1");
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ---------- header ----------
        _title.FontWeight = FontWeights.SemiBold;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.Margin = new Thickness(10, 0, 8, 0);
        _title.Foreground = Theme.Brush("Fg1");

        _btnScripts = Theme.SmallButton("\uE943", "Scripts off", "HTML preview runs with JavaScript off for safety. Click to allow scripts for HTML previews.");
        _btnScripts.Click += (_, _) => ToggleScripts();
        _btnSlideText = Theme.SmallButton("\uE8D2", "Text", "");
        _btnSlideText.Click += (_, _) => ToggleSlideText();
        _btnUnblock = Theme.SmallButton("\uEA18", "Unblock", "This file is marked as downloaded from the internet. Unblock removes that mark (same as Properties → Unblock).");
        _btnUnblock.Click += (_, _) => UnblockCurrent();
        _btnDownload = Theme.SmallButton("\uE896", "Download", "Download to a folder you choose");
        _btnDownload.Click += (_, _) => { if (WebFolder.Is(_currentPath)) DownloadRequested?.Invoke(this, _currentPath!); };
        _btnOpen = Theme.SmallButton("\uE8A7", "Open", "Open with the default app");
        _btnOpen.Click += (_, _) => { if (_currentPath != null) Shell.Open(_currentPath); };
        _btnPopOut = Theme.SmallButton("\uE8A0", "", "Open in Quick View (Space)");
        _btnPopOut.Click += (_, _) => { if (_currentPath != null) PopOutRequested?.Invoke(this, _currentPath); };
        _actions.Children.Add(_btnSlideText);
        _actions.Children.Add(_btnScripts);
        _actions.Children.Add(_btnUnblock);
        _actions.Children.Add(_btnDownload);
        _actions.Children.Add(_btnOpen);
        _showPopOut = showPopOut;
        if (showPopOut) _actions.Children.Add(_btnPopOut);
        _actions.Margin = new Thickness(0, 0, 6, 0);

        var header = _header;
        DockPanel.SetDock(_actions, Dock.Right);
        header.Children.Add(_actions);
        header.Children.Add(_title);
        var headerBorder = new Border { Child = header, BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(0, 0, 0, 1) };
        if (!showHeader) headerBorder.Visibility = Visibility.Collapsed;
        SetRow(headerBorder, 0);
        Children.Add(headerBorder);

        // ---------- body ----------
        var body = _body;
        SetRow(body, 1);
        Children.Add(body);

        _web = NewWeb();
        body.Children.Add(_web);


        _infoTitle.FontSize = 15;
        _infoTitle.FontWeight = FontWeights.SemiBold;
        _infoTitle.Foreground = Theme.Brush("Fg1");
        _infoTitle.TextWrapping = TextWrapping.Wrap;
        _infoTitle.TextAlignment = TextAlignment.Center;
        _infoText.Foreground = Theme.Brush("Fg2");
        _infoText.TextWrapping = TextWrapping.Wrap;
        _infoText.TextAlignment = TextAlignment.Center;
        _infoText.Margin = new Thickness(0, 6, 0, 0);
        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(24) };
        infoStack.Children.Add(_infoTitle);
        infoStack.Children.Add(_infoText);
        _btnRetry = Theme.SmallButton("", "Retry", "Start the preview engine again and show this file");
        _btnRetry.HorizontalAlignment = HorizontalAlignment.Center;
        _btnRetry.Margin = new Thickness(0, 12, 0, 0);
        _btnRetry.Visibility = Visibility.Collapsed;
        _btnRetry.Click += (_, _) => RetryPreview();
        infoStack.Children.Add(_btnRetry);
        _info.Child = infoStack;
        _info.Background = Theme.Brush("Bg1");
        body.Children.Add(_info);

        ShowInfo("No file selected", "Select a file to preview it here.");
        UpdateActions();
        // The preview engine (WebView2: a browser process and its helpers, ~130 MB) starts only when the pane is visible,
        // not when it is merely created (a hidden preview pane used to start it anyway).
        Loaded += (_, _) => { if (IsVisible) _ = InitAsync(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) _ = InitAsync(); };
        Unloaded += (_, _) => { _shellHost?.Unload(); _native?.Close(); };
    }

    /// <summary>WebView2's profile folder. Tests use their own, so they never share (and wait on) the browser process of a
    /// Fyltrix the user has open.</summary>
    internal static string WebDataFolder { get; set; } =
        Launcher.DataFolders.WebView2;

    /// <summary>One environment (one browser process) for every preview in the process. A failed attempt is not kept:
    /// the next preview creates the environment again instead of failing for the rest of the session.</summary>
    private static Task<CoreWebView2Environment> GetEnvironment()
    {
        var task = _envTask;
        if (task == null || task.IsFaulted || task.IsCanceled)
            _envTask = task = CreateEnvironment(WebDataFolder);
        return task;
    }

    /// <summary>Creates the WebView2 environment; tests replace it to simulate a start failure.</summary>
    internal static Func<string, Task<CoreWebView2Environment>> CreateEnvironment = folder => CoreWebView2Environment.CreateAsync(null, folder);

    private void ShellHost()
    {
        if (_formsHost != null) return;
        _shellHost = new ShellPreviewHost();
        _formsHost = new WindowsFormsHost { Child = _shellHost, Visibility = Visibility.Collapsed };
        _body.Children.Insert(_body.Children.IndexOf(_web) + 1, _formsHost); // where it used to be: above the web view
    }

    private NativeMediaPlayer NativePlayer()
    {
        if (_native != null) return _native;
        _native = new NativeMediaPlayer { Visibility = Visibility.Collapsed };
        _native.FullScreenRequested += (_, on) => FullScreenChanged?.Invoke(this, on);
        _body.Children.Insert(_body.Children.IndexOf(_info), _native); // under the info overlay, as before
        return _native;
    }

    internal NativeMediaPlayer NativePlayerForTest => NativePlayer();
    internal Button DownloadButton => _btnDownload;

    private static WebView2 NewWeb() => new()
    {
        DefaultBackgroundColor = Theme.DrawingColor("Bg1"),
        Visibility = Visibility.Collapsed,
    };

    /// <summary>Shuts the preview engine down and gives its memory back (the preview pane was hidden). It starts again the
    /// next time the pane is shown.</summary>
    public void ReleaseEngine()
    {
        if (!_ready && !_initializing) return;
        ReplaceWeb();
    }

    /// <summary>Drops this pane's web view (live, starting, crashed or hung) for a fresh, unstarted one. Anything still
    /// running for the old one sees <see cref="_engine"/> change and stops.</summary>
    private void ReplaceWeb()
    {
        _engine++;
        _scrollPoll?.Stop();
        _watchdog?.Stop();
        _pendingUrl = null;
        _expectedUrl = null;
        _expectedNav = 0;
        _ready = false;
        _initializing = false;
        _pdfInputMode = _hostInputEnabled = false;
        var old = _web;
        _web = NewWeb();
        _body.Children.Insert(_body.Children.IndexOf(old), _web);
        _body.Children.Remove(old);
        try { old.Dispose(); } catch { } // a crashed control may refuse; it is unreachable either way
    }

    /// <summary>The live CoreWebView2, or null. A control whose browser process died throws on access: that is treated as
    /// a lost engine (replaced here) instead of an error escaping to the user.</summary>
    private CoreWebView2? TryCore()
    {
        if (!_ready) return null;
        try { return _web.CoreWebView2; }
        catch (InvalidOperationException ex)
        {
            EngineLost("preview control unusable: " + ex.Message);
            return null;
        }
    }

    private bool TryUseRecovery()
    {
        var now = DateTime.UtcNow;
        _recoveries.RemoveAll(t => now - t > RecoveryWindow);
        if (_recoveries.Count >= MaxRecoveries) return false;
        _recoveries.Add(now);
        RecoveryCount++;
        return true;
    }

    private static void LogEngine(string message, string? kind) =>
        Diagnostics.Info("Preview engine", message + (_runtimeVersion != null ? $" (WebView2 Runtime {_runtimeVersion})" : ""), kind);

    /// <summary>The engine can't be used any more: replace it. When it keeps failing, stop retrying by itself and say so.</summary>
    private void EngineLost(string reason)
    {
        LogEngine("engine lost: " + reason, KindName(_currentKind));
        ReplaceWeb();
        if (!TryUseRecovery())
        {
            LogEngine($"engine failed {MaxRecoveries} times within {RecoveryWindow.TotalSeconds:0} s; automatic recovery stopped", KindName(_currentKind));
            Fail("The preview stopped working",
                "The preview engine (Microsoft Edge WebView2) stopped several times in a row. Click Retry to start it again. Details were saved to " + Diagnostics.LogPath);
        }
    }

    /// <summary>Replaces the engine and shows again what was on screen (process crash, hung page).</summary>
    private void Recover(string reason)
    {
        if (_disposed) return;
        var url = _lastUrl;
        EngineLost(reason);
        if (_failed || url == null || !IsVisible) return; // a hidden pane starts again when it is shown
        StatusMessage?.Invoke(this, "The preview engine stopped and was restarted.");
        Navigate(url);
    }

    private void Fail(string title, string text)
    {
        _failed = true;
        _failTitle = title;
        _failText = text;
        ShowFailure();
    }

    private void ShowFailure()
    {
        var url = _lastUrl; // what Retry shows again (ShowInfo forgets it)
        ShowInfo(_failTitle, _failText);
        _lastUrl = url;
        _btnRetry.Visibility = Visibility.Visible;
    }

    /// <summary>Retry button: start over with a fresh engine and a fresh recovery allowance.</summary>
    private void RetryPreview()
    {
        _failed = false;
        _recoveries.Clear();
        if (_ready || _initializing) ReplaceWeb();
        var url = _lastUrl;
        if (_currentPath != null) { var p = _currentPath; _currentPath = null; Load(p); }
        else if (url != null) Navigate(url);
        else Clear();
    }

    private void ArmWatchdog()
    {
        if (_watchdog == null)
        {
            _watchdog = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background, Dispatcher);
            _watchdog.Tick += (_, _) => OnWatchdog();
        }
        _watchdog.Stop();
        _watchdog.Interval = NavigationTimeout;
        _watchdog.Start();
    }

    private void OnWatchdog()
    {
        _watchdog?.Stop();
        if (_disposed || _failed || _lastUrl == null || !IsVisible) return;
        Recover(_ready
            ? $"preview did not finish loading within {NavigationTimeout.TotalSeconds:0} s (page or engine not responding)"
            : $"preview engine did not start within {NavigationTimeout.TotalSeconds:0} s");
    }

    private void OnProcessFailed(int engine, CoreWebView2ProcessFailedEventArgs e)
    {
        string detail;
        try
        {
            detail = $"{e.ProcessFailedKind}, reason {e.Reason}, exit code {e.ExitCode}"
                     + (string.IsNullOrEmpty(e.ProcessDescription) ? "" : ", " + e.ProcessDescription);
        }
        catch (Exception ex) when (ex is NotImplementedException or System.Runtime.InteropServices.COMException or InvalidCastException)
        {
            detail = e.ProcessFailedKind.ToString(); // older runtime without the extended details
        }
        LogEngine("process failed: " + detail, KindName(_currentKind));
        if (engine != _engine || _disposed) return;
        // GPU/utility processes are restarted by the runtime and the page keeps working; these three leave this pane
        // unusable (closed control, dead or hung page) and are recovered with a fresh engine.
        if (e.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited
            or CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)) return;
        var kind = e.ProcessFailedKind;
        // Not inside the failing control's own event: replace it once this call has returned.
        Dispatcher.BeginInvoke(new Action(() => { if (engine == _engine) Recover("process failed: " + kind); }));
    }

    internal bool IsEngineStarted => _ready || _initializing;

    private async Task InitAsync()
    {
        if (_ready || _failed || _initializing) return;
        _initializing = true;
        int engine = _engine;
        var web = _web;
        bool routePdfInput = _nativePdfInput && _currentKind == PreviewKind.Pdf;
        _pdfInputMode = routePdfInput;
        try
        {
            var env = await GetEnvironment();
            if (engine != _engine) return;
            try { _runtimeVersion ??= env.BrowserVersionString; } catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
            CoreWebView2ControllerOptions? options = null;
            if (routePdfInput)
            {
                try
                {
                    options = env.CreateCoreWebView2ControllerOptions();
                    options.AllowHostInputProcessing = true;
                    _hostInputEnabled = true;
                }
                catch (Exception ex) when (ex is NotSupportedException or NotImplementedException or System.Runtime.InteropServices.COMException)
                {
                    options = null;
                    Diagnostics.Info("PDF input", "Host input routing is unavailable; retaining accessibility synchronization.");
                }
            }
            await web.EnsureCoreWebView2Async(env, options);
            if (engine != _engine) return; // released while starting
            var core = web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.Settings.IsWebMessageEnabled = true;
            try { core.Profile.PreferredColorScheme = Theme.IsLight ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark; } catch { }
            PreviewServer.Attach(core);
            core.NavigationStarting += OnNavigationStarting;
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenExternal(e.Uri); };
            core.WebMessageReceived += (_, e) =>
            {
                string? msg = null;
                try { msg = e.TryGetWebMessageAsString(); } catch { }
                switch (msg)
                {
                    case "escape": EscapePressed?.Invoke(this, EventArgs.Empty); break;
                    case "space": SpacePressed?.Invoke(this, EventArgs.Empty); break;
                    case "prev": StepRequested?.Invoke(this, -1); break;
                    case "next": StepRequested?.Invoke(this, +1); break;
                    case "copy-image": CopyImage(); break;
                    case "image-tools": if (_currentPath != null) ImageToolsRequested?.Invoke(this, _currentPath); break;
                    case "pdf-native": // the page-by-page PDF view couldn't open it (e.g. password): use the standard viewer
                        if (_currentPath != null && _currentKind == PreviewKind.Pdf) Navigate(PreviewUrls.FileUrl(_currentPath));
                        break;
                    case { } m when m.StartsWith("scroll:", StringComparison.Ordinal):
                        if (ReportsScroll) RaiseScrolled(m[7..]);
                        break;
                    case "media-ready": StartPlaying(); break;
                    case { } m when m.StartsWith("media-unsupported", StringComparison.Ordinal):
                        // ignore a late message from the page of a file that is no longer shown
                        var from = m.Length > 18 ? m[18..] : null;
                        if (_currentPath != null && _currentKind == PreviewKind.Media && (from == null || from == (WebFolder.Is(_currentPath) ? WebMedia.UrlFor(_currentPath) : PreviewUrls.FileUrl(_currentPath))))
                        {
                            Diagnostics.Info("Media preview", "WebView2 can't decode the file; using Windows Media Foundation", _currentPath);
                            ShowNative(_currentPath);
                        }
                        break;
                }
            };
            // The new page was committed: the engine and a page process are responsive. (Not NavigationCompleted alone: an
            // HTML file's slow remote images can delay that for long, which is not a hang.)
            core.ContentLoading += (_, e) => { if (engine == _engine && e.NavigationId == _expectedNav) _watchdog?.Stop(); };
            core.NavigationCompleted += (_, e) =>
            {
                if (engine != _engine) return;
                if (e.NavigationId == _expectedNav) _watchdog?.Stop(); // finished (or failed, e.g. an error page) without committing content
                if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    LogEngine("preview page failed to load: " + e.WebErrorStatus, KindName(_currentKind));
                if (ReportsScroll && e.IsSuccess) OnScrollPageLoaded(core);
                if (e.IsSuccess && _currentKind == PreviewKind.Pdf && _currentPath != null && SameUrl(core.Source, PreviewUrls.FileUrl(_currentPath)))
                {
                    PdfLoad.Loaded(_currentPath);
                    NativePdfLoaded?.Invoke(this, EventArgs.Empty);
                }
            };
            core.ContainsFullScreenElementChanged += (_, _) => FullScreenChanged?.Invoke(this, core.ContainsFullScreenElement);
            core.ProcessFailed += (_, e) => OnProcessFailed(engine, e);
            _ready = true;
            _initializing = false;
            if (_pendingUrl != null) { var u = _pendingUrl; _pendingUrl = null; Navigate(u); }
            else if (_web.Visibility != Visibility.Visible)
            {
                // Warm up while nothing is shown: the first page on the preview origin starts the page process and compiles
                // viewer.js (~0.7 s), which otherwise lands on the first file the user selects. The pane stays hidden.
                var warm = PreviewUrls.ViewerUrl(new Dictionary<string, string> { ["mode"] = "msg", ["title"] = "" });
                _expectedUrl = warm;
                core.Navigate(warm);
            }
        }
        catch (Exception ex) when (engine != _engine) { Diagnostics.Info("Preview", "engine released while starting: " + ex.Message); }
        catch (Exception ex)
        {
            Diagnostics.Log("Preview engine", ex, "start" + (_runtimeVersion != null ? $" (WebView2 Runtime {_runtimeVersion})" : ""));
            bool missing = ex is WebView2RuntimeNotFoundException || ex.GetType().Name.Contains("RuntimeNotFound");
            // The failed control is not reused, and the shared environment is created again if it was what failed
            // (GetEnvironment): Retry, or selecting another file, starts cleanly.
            var url = _lastUrl ?? _pendingUrl;
            ReplaceWeb();
            _lastUrl = url;
            Fail(missing ? "Microsoft Edge WebView2 Runtime not found" : "The preview engine couldn't start",
                missing
                    ? $"{ProductBranding.Name} uses the WebView2 runtime that ships with Microsoft Edge. Install the 'Evergreen' runtime from Microsoft (a per-user install works without admin), then click Retry."
                    : ex.Message + "\nClick Retry, or select another file, to try again.");
        }
        finally { if (engine == _engine) _initializing = false; }
    }

    /// <summary>Finds the page's main scroller, reports when the user scrolls it and lets the host scroll it. Positions set by the
    /// host are not reported back (that would bounce between the two panes). On a page whose own scripts are off (HTML) the
    /// injected functions still run but its event listeners don't fire, so there the pane polls <c>__flPos</c> instead.</summary>
    private const string ScrollScript = """
        (() => {
          if (window.__flScroll) return; window.__flScroll = true;
          let target = null, placed = null, queued = false;
          const scrollable = e => e && (e.scrollHeight > e.clientHeight + 1 || e.scrollWidth > e.clientWidth + 1);
          const area = e => e === document.scrollingElement ? innerWidth * innerHeight : e.clientWidth * e.clientHeight;
          const main = () => {
            if (target && target.isConnected && scrollable(target)) return target;
            const doc = document.scrollingElement;
            if (scrollable(doc)) return target = doc;
            let best = null, most = 0;
            for (const e of document.body ? document.body.querySelectorAll('*') : []) {
              if (e.clientHeight < 50 || !scrollable(e)) continue;
              const s = getComputedStyle(e);
              if (!/auto|scroll/.test(s.overflowY + s.overflowX)) continue;
              if (area(e) > most) { most = area(e); best = e; }
            }
            return target = best || doc;
          };
          const pos = () => { const t = main(); return t ? Math.round(t.scrollLeft) + ',' + Math.round(t.scrollTop) : ''; };
          document.addEventListener('scroll', ev => {
            const t = ev.target === document ? document.scrollingElement : ev.target;
            if (!(t instanceof Element)) return;
            const m = main();
            if (t !== m) { if (m && area(t) <= area(m)) return; target = t; } // a code block or table scrolling sideways is not the page
            if (queued) return;
            queued = true;
            requestAnimationFrame(() => {
              queued = false;
              const p = pos();
              if (p === placed) { placed = null; return; } // where the host just put it, not the user scrolling
              placed = null;
              if (window.chrome && chrome.webview) chrome.webview.postMessage('scroll:' + p);
            });
          }, { capture: true, passive: true });
          window.__flPos = pos;
          window.__flScrollTo = (x, y) => {
            const t = main();
            if (!t) return '';
            t.scrollLeft = x; t.scrollTop = y;
            return placed = pos();
          };
        })();
        """;

    private System.Windows.Threading.DispatcherTimer? _scrollPoll;
    private string? _polledPos;
    private int _scrollMoves;
    private bool _pollBusy;

    private void OnScrollPageLoaded(CoreWebView2 core)
    {
        _ = core.ExecuteScriptAsync(ScrollScript);
        _polledPos = "0,0"; // a freshly loaded page is at the top
        if (core.Settings.IsScriptEnabled) { _scrollPoll?.Stop(); return; }
        _scrollPoll ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(80), System.Windows.Threading.DispatcherPriority.Background, async (_, _) => await PollScroll(), Dispatcher);
        _scrollPoll.Start();
    }

    private async Task PollScroll()
    {
        if (_pollBusy || !_ready || !ReportsScroll || _web.Visibility != Visibility.Visible) return;
        _pollBusy = true;
        try
        {
            int moves = _scrollMoves;
            var p = await ScrollScriptCall("window.__flPos ? __flPos() : ''");
            if (moves != _scrollMoves || p == null) return; // the host moved it meanwhile; ScrollTo recorded where to
            if (p == _polledPos) return;
            _polledPos = p;
            RaiseScrolled(p);
        }
        finally { _pollBusy = false; }
    }

    private async Task<string?> ScrollScriptCall(string script)
    {
        try
        {
            var json = await _web.CoreWebView2.ExecuteScriptAsync(script);
            return System.Text.Json.JsonSerializer.Deserialize<string?>(json) is { Length: > 0 } s ? s : null;
        }
        catch { return null; } // navigated away or disposed
    }

    private void RaiseScrolled(string pos)
    {
        var xy = pos.Split(',');
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (xy.Length == 2 && double.TryParse(xy[0], System.Globalization.NumberStyles.Float, inv, out var x)
            && double.TryParse(xy[1], System.Globalization.NumberStyles.Float, inv, out var y))
            Scrolled?.Invoke(this, new Point(x, y));
    }

    /// <summary>Scrolls the page's main scroller to a position reported by another pane's <see cref="Scrolled"/>.</summary>
    public async void ScrollTo(Point p)
    {
        if (!_ready || _web.Visibility != Visibility.Visible) return;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        int moves = ++_scrollMoves;
        var now = await ScrollScriptCall($"window.__flScrollTo ? __flScrollTo({p.X.ToString(inv)}, {p.Y.ToString(inv)}) : ''");
        if (moves == _scrollMoves && now != null) _polledPos = now;
    }

    /// <summary>Raises <see cref="Scrolled"/> with where the page is now (e.g. when syncing is switched on).</summary>
    public async void RequestScrollReport()
    {
        if (!_ready || _web.Visibility != Visibility.Visible) return;
        if (await ScrollScriptCall("window.__flPos ? __flPos() : ''") is { } p) RaiseScrolled(p);
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (e.Uri == "about:blank") return;
        if (_expectedUrl != null && SameUrl(e.Uri, _expectedUrl)) { _expectedNav = e.NavigationId; return; }
        // Page-initiated redirects (meta refresh etc.): just block them.
        if (!e.IsUserInitiated) { e.Cancel = true; return; }
        // A link was clicked inside a preview: never navigate the preview away; open it outside instead.
        e.Cancel = true;
        OpenExternal(e.Uri);
    }

    private static bool SameUrl(string a, string b)
    {
        if (Uri.TryCreate(a, UriKind.Absolute, out var ua) && Uri.TryCreate(b, UriKind.Absolute, out var ub))
            return string.Equals(ua.GetLeftPart(UriPartial.Query), ub.GetLeftPart(UriPartial.Query), StringComparison.OrdinalIgnoreCase);
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private void OpenExternal(string url)
    {
        var local = PreviewUrls.PathFromUrl(url);
        if (local != null) { Shell.Open(local); return; }
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            if (url.StartsWith(PreviewUrls.Origin, StringComparison.OrdinalIgnoreCase)) return;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }

    private void Navigate(string url)
    {
        _lastUrl = url;
        if (_failed) { ShowFailure(); return; }
        HideNative();
        if (_formsHost != null) _formsHost.Visibility = Visibility.Collapsed;
        _btnRetry.Visibility = Visibility.Collapsed;
        _info.Visibility = Visibility.Collapsed;
        var core = TryCore(); // null when not started, or when its engine was just found dead (and replaced)
        if (_failed) { ShowFailure(); return; }
        _web.Visibility = Visibility.Visible;
        if (core == null)
        {
            _pendingUrl = url;
            ShowInfoKeepWeb("Loading preview…");
            if (IsVisible)
            {
                ArmWatchdog(); // an engine that never finishes starting is recovered too
                _ = InitAsync(); // after ReleaseEngine, the first preview starts it again
            }
            return;
        }
        try
        {
            // only rendered HTML can run its own scripts; SVG goes through the viewer as an <img>, where scripts never run
            bool scripts = _currentKind != PreviewKind.Html || (Settings?.HtmlScripts ?? false);
            core.Settings.IsScriptEnabled = scripts;
            _expectedUrl = url;
            _expectedNav = 0;
            ArmWatchdog();
            core.Navigate(url);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            // the browser process died between the check and the call
            Recover("navigation refused: " + ex.Message);
        }
    }

    private void ShowInfoKeepWeb(string title)
    {
        _info.Visibility = Visibility.Visible;
        _infoTitle.Text = title;
        _infoText.Text = "";
    }

    /// <summary>Navigates the web view away from a preview that is no longer shown (frees the page). Never throws.</summary>
    private void BlankWeb()
    {
        _watchdog?.Stop();
        _lastUrl = null;
        if (TryCore() is not { } core) return;
        _expectedUrl = "about:blank";
        try { core.Navigate("about:blank"); }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { } // dead engine: replaced on next use
    }

    private void ShowInfo(string title, string text)
    {
        _pendingUrl = null;
        _shellHost?.Unload();
        HideNative();
        if (_formsHost != null) _formsHost.Visibility = Visibility.Collapsed;
        _web.Visibility = Visibility.Collapsed;
        BlankWeb();
        _btnRetry.Visibility = Visibility.Collapsed;
        _info.Visibility = Visibility.Visible;
        _infoTitle.Text = title;
        _infoText.Text = text;
    }

    private void UpdateActions()
    {
        bool file = _currentPath != null && File.Exists(_currentPath);
        bool web = WebFolder.Is(_currentPath);
        _btnDownload.Visibility = web && !_showPopOut ? Visibility.Visible : Visibility.Collapsed;
        _btnOpen.Visibility = _currentPath != null && !web ? Visibility.Visible : Visibility.Collapsed;
        _btnPopOut.Visibility = file ? Visibility.Visible : Visibility.Collapsed;
        _btnScripts.Visibility = file && _currentKind == PreviewKind.Html ? Visibility.Visible : Visibility.Collapsed;
        _btnSlideText.Visibility = file && _currentKind == PreviewKind.ShellHandler && Core.SlideText.Supports(_currentPath!) ? Visibility.Visible : Visibility.Collapsed;
        Theme.SetButtonText(_btnSlideText, _slideText ? "Slides" : "Text");
        _btnSlideText.ToolTip = _slideText ? "Show the slides again" : "Show the text of the slides, to select and copy it";
        bool scripts = Settings?.HtmlScripts ?? false;
        Theme.SetButtonText(_btnScripts, scripts ? "Scripts on" : "Scripts off");
        bool motw = false;
        if (file) { try { motw = Native.HasMarkOfTheWeb(_currentPath!); } catch { } }
        _btnUnblock.Visibility = motw ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>A presentation is shown as text instead of by the Windows preview, whose slides are pictures.</summary>
    private bool _slideText;
    internal Button SlideTextButton => _btnSlideText;

    private void ToggleSlideText()
    {
        if (_currentPath is not { } path || _currentKind != PreviewKind.ShellHandler) return;
        if (_slideText) { _slideText = false; BlankWeb(); ShowShellHandler(path); }
        else ShowSlideText(path);
        UpdateActions();
    }

    private void ShowSlideText(string path)
    {
        _slideText = true;
        _shellHost?.Unload();
        Navigate(PreviewUrls.ViewerUrl(new Dictionary<string, string> { ["mode"] = "view", ["kind"] = "slides", ["name"] = Path.GetFileName(path), ["api"] = PreviewUrls.ApiUrl("slides", path) }));
    }

    private void ToggleScripts()
    {
        if (Settings == null) return;
        Settings.HtmlScripts = !Settings.HtmlScripts;
        if (Settings.HtmlScripts)
            StatusMessage?.Invoke(this, "Scripts are now allowed in HTML previews. Only do this for files you trust.");
        Reload();
    }

    private void UnblockCurrent()
    {
        if (_currentPath == null) return;
        if (Native.Unblock(_currentPath)) StatusMessage?.Invoke(this, $"Unblocked '{Path.GetFileName(_currentPath)}'.");
        else StatusMessage?.Invoke(this, "Couldn't unblock the file.");
        UpdateActions();
    }

    /// <summary>New colours without reloading the page: it keeps its place, and media keeps playing.</summary>
    void ILookChanged.LookChanged()
    {
        try
        {
            _web.DefaultBackgroundColor = Theme.DrawingColor("Bg1");
            if (!_ready || _web.CoreWebView2 is not { } core) return;
            core.Profile.PreferredColorScheme = Theme.IsLight ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
            // only Fyltrix's own viewer pages; a previewed web page keeps its colours
            var set = string.Concat(Theme.ViewerColours.Select(c => $"s.setProperty('{c.Name}','{c.Value}');"));
            _ = core.ExecuteScriptAsync("if (document.querySelector('link[href*=\"viewer.css\"]')) { const s = document.documentElement.style; " + set + " }");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { } // the engine is stopping; a new one starts in the new colours
    }

    public void Reload()
    {
        var p = _currentPath;
        _currentPath = null;
        if (p != null) Show(p, delayMs: 0);
    }

    /// <summary>Shows a file or folder. Rapid calls (arrow keys) are debounced.</summary>
    public async void Show(string? path, int delayMs = 90)
    {
        int v = ++_version;
        if (delayMs > 0) await Task.Delay(delayMs);
        // back on the UI thread even when called before WPF's message loop installed its synchronisation context
        if (!Dispatcher.CheckAccess()) { _ = Dispatcher.BeginInvoke(() => { if (v == _version) Show(path, 0); }); return; }
        if (v != _version) return;
        if (path != null && string.Equals(path, _currentPath, StringComparison.OrdinalIgnoreCase)) return;
        Load(path);
    }

    /// <summary>Shows a title and message instead of a file (e.g. while an archive entry is being extracted).</summary>
    public void ShowMessage(string title, string text)
    {
        ++_version;
        _shellHost?.Unload();
        _currentPath = null;
        FileShown?.Invoke(this, null);
        _currentKind = PreviewKind.None;
        _title.Text = title;
        _title.ToolTip = null;
        ShowInfo(title, text);
        UpdateActions();
    }

    public void Clear()
    {
        ++_version;
        _currentPath = null;
        FileShown?.Invoke(this, null);
        _title.Text = "";
        ShowInfo("No file selected", "Select a file to preview it here.");
        UpdateActions();
    }

    /// <summary>Lets go of a file that is about to be renamed, moved or deleted.</summary>
    public bool ReleaseIfShowing(IEnumerable<string> paths)
    {
        if (_currentPath == null) return false;
        foreach (var p in paths)
        {
            var a = p.TrimEnd('\\');
            if (_currentPath.Equals(a, StringComparison.OrdinalIgnoreCase) ||
                _currentPath.StartsWith(a + "\\", StringComparison.OrdinalIgnoreCase))
            {
                Clear();
                return true;
            }
        }
        return false;
    }

    private void Load(string? path)
    {
        _shellHost?.Unload();
        _slideText = false;
        _currentPath = path;
        if (path == null) { Clear(); return; }
        if (_playPath != path) _playPath = null; // something else is shown now
        FileShown?.Invoke(this, File.Exists(path) ? path : null);

        _title.Text = UI.FolderView.NameOf(path);
        _title.ToolTip = path;

        if (WebFolder.Is(path)) { LoadWeb(path); return; }

        if (Directory.Exists(path))
        {
            _currentKind = PreviewKind.None;
            UpdateActions();
            ShowInfo(_title.Text, path);
            int v = _version;
            Task.Run(() =>
            {
                try
                {
                    var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
                    int dirs = Directory.EnumerateDirectories(path, "*", opts).Take(100000).Count();
                    int files = Directory.EnumerateFiles(path, "*", opts).Take(100000).Count();
                    return $"{dirs} folder{(dirs == 1 ? "" : "s")}, {files} file{(files == 1 ? "" : "s")}\n{path}";
                }
                catch (Exception ex) { return ex.Message; }
            }).ContinueWith(t =>
            {
                if (v == _version && _currentPath == path) _infoText.Text = t.Result;
            }, TaskScheduler.FromCurrentSynchronizationContext());
            return;
        }
        if (!File.Exists(path)) { ShowInfo("File not found", path); UpdateActions(); return; }

        _currentKind = FileKinds.KindFor(path, false);
        // Choosing a file is an explicit retry after an engine failure (fresh engine; the shared environment is created
        // again if that was what failed). Automatic recoveries stay bounded separately.
        if (_failed) _failed = false;
        if ((_ready || _initializing) && _pdfInputMode != (_nativePdfInput && _currentKind == PreviewKind.Pdf))
            ReleaseEngine(); // preserve ordinary input handling when replacing a PDF with another format
        UpdateActions();
        var name = Path.GetFileName(path);
        var src = PreviewUrls.FileUrl(path);

        switch (_currentKind)
        {
            case PreviewKind.Pdf:
            case PreviewKind.Html:
                Navigate(src);
                break;
            case PreviewKind.NativeMedia:
                ShowNative(path);
                break;
            case PreviewKind.ShellHandler:
                ShowShellHandler(path);
                break;
            default:
                var q = new Dictionary<string, string>
                {
                    ["mode"] = "view",
                    ["src"] = src,
                    ["kind"] = KindName(_currentKind),
                    ["name"] = name,
                    ["lang"] = FileKinds.LanguageFor(path),
                };
                if (_currentKind == PreviewKind.Archive) q["api"] = PreviewUrls.ApiUrl("archive", path);
                if (_currentKind is PreviewKind.Image or PreviewKind.Svg)
                {
                    q["props"] = PreviewUrls.ApiUrl("props", path, "g=image");
                    if (Core.Imaging.ImageService.NeedsTranscode.Contains(Path.GetExtension(path))) q["render"] = PreviewUrls.ApiUrl("image", path);
                }
                if (_currentKind == PreviewKind.Media)
                {
                    bool audio = FileKinds.IsAudio(path);
                    q["props"] = PreviewUrls.ApiUrl("props", path, audio ? "g=audio" : "g=video");
                    q["thumb"] = PreviewUrls.ApiUrl("thumb", path, "s=512");
                    if (!audio && Core.Media.Subtitles.FindSidecar(path) is { } subs) q["subs"] = PreviewUrls.FileUrl(subs);
                }
                Navigate(PreviewUrls.ViewerUrl(q));
                break;
        }
    }

    // ---- played from a web server ----

    /// <summary>The pane beside the files, not a window of its own: there the toolbar has Download.</summary>
    private readonly bool _showPopOut;

    public event EventHandler<string>? DownloadRequested;
    /// <summary>The subtitles found beside a video on a server (address → address).</summary>
    internal static readonly Dictionary<string, string?> WebSubtitles = new(StringComparer.Ordinal);
    /// <summary>To be played, not only shown, as soon as it is loaded.</summary>
    private string? _playPath;

    /// <summary>By name alone: nothing is asked from the server.</summary>
    private static PreviewKind MediaKind(string name) => Path.GetExtension(name).Equals(".ts", StringComparison.OrdinalIgnoreCase) ? PreviewKind.NativeMedia : FileKinds.KindFor(name, false);
    internal static bool IsPlayable(string name) => MediaKind(name) is PreviewKind.Media or PreviewKind.NativeMedia;

    private void LoadWeb(string address)
    {
        var name = WebFolder.Name(address);
        _currentKind = MediaKind(name);
        if (_failed) _failed = false;
        if ((_ready || _initializing) && _pdfInputMode) ReleaseEngine();
        UpdateActions();
        if (_currentKind == PreviewKind.NativeMedia) { ShowNative(address); return; }
        var q = new Dictionary<string, string> { ["mode"] = "view", ["src"] = WebMedia.UrlFor(address), ["kind"] = "media", ["name"] = name, ["web"] = "1" };
        if (WebSubtitles.GetValueOrDefault(address) is { } subtitles) q["subs"] = WebMedia.UrlFor(subtitles);
        Navigate(PreviewUrls.ViewerUrl(q));
    }

    /// <summary>Plays a file of a web server from its start, also when it is shown already.</summary>
    internal void Play(string address)
    {
        _playPath = address;
        if (_currentPath == address) StartPlaying();
        else Show(address, delayMs: 0);
    }

    private async void StartPlaying()
    {
        if (_playPath == null || _playPath != _currentPath) return;
        if (_native is { Visibility: Visibility.Visible }) { _playPath = null; _native.Play(); return; }
        try
        {
            if (!_ready || _web.CoreWebView2 is not { } core) return; // the page says when it is ready
            _web.Focus();
            // as if the user had clicked: a page may not start sound by itself
            var address = _playPath;
            var answer = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", "{\"expression\":\"!!(activeMedia && activeMedia.readyState > 0 && (activeMedia.play(), 1))\",\"userGesture\":true}");
            if (_playPath == address && answer.Contains("\"value\":true", StringComparison.Ordinal)) _playPath = null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
    }

    private void ShowShellHandler(string path)
    {
        _pendingUrl = null;
        _watchdog?.Stop();
        _lastUrl = null;
        _web.Visibility = Visibility.Collapsed;
        _info.Visibility = Visibility.Collapsed;
        ShellHost();
        _formsHost!.Visibility = Visibility.Visible;
        // the WinForms panel needs a real size before the handler attaches
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_currentPath != path || _slideText) return;
            var err = _shellHost!.Show(path);
            if (err != null)
            {
                if (Core.SlideText.Supports(path)) { ShowSlideText(path); _btnSlideText.Visibility = Visibility.Collapsed; return; } // without PowerPoint: at least the text
                if (_formsHost != null) _formsHost.Visibility = Visibility.Collapsed;
                ShowInfo("No preview available", err + "\nYou can still open it with the Open button.");
            }
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void ShowDiff(string left, string right)
    {
        _shellHost?.Unload();
        _currentPath = null;
        FileShown?.Invoke(this, null);
        _currentKind = PreviewKind.Text;
        _failed = false; // an explicit request is a retry after an engine failure
        _title.Text = "Text compare";
        UpdateActions();
        var q = new Dictionary<string, string>
        {
            ["mode"] = "diff",
            ["a"] = PreviewUrls.FileUrl(left),
            ["b"] = PreviewUrls.FileUrl(right),
            ["an"] = Path.GetFileName(left),
            ["bn"] = Path.GetFileName(right),
        };
        Navigate(PreviewUrls.ViewerUrl(q));
    }

    private static string KindName(PreviewKind k) => k switch
    {
        PreviewKind.Markdown => "markdown",
        PreviewKind.Json => "json",
        PreviewKind.Code => "code",
        PreviewKind.Text => "text",
        PreviewKind.Csv => "csv",
        PreviewKind.Docx => "docx",
        PreviewKind.Xlsx => "xlsx",
        PreviewKind.Image or PreviewKind.Svg => "image",
        PreviewKind.Media => "media",
        PreviewKind.Archive => "archive",
        _ => "auto",
    };

    private void ShowNative(string path)
    {
        _pendingUrl = null;
        _shellHost?.Unload();
        if (_formsHost != null) _formsHost.Visibility = Visibility.Collapsed;
        _info.Visibility = Visibility.Collapsed;
        BlankWeb();
        _web.Visibility = Visibility.Collapsed;
        var native = NativePlayer();
        native.Visibility = Visibility.Visible;
        native.Open(path, play: _playPath == path);
        _playPath = null;
        native.Focus();
    }

    private void HideNative()
    {
        if (_native == null || _native.Visibility != Visibility.Visible && _native.CurrentPath == null) return;
        _native.Close();
        _native.Visibility = Visibility.Collapsed;
    }

    /// <summary>Called by the host after it left fullscreen by itself (e.g. Esc on the window).</summary>
    public void FullScreenEnded()
    {
        _native?.ExitedFullScreen();
        try
        {
            if (TryCore() is { } core && core.ContainsFullScreenElement) _ = core.ExecuteScriptAsync("document.exitFullscreen && document.exitFullscreen()");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { }
    }

    /// <summary>Copies the current image to the clipboard as a picture (for pasting into documents) and as a file.</summary>
    private async void CopyImage()
    {
        var path = _currentPath;
        if (path == null) return;
        try
        {
            var bmp = await Task.Run(() => Core.Imaging.ImageService.Load(path, 16384));
            var data = new DataObject();
            data.SetImage(bmp);
            var files = new System.Collections.Specialized.StringCollection { path };
            data.SetFileDropList(files);
            Clipboard.SetDataObject(data, true);
            StatusMessage?.Invoke(this, $"Copied the image ({bmp.PixelWidth} × {bmp.PixelHeight}).");
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
            StatusMessage?.Invoke(this, "Couldn't copy the image: " + ex.Message);
        }
    }

    public void DisposeWeb()
    {
        _disposed = true;
        _engine++; // nothing may restart or recover this pane's engine any more
        _watchdog?.Stop();
        _scrollPoll?.Stop();
        _native?.Close();
        _shellHost?.Unload();
        try { _web.Dispose(); } catch { }
    }
}
