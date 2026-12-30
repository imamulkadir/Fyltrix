using System.Net.Http;

namespace Fyltrix.Core.Web;

/// <summary>What the browser was using when it handed over a download: without it a site where the user is signed in wouldn't give the
/// file. Only in memory. The cookies go to the one server they belong to, never on with a redirect to another.</summary>
internal sealed class WebSession(Uri address, string? cookies, string? referrer, string? agent)
{
    private const int MaxRedirects = 5;
    private readonly string? _cookies = Clean(cookies), _agent = Clean(agent);
    private readonly Uri? _referrer = Uri.TryCreate(referrer, UriKind.Absolute, out var from) && WebFolder.Is(from.AbsoluteUri) ? from : null;

    /// <summary>A line break would become another header.</summary>
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) || value.Length > 64 * 1024 || value.Any(char.IsControl) ? null : value;

    internal bool MayHaveCookies(Uri to) => string.Equals(to.Host, address.Host, StringComparison.OrdinalIgnoreCase) && to.Port == address.Port && to.Scheme == address.Scheme;

    /// <summary>Sends as the browser did; without a session as Fyltrix itself.</summary>
    internal static HttpResponseMessage Send(WebSession? session, HttpRequestMessage request, CancellationToken cancel) =>
        session == null ? WebFolder.Http.Send(request, HttpCompletionOption.ResponseHeadersRead, cancel) : session.Send(request, cancel);

    private HttpResponseMessage Send(HttpRequestMessage first, CancellationToken cancel)
    {
        var to = first.RequestUri!;
        for (int i = 0; ; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, to);
            request.Headers.Range = first.Headers.Range;
            request.Headers.IfRange = first.Headers.IfRange;
            if (_agent != null) request.Headers.TryAddWithoutValidation("User-Agent", _agent);
            if (_cookies != null && MayHaveCookies(to)) request.Headers.TryAddWithoutValidation("Cookie", _cookies);
            if (_referrer != null && !(_referrer.Scheme == "https" && to.Scheme == "http")) request.Headers.Referrer = _referrer;
            var response = WebFolder.WithoutRedirects.Send(request, HttpCompletionOption.ResponseHeadersRead, cancel);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308) || response.Headers.Location is not { } location) return response;
            response.Dispose();
            var next = new Uri(to, location);
            if (i >= MaxRedirects || !WebFolder.Is(next.AbsoluteUri) || to.Scheme == "https" && next.Scheme == "http") throw new IOException("The server leads somewhere this download can't follow.");
            to = next;
        }
    }
}
