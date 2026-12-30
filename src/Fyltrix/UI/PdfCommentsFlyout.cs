using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Core.Pdf;
using Fyltrix.Preview;

namespace Fyltrix.UI;

/// <summary>Per-document read-only comments, shown on demand above the native browser airspace.</summary>
internal sealed class PdfCommentsFlyout : IDisposable
{
    private readonly Window _window;
    private readonly PdfCommentsPanel _panel;
    private readonly Func<string> _path;
    private readonly PreviewPane _pane;
    private readonly bool _hideWhenEmpty, _docked;
    internal Button Button { get; }
    internal PdfCommentsPanel Panel => _panel;
    internal Popup Popup { get; }
    /// <summary>The card showing the chosen comment, next to this document's viewer.</summary>
    internal PdfAnnotationPopup Card { get; }
    /// <summary>Outline around a comment whose position was confirmed exactly.</summary>
    internal PdfAnnotationHighlight Highlight { get; }
    /// <summary>A reveal scrolled the native viewer (Compare aligns the other side).</summary>
    internal event Action? NativeScrolled;
    /// <summary>A reveal is about to scroll this document natively (Compare marks this side as the user's choice, so
    /// synchronization follows it instead of pulling it back).</summary>
    internal event Action? NativeScrolling;
    internal Task RevealTask { get; private set; } = Task.CompletedTask;
    internal RevealResult? LastReveal { get; private set; }
    /// <summary>The comment that is shown in the PDF, its document, and how exactly its place was found.</summary>
    internal PdfComment? ShownComment { get; private set; }
    internal string? ShownPath { get; private set; }
    internal string LocationNote { get; private set; } = "";
    /// <summary>Beside a list there is no card; the list says how exactly the place was found.</summary>
    internal event Action? LocationChanged;
    private CancellationTokenSource? _reveal;
    /// <summary>Raised after the card opened for a chosen comment (precise navigation hooks in here).</summary>
    internal event Action<PdfComment>? CommentShown;

