using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Fyltrix.Tests;

/// <summary>A small web server on this computer that lists its files as nginx does. It can break off, be silent, and refuse.</summary>
internal sealed class WebServerFixture : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    internal readonly ConcurrentDictionary<string, byte[]> Files = new();
    /// <summary>Pages instead of a list, by path ("/start/").</summary>
    internal readonly ConcurrentDictionary<string, string> Pages = new();
    internal readonly ConcurrentQueue<string> Requests = new();
    /// <summary>After this many bytes of a file the connection breaks off; once for each entry.</summary>
    internal readonly ConcurrentQueue<int> BreakAfter = new();
    internal volatile bool Ranges = true, Silent;
    /// <summary>This file never comes.</summary>
    internal volatile string? AlwaysBreak;
    /// <summary>Files being sent at this moment, and the most there ever were.</summary>
    private int _sending;
    internal int MostSending;
    internal volatile int Status;
    /// <summary>Files are given only with this Cookie header; otherwise the page to sign in.</summary>
    internal volatile string? NeedsCookie;
    internal readonly ConcurrentDictionary<string, string> Redirects = new();
    internal volatile string FileType = "application/octet-stream", FileHeaders = "";
    /// <summary>The headers of each request, as sent.</summary>
    internal readonly ConcurrentQueue<(string Path, Dictionary<string, string> Headers)> Seen = new();
    internal string Tag = "\"one\"";
    /// <summary>Waits before each piece of a file.</summary>
    internal volatile int SlowMs;
    internal static readonly DateTime Modified = new(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc);

    internal string Root { get; }

    private volatile System.Security.Cryptography.X509Certificates.X509Certificate2? _certificate;

    /// <summary>A certificate this server has made itself, valid from and to so many days from now.</summary>
    internal void UseCertificate(int from, int to)
    {
        using var key = System.Security.Cryptography.RSA.Create(2048);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=localhost", key, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        using var made = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(from), DateTimeOffset.Now.AddDays(to));
        _certificate = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(made.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx), null);
    }

    internal WebServerFixture(bool secure = false)
    {
        _listener.Start();
        if (secure) UseCertificate(-9, -1);
        Root = (secure ? "https://localhost:" : "http://127.0.0.1:") + ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_stop.Token); } catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { return; }
                _ = Task.Run(() => { using (client) try { Answer(client); } catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException) { } });
            }
        });
    }

    internal WebServerFixture Add(string path, byte[] content) { Files["/" + path] = content; return this; }
    internal WebServerFixture Add(string path, string content) => Add(path, Encoding.UTF8.GetBytes(content));

    internal static string Escape(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private void Answer(TcpClient client)
    {
        Stream stream = client.GetStream();
        if (_certificate is { } certificate)
        {
            var safe = new System.Net.Security.SslStream(stream);
            try { safe.AuthenticateAsServer(certificate); } catch (Exception ex) when (ex is System.Security.Authentication.AuthenticationException or IOException) { return; }
            stream = safe;
        }
        var reader = new StreamReader(stream, Encoding.Latin1);
        var line = reader.ReadLine() ?? "";
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { Length: > 0 } h) headers[h[..h.IndexOf(':')]] = h[(h.IndexOf(':') + 1)..].Trim();
        Requests.Enqueue(line + (headers.TryGetValue("Range", out var r) ? " " + r : ""));
        while (Silent && !_stop.IsCancellationRequested) Thread.Sleep(20);
        var path = Uri.UnescapeDataString(line.Split(' ')[1].Split('?')[0]);
        void Head(int status, string more) { var b = Encoding.Latin1.GetBytes($"HTTP/1.1 {status} X\r\nConnection: close\r\n{more}\r\n"); stream.Write(b); }
        void Page(string html) { var b = Encoding.UTF8.GetBytes(html); Head(200, $"Content-Type: text/html\r\nContent-Length: {b.Length}\r\n"); stream.Write(b); }
        Seen.Enqueue((line.Split(' ')[1], headers));
        if (Redirects.TryGetValue(path, out var elsewhere)) { Head(302, $"Location: {elsewhere}\r\nContent-Length: 0\r\n"); return; }
        if (NeedsCookie != null && headers.GetValueOrDefault("Cookie") != NeedsCookie) { Page("<title>Sign in</title>"); return; }
        if (Status != 0) { Head(Status, "Content-Length: 0\r\n"); return; }
        if (Pages.TryGetValue(path, out var page)) { Page(page); return; }
        if (Files.TryGetValue(path, out var file))
        {
            long from = 0, to = file.Length - 1;
            bool part = Ranges && r != null && (!headers.TryGetValue("If-Range", out var same) || same == Tag);
            if (part)
            {
                var ends = r!["bytes=".Length..].Split('-');
                from = long.Parse(ends[0]); if (ends[1].Length > 0) to = Math.Min(to, long.Parse(ends[1]));
            }
            Head(part ? 206 : 200, $"Content-Type: {FileType}\r\n{FileHeaders}Content-Length: {to - from + 1}\r\nETag: {Tag}\r\nLast-Modified: {Modified:R}\r\n" + (part ? $"Content-Range: bytes {from}-{to}/{file.Length}\r\n" : ""));
            long end = to + 1;
            if (AlwaysBreak == path) return;
            int now = Interlocked.Increment(ref _sending);
            lock (_listener) MostSending = Math.Max(MostSending, now);
            try {
            if (BreakAfter.TryDequeue(out int most)) end = Math.Min(end, from + most);
            while (from < end) { if (SlowMs > 0) Thread.Sleep(SlowMs); int n = (int)Math.Min(end - from, 64 * 1024); stream.Write(file, (int)from, n); from += n; }
            } finally { Interlocked.Decrement(ref _sending); }
            return;
        }
        if (!path.EndsWith('/')) { Head(404, "Content-Length: 0\r\n"); return; }
        var inside = Files.Keys.Where(f => f.StartsWith(path, StringComparison.Ordinal)).Select(f => f[path.Length..]).Select(f => f.Contains('/') ? f[..(f.IndexOf('/') + 1)] : f).Distinct().Order(StringComparer.Ordinal).ToList();
        if (inside.Count == 0 && path != "/") { Head(404, "Content-Length: 0\r\n"); return; }
        Page($"<html><head><title>Index of {path}</title></head><body><h1>Index of {path}</h1><hr><pre><a href=\"../\">../</a>\n" + string.Concat(inside.Select(f =>
            $"<a href=\"{(f.EndsWith('/') ? Uri.EscapeDataString(f[..^1]) + "/" : Uri.EscapeDataString(f))}\">{WebUtility.HtmlEncode(f.Length > 50 ? f[..47] + "..>" : f)}</a>   06-May-2024 07:08   {(f.EndsWith('/') ? "-" : Files[path + f].Length)}\n")) + "</pre><hr></body></html>");
    }

    public void Dispose() { _stop.Cancel(); _listener.Stop(); }
}
