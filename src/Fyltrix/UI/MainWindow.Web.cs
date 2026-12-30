using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;
using Fyltrix.Core.Archives;
using Fyltrix.Core.Web;
using Fyltrix.Preview;

namespace Fyltrix.UI;

/// <summary>Files and folders of a web server on the clipboard or being dragged. Their contents come only when they are put somewhere.</summary>
internal static class WebItems
{
    private const string Format = "Fyltrix.WebItems";

    internal static DataObject Data(IEnumerable<FileItem> items)
    {
        var list = items.Select(i => new WebEntry(i.FullPath, i.Name, i.IsDirectory, i.Size, i.Modified)).ToList();
        var data = new DataObject();
        data.SetData(Format, new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(list)));
        data.SetData(DataFormats.UnicodeText, string.Join(Environment.NewLine, list.Select(e => e.Url))); // for other programs
        return data;
    }

    internal static bool In(IDataObject? data) => data?.GetDataPresent(Format) == true;

    /// <summary>What another program put there is checked like a typed address.</summary>
    internal static List<WebEntry>? Read(IDataObject? data)
    {
        if (!In(data) || data!.GetData(Format) is not MemoryStream stream) return null;
        try
        {
            var list = JsonSerializer.Deserialize<List<WebEntry>>(stream.ToArray())?.Where(e => e is { Name: not null, Url: not null } && WebFolder.TryParse(e.Url, out _)).ToList();
            return list is { Count: > 0 } ? list : null;
        }
        catch (JsonException) { return null; }
    }
}

/// <summary>Folders on web servers: play, open, preview and download. Navigation is the same as for any folder.</summary>
public sealed partial class MainWindow
{
    /// <summary>A larger file isn't fetched just to be looked at or opened.</summary>
    private const long WebOpenLimit = 100L * 1024 * 1024, WebPreviewLimit = 32L * 1024 * 1024;

    private CancellationTokenSource? _webPreview;
    /// <summary>Temporary copies of this session, by address.</summary>
    private readonly Dictionary<string, string> _webCopies = new(StringComparer.Ordinal);
    internal Func<string?>? PickDownloadFolderForTest { get; set; }
    /// <summary>Tests: instead of starting the player (program, address).</summary>
    internal Action<string, string>? PlayInForTest { get; set; }
    /// <summary>Tests: opens the temporary copy instead of its program.</summary>
    internal Action<string>? OpenWebCopyForTest { get; set; }

    private void AddWebMenuItems(ContextMenu m, FolderView view, IList<FileItem> sel)
    {
        if (sel.Count == 0)
        {
            var here = view.CurrentPath;
            m.Items.Add(Theme.MenuItem("Refresh", "\uE72C", RefreshActive, Keys("Refresh")).Id("refresh"));
            m.Items.Add(new Separator());
            m.Items.Add(Theme.MenuItem("Open in browser", LocationIcons.Web, () => Shell.Open(here + "/")).Id("open-browser"));
            m.Items.Add(Theme.MenuItem("Copy address", "\uE8C8", () => SetClipboardText(here + "/")).Id("copy-folder-path"));
            if (!IsFavourite(here)) m.Items.Add(Theme.MenuItem("Add folder to Favourites", "\uE734", () => AddFavourite(here)).Id("favourite-add-folder"));
            return;
        }
        var first = sel[0];
        bool single = sel.Count == 1, plays = single && !first.IsDirectory && PreviewPane.IsPlayable(first.Name);
        if (single)
        {
            var open = Theme.MenuItem(!plays ? "Open" : OpeningApp.Player(first.Extension) is { } usual ? $"Play in {usual.Name}" : "Play", plays ? "\uE768" : "\uE8E5", () => OpenItem(view, first), "Enter").Id("open");
            open.FontWeight = FontWeights.SemiBold;
            m.Items.Add(open);
            if (first.IsDirectory) m.Items.Add(Theme.MenuItem("Open in new tab", "\uE8A7", () => AddTab(first.FullPath, activate: true)).Id("open-new-tab"));
            else m.Items.Add(Theme.MenuItem("Quick view", "\uE7B3", () => ToggleQuickView(null), Keys("Quick view")).Id("quick-view"));
            if (plays && OpeningApp.Player(first.Extension) == null && OpeningApp.Vlc() is { } player)
                m.Items.Add(Theme.MenuItem($"Play in {player.Name}", "\uE8A7", () => PlayIn(player.Program, first.FullPath)).Id("play-in"));
        }
        m.Items.Add(new Separator());
        m.Items.Add(Theme.MenuItem(single ? "Download…" : $"Download {sel.Count} items…", "\uE896", () => DownloadTo(sel)).Id("download"));
        m.Items.Add(Theme.MenuItem("Copy", "\uE8C8", () => CopyWeb(sel), Keys("Copy")).Id("copy"));
        m.Items.Add(new Separator());
        m.Items.Add(Theme.MenuItem(single ? "Copy address" : "Copy addresses", "\uE71B", () => SetClipboardText(string.Join(Environment.NewLine, sel.Select(s => s.FullPath))), Keys("Copy path")).Id("copy-path"));
        if (sel.All(s => s.IsDirectory))
            m.Items.Add(Theme.MenuItem(single ? "Add to Favourites" : "Add all to Favourites", "\uE734", () => { foreach (var s in sel) AddFavourite(s.FullPath); }).Id("favourite-add"));
    }

