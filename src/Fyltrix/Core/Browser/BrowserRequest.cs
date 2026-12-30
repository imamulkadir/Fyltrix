using System.Net.Http;
using Fyltrix.Core.Web;

namespace Fyltrix.Core.Browser;

/// <summary>A download the browser add-on hands over, as it comes from there.</summary>
internal sealed class BrowserRequest
{
    public string Type { get; set; } = "";
    public string Url { get; set; } = "";
    public string? Name { get; set; }
    /// <summary>-1 when the browser doesn't know.</summary>
    public long Size { get; set; } = -1;
    public string? Mime { get; set; }
    public string? Referrer { get; set; }
    public string? Agent { get; set; }
    public string? Cookies { get; set; }
    /// <summary>What the browser calls itself, and the add-on's version.</summary>
    public string? Browser { get; set; }
    public string? AddOn { get; set; }
    /// <summary>A click on a link, not a download the browser has begun; and the keys held then.</summary>
    public bool Click { get; set; }
    public string[]? Held { get; set; }

    /// <summary>Asks the server for the same file and compares: only then may the browser give its own download up. Throws an
    /// <see cref="IOException"/> when Fyltrix wouldn't get it, for example because it belongs to a form that was sent.</summary>
    internal (WebEntry File, WebSession Session) Look(CancellationToken cancel)
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var address) || !WebFolder.Is(address.AbsoluteUri) || address.UserInfo.Length > 0) throw new IOException("Fyltrix can't download this kind of address.");
        var session = new WebSession(address, Cookies, Referrer, Agent);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(WebFolder.Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            using var response = WebSession.Send(session, request, limit.Token);
            if (WebFolder.Refused(response) is { } why) throw new IOException(why);
            var content = response.Content.Headers;
            long size = content.ContentLength ?? -1;
            var type = content.ContentType?.MediaType;
            if (IsPage(type) && !IsPage(Mime)) throw new IOException("The server gives Fyltrix a web page instead of the file.");
            if (Size > 0 && size >= 0 && size != Size) throw new IOException("The server gives Fyltrix another file than the browser.");
            bool isFile = content.ContentDisposition?.DispositionType.Equals("attachment", StringComparison.OrdinalIgnoreCase) == true;
            if (size < 0 && !isFile && !string.Equals(type, Mime, StringComparison.OrdinalIgnoreCase)) throw new IOException("Fyltrix can't tell whether it would get the same file.");
            var name = new[] { Name, content.ContentDisposition?.FileNameStar, content.ContentDisposition?.FileName?.Trim('"'), LastPart(address) }.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "download";
            name = WebDownload.SafeName(name[(name.LastIndexOfAny(['\\', '/']) + 1)..]);
            return (new WebEntry(address.AbsoluteUri, name, false, size, content.LastModified?.LocalDateTime ?? DateTime.MinValue), session);
        }
        catch (HttpRequestException ex) { throw new IOException(WebFolder.Explain(ex), ex); }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException("The server didn't answer in time."); }
    }

    private static bool IsPage(string? type) => type is "text/html" or "application/xhtml+xml";
    private static string LastPart(Uri address) => Uri.UnescapeDataString(address.AbsolutePath[(address.AbsolutePath.LastIndexOf('/') + 1)..]);
}

/// <summary>How far a handed over download is: asking, taken, cancelled or refused; then the browser goes on by itself.</summary>
internal sealed record BrowserAnswer(string State, string? Why = null, string? Ticket = null, string? Version = null, BrowserOptions? Options = null);
