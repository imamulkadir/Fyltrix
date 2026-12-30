using System.Text.Json;
using Fyltrix.Core;
using Fyltrix.Core.Browser;
using Fyltrix.Core.Web;

namespace Fyltrix.UI;

/// <summary>Downloads the browser add-on hands over. The browser waits for the answer: "taken" only when the download is in the list.</summary>
public sealed partial class MainWindow
{
    private sealed class Offered(BrowserRequest request) { internal BrowserRequest Request { get; } = request; internal BrowserAnswer Answer = new("asking"); internal WebEntry? File; internal WebSession? Session; }
    private const int MostOffered = 200;
    private readonly Dictionary<string, Offered> _offered = new(StringComparer.Ordinal);
    /// <summary>Checked, and waiting for the question where to.</summary>
    private readonly List<Offered> _toAsk = new();
    private bool _askingForBrowser;

    internal BrowserLink? BrowserLink { get; set; }
    internal static string BrowserFolder { get; } = Path.Combine(Launcher.DataFolders.Local, "Browser");

    /// <summary>For the program the browser starts: when the window of this copy was used last; 0 when it doesn't answer.</summary>
    internal static long LastUsedOf(int process) => ReadAnswer(CopyLink.AskAsync(process, CanOpenQuestion, TimeSpan.FromMilliseconds(600)).GetAwaiter().GetResult())?.LastUsed ?? 0;

    /// <summary>Null when the question isn't from a browser.</summary>
    private string? AnswerBrowser(string question)
    {
        if (question.StartsWith(BrowserHost.HowFar, StringComparison.Ordinal))
        {
            var ticket = question[BrowserHost.HowFar.Length..];
            var answer = _offered.TryGetValue(ticket, out var known) ? known.Answer : new BrowserAnswer("refused", "Fyltrix doesn't know this download.");
            if (answer.State != "asking") _offered.Remove(ticket);
            return JsonSerializer.Serialize(answer, BrowserHost.Json);
        }
        if (!question.StartsWith(BrowserHost.Offer, StringComparison.Ordinal)) return null;
        bool can = IsLoaded && (IsEnabled || _askingForBrowser) && !_installing && _closedForUpdate == null && !_exitUpdatePreparing && _offered.Count < MostOffered;
        BrowserRequest? request = null;
        try { request = JsonSerializer.Deserialize<BrowserRequest>(question[BrowserHost.Offer.Length..], BrowserHost.Json); } catch (JsonException) { }
        if (!can || request == null) return JsonSerializer.Serialize(new BrowserAnswer("refused", "Fyltrix is busy."), BrowserHost.Json);
        var id = Guid.NewGuid().ToString("N");
        var offered = _offered[id] = new(request);
        _ = Report(TakeFromBrowserAsync(offered), "Download from the browser");
        return JsonSerializer.Serialize(new BrowserAnswer("asking", Ticket: id), BrowserHost.Json);
    }

    private async Task TakeFromBrowserAsync(Offered offered)
    {
        try
        {
            (offered.File, offered.Session) = await Task.Run(() => offered.Request.Look(CancellationToken.None));
            if (_windowClosed) return;
            _toAsk.Add(offered);
            if (!_askingForBrowser) AskForBrowser();
        }
        catch (IOException ex) { offered.Answer = new("refused", ex.Message); }
        catch { offered.Answer = new("refused", "Something went wrong in Fyltrix."); throw; }
    }

    /// <summary>One question for all that are waiting; what comes while it is open gets the next one.</summary>
    private void AskForBrowser()
    {
        _askingForBrowser = true;
        try
        {
            while (_toAsk.Count > 0)
            {
                var now = _toAsk.ToList();
                _toAsk.Clear();
                var answer = new BrowserAnswer("refused", "Something went wrong in Fyltrix.");
                try
                {
                    ComeForward();
                    var folder = PickDownloadFolder(now.ConvertAll(o => o.File!));
                    var sessions = new Dictionary<WebEntry, WebSession?>();
                    foreach (var o in now) sessions[o.File!] = o.Session; // the same file twice is one download
                    answer = folder != null && StartDownload(sessions.Keys.ToList(), folder, sessions) ? new("taken") : new("cancelled");
                }
                finally { foreach (var o in now) o.Answer = answer; }
            }
        }
        finally { _askingForBrowser = false; }
    }

    /// <summary>For a normal start: the connection follows an updated copy.</summary>
    internal void FollowBrowsers()
    {
        BrowserLink = new BrowserLink(BrowserFolder, Environment.ProcessPath!);
        try { BrowserLink.Follow(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Diagnostics.Log("Browsers", ex); }
    }
}
