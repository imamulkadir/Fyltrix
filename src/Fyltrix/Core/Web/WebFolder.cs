using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

namespace Fyltrix.Core.Web;

/// <summary>A file or folder a web server lists. <see cref="Size"/> is what the page says (often rounded), -1 when it says nothing.</summary>
internal sealed record WebEntry(string Url, string Name, bool IsDirectory, long Size, DateTime Modified);

/// <summary>The address leads to a page for people to read, not to files.</summary>
internal sealed class NotAFileListException() : IOException("This address is a website, not a list of files. Open it in your browser.");

/// <summary>The server's certificate isn't valid. The user may open it all the same.</summary>
internal sealed class BadCertificateException(string host, string print, string why) : IOException("There is no secure connection to this server: " + why)
{
    internal string Host { get; } = host;
    internal string Print { get; } = print;
    internal string Why { get; } = why;
}

/// <summary>Folders on web servers that list their files as a page (nginx, Apache, h5ai and others). Read only. A folder's path is its
/// address without the slash at the end: <c>http://server/Movies/Old%20ones</c>; names are shown decoded.</summary>
internal static partial class WebFolder
{
    private const int MaxPage = 32 * 1024 * 1024;
    internal static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>No cookies and no sign-in: nothing about the user goes to the server. Redirects never go from https to http.</summary>
    internal static readonly HttpClient Http = CreateClient(redirects: true);
    /// <summary>For <see cref="WebSession"/>, which decides itself what goes to another server.</summary>
    internal static readonly HttpClient WithoutRedirects = CreateClient(redirects: false);
    private static HttpClient CreateClient(bool redirects)
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(10), PooledConnectionLifetime = TimeSpan.FromMinutes(5), UseCookies = false, AllowAutoRedirect = redirects, MaxAutomaticRedirections = 5,
            SslOptions = { RemoteCertificateValidationCallback = (connection, certificate, _, problems) => Accepts((connection as SslStream)?.TargetHostName ?? "", certificate, problems) },
        }) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Fyltrix");
        return client;
    }

    /// <summary>The last certificate that was refused, for the question to the user.</summary>
    private static volatile BadCertificateException? _refused;
    /// <summary>What the user accepted in spite of it: this certificate of this server, until Fyltrix is closed. Never saved.</summary>
    private static readonly ConcurrentDictionary<string, string> Accepted = new(StringComparer.OrdinalIgnoreCase);

    private static bool Accepts(string host, X509Certificate? certificate, SslPolicyErrors problems)
    {
        if (problems == SslPolicyErrors.None) return true;
        if (certificate != null && Accepted.TryGetValue(host, out var known) && known == Print(certificate)) return true;
        _refused = new(host, certificate == null ? "" : Print(certificate), WhatIsWrong(certificate, problems));
        return false;
    }
    private static string Print(X509Certificate certificate) => certificate.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256);
    internal static void Accept(BadCertificateException problem) { if (problem.Print.Length > 0) Accepted[problem.Host] = problem.Print; }
    internal static void ForgetAccepted() => Accepted.Clear();

    internal static string WhatIsWrong(X509Certificate? certificate, SslPolicyErrors problems)
    {
        if (certificate == null) return "it has no certificate.";
        var c = certificate as X509Certificate2 ?? X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return DateTime.Now > c.NotAfter ? $"its certificate expired on {c.NotAfter:g}. The owner of the server has to renew it."
            : DateTime.Now < c.NotBefore ? $"its certificate is valid only from {c.NotBefore:g}. Is the clock of this computer right?"
            : problems.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch) ? "its certificate is for another server."
            : "nobody this computer trusts has confirmed its certificate.";
    }

    // ------------------------------------------------------------------ addresses

    internal static bool Is(string? path) => path != null
        && (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

    /// <summary>What was typed or pasted as a path of a web folder. Numbers or a name such as ftp.example.com need no http://.</summary>
    internal static bool TryParse(string text, out string path)
    {
        path = "";
        text = text.Trim().Trim('"');
        if (BareAddress().IsMatch(text) || BareName().IsMatch(text)) text = "http://" + text;
        if (!Is(text) || !Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return false;
        path = PathOf(uri);
        return true;
    }
    [GeneratedRegex(@"\A\d{1,3}(\.\d{1,3}){3}(:\d{1,5})?(/.*)?\z")] private static partial Regex BareAddress();
    /// <summary>With two dots, or a slash after it: report.txt isn't a server.</summary>
    [GeneratedRegex(@"\A(?=[^/\\]*\.[^/\\]*\.|[^/\\]*/)([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,24}(:\d{1,5})?(/[^\\]*)?\z", RegexOptions.IgnoreCase)] private static partial Regex BareName();

    /// <summary>Without a user name and password, which don't belong in saved tabs, and without a query.</summary>
    private static string PathOf(Uri uri) => uri.Scheme + "://" + uri.Authority + uri.AbsolutePath.TrimEnd('/');

    /// <summary>A file's address was pasted: its folder is opened and the file selected.</summary>
    internal static bool LooksLikeFile(string path) => Parent(path) != null && FileAtEnd().IsMatch(Name(path));
    [GeneratedRegex(@"\.(?!(html?|php|aspx?|jsp)\z)[a-z][a-z0-9]{1,4}\z", RegexOptions.IgnoreCase)] private static partial Regex FileAtEnd();

    internal static string Name(string path)
    {
        var uri = new Uri(path);
        var last = uri.AbsolutePath.TrimEnd('/');
        last = last[(last.LastIndexOf('/') + 1)..];
        return last.Length == 0 ? uri.Authority : Decode(last);
    }

    /// <summary>The folder above, or null for the server itself.</summary>
    internal static string? Parent(string path)
    {
        var uri = new Uri(path);
        var p = uri.AbsolutePath.TrimEnd('/');
        return p.Length == 0 ? null : uri.Scheme + "://" + uri.Authority + p[..p.LastIndexOf('/')].TrimEnd('/');
    }

    /// <summary>The server and each folder down to this one, with their names.</summary>
    internal static List<(string Name, string Path)> Parts(string path)
    {
        var parts = new List<(string, string)>();
        for (string? p = path; p != null; p = Parent(p)) parts.Insert(0, (Name(p), p));
        return parts;
    }

    private static string Decode(string segment) => Uri.UnescapeDataString(segment);

    // ------------------------------------------------------------------ reading a page

    /// <summary>What is in the folder. Throws <see cref="IOException"/> with a text for the user.</summary>
    internal static List<WebEntry> List(string path, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(Timeout);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path + "/");
            using var response = Http.Send(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (Refused(response) is { } why) throw new IOException(why);
            var type = response.Content.Headers.ContentType;
            if (type?.MediaType is { } media && !media.Contains("html", StringComparison.OrdinalIgnoreCase)) throw new IOException("This address is a file, not a folder.");
            using var body = response.Content.ReadAsStream(limit.Token);
            var bytes = ReadAll(body, limit.Token);
            return Parse(response.RequestMessage?.RequestUri ?? request.RequestUri!, Text(bytes, type?.CharSet))
                ?? throw new NotAFileListException();
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new IOException("The server didn't answer in time."); }
        catch (HttpRequestException ex) { throw ex.HttpRequestError == HttpRequestError.SecureConnectionError && _refused is { } refused ? refused : new IOException(Explain(ex), ex); }
    }

    /// <summary>Why the server didn't give what was asked for, or null.</summary>
    internal static string? Refused(HttpResponseMessage response) => response.IsSuccessStatusCode ? null : response.StatusCode switch
    {
        HttpStatusCode.Unauthorized => "The server asks for a password. Web folders with a password aren't supported yet.",
        HttpStatusCode.Forbidden => "The server doesn't allow this.",
        HttpStatusCode.NotFound or HttpStatusCode.Gone => "This is no longer on the server.",
        var code => $"The server answered with an error ({(int)code}).",
    };

    internal static string Explain(HttpRequestException ex) => ex.HttpRequestError switch
    {
        HttpRequestError.NameResolutionError => "There is no server with this name, or there is no connection to it.",
        HttpRequestError.SecureConnectionError => "There is no secure connection to this server: " + (_refused?.Why ?? "its certificate isn't valid."),
        HttpRequestError.ConnectionError => "The server can't be reached.",
        _ => "The connection to the server failed.",
    };

    private static byte[] ReadAll(Stream body, CancellationToken cancel)
    {
        using var all = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (Read(body, buffer, cancel) is > 0 and var n)
        {
            if (all.Length + n > MaxPage) throw new IOException("This page is too large to be a list of files.");
            all.Write(buffer, 0, n);
        }
        return all.ToArray();
    }

    /// <summary>A read that can be cancelled while the server sends nothing.</summary>
    internal static int Read(Stream body, byte[] buffer, CancellationToken cancel) => body.ReadAsync(buffer.AsMemory(), cancel).AsTask().GetAwaiter().GetResult();

    private static string Text(byte[] bytes, string? charset)
    {
        charset ??= Charset().Match(Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 2048))) is { Success: true } m ? m.Groups[1].Value : null;
        try { if (charset != null) return Encoding.GetEncoding(charset.Trim('"', '\'', ' ')).GetString(bytes); }
        catch (ArgumentException) { } // a name nobody knows
        return Encoding.UTF8.GetString(bytes);
    }
    [GeneratedRegex(@"<meta[^>]+charset\s*=\s*[""']?([\w-]+)", RegexOptions.IgnoreCase)] private static partial Regex Charset();

    // ------------------------------------------------------------------ understanding it

    [GeneratedRegex(@"<a\s[^>]*?href\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))[^>]*>(.*?)</a\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex Link();
    [GeneratedRegex(@"<(script|style)\b.*?</\1\s*>|<!--.*?-->", RegexOptions.IgnoreCase | RegexOptions.Singleline)] private static partial Regex Unseen();
    [GeneratedRegex(@"<[^>]*>")] private static partial Regex Tag();
    [GeneratedRegex(@"<title>\s*(index of|directory listing|index - powered by h5ai)", RegexOptions.IgnoreCase)] private static partial Regex ListTitle();
    [GeneratedRegex(@"\b(\d{4}-\d{1,2}-\d{1,2}|\d{4}-[a-z]{3}-\d{1,2}|\d{1,2}-[a-z]{3}-\d{4})[ T]+(\d{1,2}:\d{2})(?::\d{2})?", RegexOptions.IgnoreCase)] private static partial Regex When();
    [GeneratedRegex(@"(?<![\w.,:/-])(\d+(?:\.\d+)?)\s*(bytes|[KMGT]i?B?|B)?(?![\w:/-])", RegexOptions.IgnoreCase)] private static partial Regex HowLarge();

    /// <summary>Windows' own web server writes date and size before the name.</summary>
    [GeneratedRegex(@"(\d{1,2}/\d{1,2}/\d{4}\s+\d{1,2}:\d{2}\s*[AP]M)\s+(\d+|<dir>)\s*\z", RegexOptions.IgnoreCase)] private static partial Regex Before();

    /// <summary>The files and folders a page lists. Null for any other page: a website also has links that look like folders. A server's
    /// list says so in its title, or nearly all its links are named like the files they lead to and have dates or sizes beside them.
    /// Only in a private network a start page gives the folders it leads to.</summary>
    internal static List<WebEntry>? Parse(Uri page, string html)
    {
        html = Unseen().Replace(html, "");
        var here = page.AbsolutePath[..(page.AbsolutePath.LastIndexOf('/') + 1)];
        var folder = Decode(here);
        var inside = new List<WebEntry>();
        var elsewhere = new List<WebEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool detailsFirst = false, parent = false;
        int others = 0, named = 0, dated = 0;
        var links = Link().Matches(html);
        for (int i = 0; i < links.Count; i++)
        {
            var href = WebUtility.HtmlDecode(links[i].Groups[1].Value + links[i].Groups[2].Value + links[i].Groups[3].Value).Trim();
            if (Up().IsMatch(Plain(links[i].Groups[4].Value))) { parent = true; continue; }
            if (href.Length == 0 || href[0] is '#' or '?' || !Uri.TryCreate(page, href, out var to) || !Is(to.AbsoluteUri) || to.Query.Length > 0 || to.Fragment.Length > 0) { if (href is not ['?', ..]) others++; continue; }
            bool isFolder = to.AbsolutePath.EndsWith('/');
            var url = PathOf(to);
            var path = to.AbsolutePath.TrimEnd('/');
            int cut = path.LastIndexOf('/') + 1;
            if (cut >= path.Length || Decode(path[cut..]) is not { Length: > 0 } name || name is "." or "..") { others++; continue; }
            bool child = to.Authority == page.Authority && to.Scheme == page.Scheme && Decode(path[..cut]) == folder;
            if (!child)
            {
                others++;
                if (isFolder && SamePlace(page, to) && !folder.StartsWith(Decode(path) + "/", StringComparison.Ordinal) && seen.Add(url)) elsewhere.Add(new(url, name, true, -1, DateTime.MinValue));
                continue;
            }
            if (!seen.Add(url)) continue;
            var shown = Plain(links[i].Groups[4].Value).Trim().TrimEnd('/');
            bool isNamed = shown == name || shown.TrimEnd('.', '>', '…', ' ') is { Length: > 6 } start && name.StartsWith(start, StringComparison.Ordinal);
            int after = links[i].Index + links[i].Length, next = i + 1 < links.Count ? links[i + 1].Index : Math.Min(html.Length, after + 1000);
            var (size, modified) = (-1L, DateTime.MinValue);
            int previous = i > 0 ? links[i - 1].Index + links[i - 1].Length : Math.Max(0, links[i].Index - 200);
            if (Before().Match(Plain(html[previous..links[i].Index])) is { Success: true } first)
            {
                detailsFirst = true;
                DateTime.TryParse(first.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out modified);
                if (!long.TryParse(first.Groups[2].Value, out size)) size = -1;
            }
            else if (!detailsFirst) (size, modified) = Details(Plain(html[after..next]));
            if (isNamed) named++; else others++;
            if (isNamed && (modified != DateTime.MinValue || size >= 0)) dated++;
            inside.Add(new(url, name, isFolder, isFolder ? -1 : size, modified));
        }
        bool isList = ListTitle().IsMatch(html) || named + others == 0 && parent || dated * 2 > named && named > others * 3;
        if (isList) return inside;
        return !IsPrivate(page.Host) ? null : elsewhere.Count + inside.Count(e => e.IsDirectory) > 0 ? inside.Where(e => e.IsDirectory).Concat(elsewhere).ToList() : null;
    }

    [GeneratedRegex(@"\A\s*(\[?(to )?parent directory\]?/?|\.\./?)\s*\z", RegexOptions.IgnoreCase)] private static partial Regex Up();

    private static string Plain(string html) => WebUtility.HtmlDecode(Tag().Replace(html, " ")).Replace('\u00a0', ' ');

    /// <summary>A start page may lead to other servers of the same network, not to the rest of the internet.</summary>
    private static bool SamePlace(Uri page, Uri to) => to.Host == page.Host || IsPrivate(page.Host) && IsPrivate(to.Host);
    private static bool IsPrivate(string host) => IPAddress.TryParse(host, out var a) && a.GetAddressBytes() is { Length: 4 } b
        && (b[0] is 10 or 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32);

    private static readonly string[] Dates = ["yyyy-M-d H:mm", "yyyy-MMM-d H:mm", "d-MMM-yyyy H:mm"];

    /// <summary>Date and size from what stands beside a name.</summary>
    private static (long Size, DateTime Modified) Details(string text)
    {
        var modified = DateTime.MinValue;
        if (When().Match(text) is { Success: true } when)
        {
            DateTime.TryParseExact(when.Groups[1].Value + " " + when.Groups[2].Value, Dates, CultureInfo.InvariantCulture, DateTimeStyles.None, out modified);
            text = text.Remove(when.Index, when.Length);
        }
        if (HowLarge().Match(text) is not { Success: true } much || !double.TryParse(much.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)) return (-1, modified);
        int power = much.Groups[2].Value.ToUpperInvariant() switch { ['K', ..] => 1, ['M', ..] => 2, ['G', ..] => 3, ['T', ..] => 4, _ => 0 };
        number *= Math.Pow(1024, power);
        return (number < long.MaxValue / 2 ? (long)number : -1, modified);
    }
}
