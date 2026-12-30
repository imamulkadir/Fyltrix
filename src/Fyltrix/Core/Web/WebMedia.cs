using System.Net;
using System.Net.Http;

namespace Fyltrix.Core.Web;

/// <summary>Videos and music played from a web server. The viewer page may only load from Fyltrix itself, so it asks here
/// (/web/number/name), and only for addresses the user has opened: a previewed page can't use it to reach other servers.</summary>
internal static class WebMedia
{
    internal const string Prefix = "/web/";
    /// <summary>Smaller than for local files, so that playing starts soon on a slow connection.</summary>
    internal const long Chunk = 1024 * 1024;
    private const int Kept = 500;

    private static readonly List<string> Known = new();
    private static readonly Dictionary<string, long> Sizes = new(StringComparer.Ordinal);
    private static int _dropped;

    /// <summary>The address the viewer uses for a file on a server.</summary>
    internal static string UrlFor(string address)
    {
        lock (Known)
        {
            int at = Known.IndexOf(address);
            if (at < 0)
            {
                if (Known.Count >= Kept) { Sizes.Remove(Known[0]); Known.RemoveAt(0); _dropped++; }
                Known.Add(address);
                at = Known.Count - 1;
            }
            return PreviewUrls.Origin + Prefix + (at + _dropped) + "/" + Uri.EscapeDataString(WebFolder.Name(address));
        }
    }

    internal static string? AddressOf(string absolutePath)
    {
        var number = absolutePath[Prefix.Length..].Split('/')[0];
        lock (Known) return int.TryParse(number, out int n) && n - _dropped is var at && at >= 0 && at < Known.Count ? Known[at] : null;
    }

    /// <summary>How large the file is; asks the server once. -1 when it can't send parts of a file, which playing needs.</summary>
    internal static long Size(string address)
    {
        lock (Known) if (Sizes.TryGetValue(address, out long known)) return known;
        using var limit = new CancellationTokenSource(WebFolder.Timeout);
        using var response = Ask(address, 0, 0, limit.Token);
        long size = response.StatusCode == HttpStatusCode.PartialContent ? response.Content.Headers.ContentRange?.Length ?? -1 : -1;
        lock (Known) if (Known.Contains(address)) Sizes[address] = size;
        return size;
    }

    internal static byte[] Read(string address, long from, long count)
    {
        using var limit = new CancellationTokenSource(WebDownload.Silence);
        using var response = Ask(address, from, from + count - 1, limit.Token);
        if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentRange?.From != from) throw new IOException("The server can't send parts of a file.");
        using var body = response.Content.ReadAsStream(limit.Token);
        var all = new byte[count];
        int got = 0;
        while (got < count && body.ReadAsync(all.AsMemory(got), limit.Token).AsTask().GetAwaiter().GetResult() is > 0 and var n) got += n;
        return got == count ? all : all[..got];
    }

    private static HttpResponseMessage Ask(string address, long from, long to, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Range = new(from, to);
        HttpResponseMessage response;
        try { response = WebFolder.Http.Send(request, HttpCompletionOption.ResponseHeadersRead, cancel); }
        catch (HttpRequestException ex) { throw new IOException(WebFolder.Explain(ex), ex); }
        catch (OperationCanceledException ex) { throw new IOException("The server didn't answer in time.", ex); }
        if (WebFolder.Refused(response) is not { } why) return response;
        response.Dispose();
        throw new IOException(why);
    }
}