    /// <param name="hideWhenEmpty">Preview pane: no button for PDFs without comments, so the header stays uncluttered.</param>
    /// <param name="docked">Compare: the list is in the window's sidebar. No button and no popup for it, only the card and the outline.</param>
    internal PdfCommentsFlyout(Window window, PreviewPane pane, PdfCommentsPanel panel, Func<string> path, bool hideWhenEmpty = false, bool docked = false)
    {
        _docked = docked;
        _window = window; _panel = panel; _path = path; _pane = pane; _hideWhenEmpty = hideWhenEmpty;
        Card = new PdfAnnotationPopup(pane) { TakesFocus = !docked };
        Highlight = new PdfAnnotationHighlight(pane, docked ? "Review" : "Accent");
        Card.Popup.Closed += (_, _) => { if (Card.Comment == null && !_docked) StopReveal(); }; // closed by the user (not re-placed); beside a list the outline stays
        Button = Theme.SmallButton("\uE90A", "Comments", "Show PDF comments");
        if (docked)
        {
            Popup = new Popup();
            Listen();
            return;
        }
        pane.AddHeaderAction(Button);
        var close = Theme.SmallButton("\uE711", "", "Close comments");
        var header = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        header.Children.Add(close);
        var content = new DockPanel();
        DockPanel.SetDock(header, Dock.Top); content.Children.Add(header); content.Children.Add(panel);
        Popup = new Popup
        {
            PlacementTarget = Button, Placement = PlacementMode.Bottom, StaysOpen = false,
            AllowsTransparency = true, PopupAnimation = PopupAnimation.None,
            Child = new Border { Width = 370, Padding = new Thickness(6), Background = Theme.Brush("Bg2"),
                BorderBrush = Theme.Brush("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = content },
        };
        Button.Click += Toggle;
        close.Click += (_, _) => { Close(); Button.Focus(); };
        content.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true; Close(); Button.Focus();
        };
        Popup.Opened += (_, _) => { close.Focus(); _panel.RestorePosition(); };
        Listen();
    }

    private void Listen()
    {
        _panel.StateChanged += Update;
        _panel.CommentRequested += ShowComment;
        _pane.IsVisibleChanged += PaneVisibilityChanged;
        _pane.SizeChanged += PaneSizeChanged; // the sidebar opened, or a line between was dragged: the card and outline would be beside it
        _window.LocationChanged += CloseOnChange;
        _window.SizeChanged += CloseOnChange;
        _window.StateChanged += CloseOnChange;
        Update(this, EventArgs.Empty);
    }

    private void PaneSizeChanged(object sender, SizeChangedEventArgs e) { if (_docked) CloseOnChange(sender, e); }

    /// <summary>Reads the comments again if the file changed since.</summary>
    internal void ReadAgainIfChanged()
    {
        var path = _path();
        if (_panel.IsCurrent(path)) return;
        bool navigation = _panel.NavigationAvailable;
        _panel.ShowFile(path);
        _panel.NavigationAvailable = navigation;
    }

    private void Toggle(object sender, RoutedEventArgs args)
    {
        if (Popup.IsOpen) { Close(); return; }
        ReadAgainIfChanged(); // comments added since the document was read
        Popup.HorizontalOffset = Math.Min(0, Button.ActualWidth - 370);
        Popup.IsOpen = true;
        _ = PrewarmWhenRead();
    }

    /// <summary>Shows a chosen comment: the list makes room for the card, which belongs to this document only.</summary>
    private void ShowComment(PdfComment comment)
    {
        Close();
        StopReveal();
        var path = _path();
        (ShownComment, ShownPath) = (comment, path);
        Say("Finding the comment…");
        var cancellation = _reveal = new CancellationTokenSource();
        RevealTask = RevealAsync(comment, path, _panel.InPlace, cancellation.Token);
        CommentShown?.Invoke(comment);
    }

    private void Say(string note, Rect? beside = null)
    {
        LocationNote = note;
        if (!_docked) Card.Show(ShownComment!, ShownPath!, beside, note);
        LocationChanged?.Invoke();
    }

    /// <summary>Scrolls the native viewer to the comment and places the card (and, when exact, the outline) by it.
    /// A newer comment, another document or a closed card makes the result obsolete; it is then ignored.</summary>
    private async Task RevealAsync(PdfComment comment, string path, bool inPlace, CancellationToken cancellation)
    {
        var result = new RevealResult(RevealLevel.Unavailable, null, Rect.Empty, "the native PDF viewer isn't showing this document");
        // chosen before the viewer was there: the comments are read faster than a large PDF is shown
        for (int i = 0; i < 100 && !_pane.ShowsNativePdf && !cancellation.IsCancellationRequested && string.Equals(_pane.CurrentPath, path, StringComparison.OrdinalIgnoreCase); i++) await Task.Delay(80);
        if (cancellation.IsCancellationRequested) return;
        if (_pane.ShowsNativePdf && string.Equals(_pane.CurrentPath, path, StringComparison.OrdinalIgnoreCase) && _panel.PageGeometry.Count > 0)
        {
            if (!inPlace)
            {
                await Highlight.Page.DropViewersBoxAsync();
                if (cancellation.IsCancellationRequested) return;
                NativeScrolling?.Invoke();
            }
            if (comment.Target is { } target && await Highlight.ShowByLayoutAsync(target, comment.Page, _panel.PageGeometry, bring: !inPlace,
                () => NativePdfLocator.RevealAsync(_pane.Web.Handle, comment.Page, comment.Target, _panel.PageGeometry, cancellation, move: false)))
            {
                if (cancellation.IsCancellationRequested || !ReferenceEquals(_docked ? ShownComment : Card.Comment, comment)) return;
                LastReveal = new RevealResult(RevealLevel.Exact, null, Rect.Empty, "by the viewer's layout");
                Say("", Highlight.Area.IsEmpty ? null : Highlight.Area);
                return; // in Compare the other side follows by itself when this one has moved
            }
            if (cancellation.IsCancellationRequested) return;
            result = await NativePdfLocator.RevealAsync(_pane.Web.Handle, comment.Page, comment.Target, _panel.PageGeometry, cancellation, move: !inPlace);
        }
        if (cancellation.IsCancellationRequested || !ReferenceEquals(_docked ? ShownComment : Card.Comment, comment) || !string.Equals(ShownPath, path, StringComparison.OrdinalIgnoreCase)) return;
        LastReveal = result;
        if (inPlace) { Say(""); if (result.Level >= RevealLevel.Vertical) await Highlight.ShowAsync(result, bring: false); return; } // nothing moves, and the user knows where it is
        else if (result.Level >= RevealLevel.Vertical) NativeScrolled?.Invoke();
        else _panel.RequestPage(comment); // Compare's page estimate (no-op where page navigation isn't available)

        var area = result.Target is { } screen ? ToViewer(screen) : null;
        switch (result.Level)
        {
            case RevealLevel.Exact when area is { } exact:
                Say("", exact);
                await Highlight.ShowAsync(result);
                break;
            case RevealLevel.Vertical when area != null && await Highlight.ShowAsync(result): // for example on a page wider than the viewer
                if (!cancellation.IsCancellationRequested) Say("", Highlight.Area.IsEmpty ? null : Highlight.Area);
                break;
            case RevealLevel.Vertical or RevealLevel.Exact when area is { } band:
                if (cancellation.IsCancellationRequested) return;
                // Beside the viewer's right edge at the comment's height; nothing is outlined.
                Say("Scrolled to the comment. Its horizontal position couldn't be confirmed, so it isn't outlined.",
                    new Rect(Math.Max(0, _pane.ActualWidth - 2), band.Y, 0, band.Height));
                break;
            default:
                Say(_panel.NavigationAvailable
                    ? "Scrolled to the comment's page; its exact position couldn't be confirmed."
                    : $"Go to page {comment.Page} with the PDF's own page controls; the comment's position couldn't be confirmed.");
                Diagnostics.Info("PDF comments", $"reveal fell back ({result.Level}: {result.Detail})");
                break;
        }
    }

    /// <summary>Screen pixels (from accessibility) to device-independent units relative to the viewer.</summary>
    private Rect? ToViewer(Rect screen)
    {
        try
        {
            if (PresentationSource.FromVisual(_pane) == null) return null;
            var a = _pane.PointFromScreen(new Point(screen.Left, screen.Top));
            var b = _pane.PointFromScreen(new Point(screen.Right, screen.Bottom));
            return new Rect(a, b);
        }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>Once the comments are read, start the viewer's page-layout data so choosing a comment is quick.</summary>
    private async Task PrewarmWhenRead()
    {
        var path = _path();
        await _panel.LoadTask;
        if (_pane.ShowsNativePdf && string.Equals(_pane.CurrentPath, path, StringComparison.OrdinalIgnoreCase) && _panel.PageGeometry.Count > 0)
            NativePdfLocator.Prewarm(_pane.Web.Handle, _panel.PageGeometry);
    }

    /// <summary>Compare outlines only in the document being worked on, so there is never more than one box to look for. Coming back, the
    /// chosen comment is outlined again; the page stays where it is.</summary>
    internal void OutlineIfActive(bool active)
    {
        if (!active) { _reveal?.Cancel(); Highlight.Hide(); _ = Highlight.Page.DropViewersBoxAsync(); return; }
        if (ShownComment is not { } comment || ShownPath is not { } path || Highlight.IsShown || _reveal is { IsCancellationRequested: false } && !RevealTask.IsCompleted) return;
        _reveal?.Cancel();
        var cancellation = _reveal = new CancellationTokenSource();
        RevealTask = RevealAsync(comment, path, inPlace: true, cancellation.Token);
    }

    private void StopReveal()
    {
        _reveal?.Cancel();
        _reveal = null;
        Highlight.Hide();
    }

    /// <summary>Preview pane: shows the comments of the file now previewed (null/non-PDF hides the button). Large PDFs
    /// are only read when the comments are opened, so ordinary browsing never pays for parsing them.</summary>
    internal void ShowDocument(string? path)
    {
        StopReveal();
        Card.Close();
        if (string.IsNullOrEmpty(path) || FileKinds.KindFor(path, false) != PreviewKind.Pdf) { _panel.ShowFile(""); return; }
        bool small;
        try { small = new System.IO.FileInfo(path).Length <= AutoReadLimit; } catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) { small = false; }
        _panel.ShowFile(path, load: small);
    }

    /// <summary>Largest PDF whose comments are read as soon as it is previewed (tests lower it).</summary>
    internal static long AutoReadLimit = 30L * 1024 * 1024;

    private void PaneVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!_pane.IsVisible) { Close(); StopReveal(); Card.Close(); }
    }

    private void Update(object? sender, EventArgs args)
    {
        // A card for another document (or for a document that is gone) never stays open.
        if (ShownPath != null && !string.Equals(ShownPath, _path(), StringComparison.OrdinalIgnoreCase)) { StopReveal(); Card.Close(); ShownComment = null; ShownPath = null; LocationNote = ""; }
        bool empty = _panel.HasResult && _panel.Comments.Count == 0;
        Button.Visibility = _panel.Visibility == Visibility.Visible && !(_hideWhenEmpty && empty) ? Visibility.Visible : Visibility.Collapsed;
        Theme.SetButtonText(Button, _panel.Comments.Count == 0 ? "Comments" : $"Comments ({_panel.Comments.Count})");
        Button.ToolTip = "Show comments for " + System.IO.Path.GetFileName(_path());
        if (Button.Visibility != Visibility.Visible) Close();
    }

    private void CloseOnChange(object? sender, EventArgs args)
    {
        Close();
        if (!_docked) StopReveal(); // beside a list the outline stays, and finds its new place
        Card.Close();
    }

    internal void Close() => Popup.IsOpen = false;

    public void Dispose()
    {
        Close();
        StopReveal();
        Highlight.Dispose();
        Card.Dispose();
        _panel.CommentRequested -= ShowComment;
        _pane.IsVisibleChanged -= PaneVisibilityChanged;
        _pane.SizeChanged -= PaneSizeChanged;
        _panel.StopLoading();
        _panel.StateChanged -= Update;
        Button.Click -= Toggle;
        _window.LocationChanged -= CloseOnChange;
        _window.SizeChanged -= CloseOnChange;
        _window.StateChanged -= CloseOnChange;
    }
}