    private void PlayIn(string program, string address)
    {
        if (_quickView != null) _quickView.Close(); // it would play twice
        _preview.ShowMessage(WebFolder.Name(address), "Playing in another program.");
        if (PlayInForTest is { } test) { test(program, address); return; }
        try
        {
            var start = new ProcessStartInfo(program) { UseShellExecute = false };
            start.ArgumentList.Add(address);
            using var _ = Process.Start(start);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException) { SetStatus("The player couldn't be started: " + ex.Message); }
    }

    // ------------------------------------------------------------------ opening and previewing

    internal Func<string, bool>? AcceptCertificateForTest { get; set; }

    /// <summary>Only for the folder the user is looking at: tabs that come back at the start don't ask. "No" is the default.</summary>
    bool IFolderHost.AcceptCertificate(FolderView view, BadCertificateException problem)
    {
        if (view != View || !IsVisible || problem.Print.Length == 0) return false;
        var question = $"'{problem.Host}' can't prove that it is this server: {problem.Why}\n\nOpen it anyway? Somebody else in the network could then read or change what is transferred, also files you download.\n\n" +
            $"This is for this server only, until you close {ProductBranding.Name}.";
        if (!(AcceptCertificateForTest?.Invoke(question) ?? Dialogs.Message(this, question, "No secure connection", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)) return false;
        WebFolder.Accept(problem);
        return true;
    }

    /// <summary>A typed address: a website is refused and the folder shown stays. Any other problem is said in the folder itself, where
    /// Refresh tries again.</summary>
    private async void OpenAddress(FolderView view, string path)
    {
        string? file = WebFolder.LooksLikeFile(path) ? path : null, before = view.CurrentPath;
        var folder = file != null ? WebFolder.Parent(path)! : path;
        SetStatus($"Connecting to {new Uri(folder).Authority}…");
        try { await Task.Run(() => WebFolder.List(folder, default)); }
        catch (NotAFileListException ex) { SetStatus(ex.Message); return; }
        catch (IOException) { }
        if (!FolderViews.Contains(view) || view.CurrentPath != before) return; // went somewhere else meanwhile
        SetStatus("");
        view.Navigate(folder, select: file);
        view.FocusList();
    }

    private void OpenWeb(FileItem item) => _ = Report(OpenWebAsync(item), "Open");

    private async Task OpenWebAsync(FileItem item)
    {
        if (PreviewPane.IsPlayable(item.Name))
        {
            // as for a file on this computer: the player it opens with. Space shows it here, as always.
            if (OpeningApp.Player(item.Extension) is { } player) { PlayIn(player.Program, item.FullPath); SetStatus($"Playing '{item.Name}' in {player.Name}."); return; }
            OfferSubtitles(item);
            OpenQuickView().Play(item.FullPath);
            return;
        }
        if (item.Size > WebOpenLimit)
        {
            if (Dialogs.Confirm(this, "Download", $"'{item.Name}' has {FileOps.FormatSize(item.Size)}. Download it?")) DownloadTo([item]);
            return;
        }
        string path;
        try { path = await JobWindow.RunAsync(this, $"Opening {item.Name}", (p, ct) => { p.Report(new($"Opening '{item.Name}'")); return WebCopy(item, WebOpenLimit, ct); }); }
        catch (OperationCanceledException) { return; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Dialogs.Error(this, "Open", $"'{item.Name}' couldn't be opened.\n\n{ex.Message}"); return; }
        if (ArchiveFormats.IsArchive(path) && Settings.OpenArchivesAsFolders && View != null) { View.Navigate(path); View.FocusList(); return; }
        if (OpenWebCopyForTest is { } test) test(path); else Shell.Open(path);
        SetStatus($"Opened a temporary copy of '{item.Name}'. Download it to keep changes.");
    }

    private string WebCopy(FileItem item, long most, CancellationToken cancel)
    {
        lock (_webCopies) if (_webCopies.TryGetValue(item.FullPath, out var there) && File.Exists(there)) return there;
        var path = WebDownload.Fetch(item.FullPath, ArchiveBrowser.NewStagingFolder(), WebDownload.SafeName(item.Name), most, null, cancel);
        lock (_webCopies) _webCopies[item.FullPath] = path;
        return path;
    }

    /// <summary>The selected file of a server in the preview: media from there, a small file from a temporary copy.</summary>
    private async void PreviewWeb(FileItem item)
    {
        _webPreview?.Cancel();
        ++_virtualPreviewVersion; // an entry of an archive still being extracted
        if (!Settings.PreviewVisible && _quickView == null) return;
        var cancel = _webPreview = new CancellationTokenSource();
        void Say(string text) { if (Settings.PreviewVisible) _preview.ShowMessage(item.Name, text); _quickView?.ShowMessage(item.Name, text); }
        void Show(string path) { if (Settings.PreviewVisible) _preview.Show(path); _quickView?.ShowPath(path); }
        if (item.IsDirectory) { Say("Folder on " + new Uri(item.FullPath).Authority); return; }
        if (PreviewPane.IsPlayable(item.Name)) { OfferSubtitles(item); Show(item.FullPath); return; }
        if (item.Size > WebPreviewLimit) { Say($"{FileOps.FormatSize(item.Size)} on the server. Download it to see it."); return; }
        try
        {
            await Task.Delay(200, cancel.Token); // the selection may just be passing by
            Say("Loading…");
            var path = await Task.Run(() => WebCopy(item, WebPreviewLimit, cancel.Token));
            if (!cancel.IsCancellationRequested) Show(path);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { if (!cancel.IsCancellationRequested) Say(ex.Message); }
    }

    /// <summary>Subtitles beside the video, as for local files: Film.srt or Film.en.srt.</summary>
    private void OfferSubtitles(FileItem video)
    {
        if (View is not { IsWeb: true } view) return;
        var stem = Path.GetFileNameWithoutExtension(video.Name) + ".";
        PreviewPane.WebSubtitles[video.FullPath] = view.Items.Where(i => !i.IsDirectory && i.Name.StartsWith(stem, StringComparison.OrdinalIgnoreCase) && Path.GetExtension(i.Name).ToLowerInvariant() is ".srt" or ".vtt")
            .OrderBy(i => i.Name.Length).FirstOrDefault()?.FullPath;
    }

    // ------------------------------------------------------------------ downloading

    private void CopyWeb(IList<FileItem> sel)
    {
        try { _clipboard.Write(WebItems.Data(sel)); RefreshClipboardState(); }
        catch (Exception ex) { SetStatus("Clipboard is busy: " + ex.Message); return; }
        _cutPaths.Clear();
        foreach (var v in FolderViews) MarkCut(v);
        SetStatus($"Copied {sel.Count} item{(sel.Count == 1 ? "" : "s")}. Paste into a folder in {ProductBranding.Name} to download.");
    }

    void IFolderHost.DropWeb(IReadOnlyList<WebEntry> items, string targetDir) => DropWeb(items, targetDir);
    internal void DropWeb(IReadOnlyList<WebEntry> items, string targetDir) =>
        Dispatcher.BeginInvoke(new Action(() => StartDownload(items, targetDir))); // after the drag-and-drop loop has returned

    /// <summary>The file shown in the preview, from its Download button.</summary>
    private void DownloadShown(string address)
    {
        var item = FolderViews.SelectMany(v => v.Items).FirstOrDefault(i => i.IsWeb && i.FullPath == address);
        DownloadTo([new WebEntry(address, WebFolder.Name(address), false, item?.Size ?? -1, item?.Modified ?? DateTime.MinValue)]);
    }
}
