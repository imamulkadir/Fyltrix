using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Fyltrix.Core.Archives;

namespace Fyltrix.Core.Web;

/// <summary>What has arrived of a file that isn't complete, kept while a download is paused or waits for another try.</summary>
internal sealed class WebPartial
{
    internal string? File;
    internal RangeConditionHeaderValue? Same;
    internal DateTimeOffset? Modified;
    internal long Size = -1;
    /// <summary>So many bytes are surely on the disk, also after a power cut.</summary>
    internal long Safe;

    internal void Delete()
    {
        Safe = 0;
        if (File != null) try { System.IO.File.Delete(File); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        File = null;
    }
}

/// <summary>Copies files from a web server; <see cref="DownloadManager"/> decides which and when. Nothing that exists is replaced. A file has its name only when it is complete;
/// a broken connection goes on where it stopped.</summary>
internal static class WebDownload
{
    internal static TimeSpan Silence { get; set; } = TimeSpan.FromSeconds(30);
    internal static TimeSpan BeforeRetry { get; set; } = TimeSpan.FromSeconds(2);
    private const int Retries = 5;
    private const long SecureEvery = 128L * 1024 * 1024;

    /// <summary>Copies one file into the folder and returns its path. More than <paramref name="most"/> bytes are refused.
    /// With <paramref name="partial"/> it goes on from there, and what has arrived stays there when it stops.</summary>
    internal static string Fetch(string url, string folder, string name, long most, Action<long, long>? got, CancellationToken cancel, WebPartial? partial = null, bool replace = false)
    {
        Directory.CreateDirectory(folder);
        var kept = partial ?? new WebPartial();
        if (!File.Exists(kept.File)) { kept.Safe = 0; kept.File = Path.Combine(folder, $"{(name.Length > 80 ? name[..80].TrimEnd(' ', '.') : name)}.{Guid.NewGuid().ToString("N")[..8]}.part"); }
        var part = kept.File!;
        try
        {
            using (var file = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, 1 << 16))
            {
                file.Position = file.Length;
                bool whole = false;
                try
                {
                    for (int failed = 0; file.Position == 0 || file.Position != kept.Size;)
                    {
                        long before = file.Position;
                        try { if (Piece()) break; }
                        catch (Exception ex) when (ex is HttpRequestException or HttpIOException or TimeoutException)
                        {
                            if (file.Position > before) failed = 0; // it goes on, only with interruptions
                            if (++failed > Retries) throw new IOException(ex is HttpRequestException h ? WebFolder.Explain(h) : "The connection to the server broke off.", ex);
                            if (cancel.WaitHandle.WaitOne(BeforeRetry * failed)) cancel.ThrowIfCancellationRequested();
                        }
                    }

                    whole = true;
                }
                finally { if (!whole && partial != null && file.Position > 0) Secure(); }

                void Secure() { file.Flush(flushToDisk: true); kept.Safe = file.Position; }

                // true when the file is complete
                bool Piece()
                {
                    using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                    silence.CancelAfter(Silence);
                    try
                    {
                        using var request = new HttpRequestMessage(HttpMethod.Get, url);
                        if (file.Position > 0 && kept.Same != null) { request.Headers.Range = new(file.Position, null); request.Headers.IfRange = kept.Same; }
                        using var response = WebFolder.Http.Send(request, HttpCompletionOption.ResponseHeadersRead, silence.Token);
                        if ((int)response.StatusCode is >= 500 or 429 or 408) throw new HttpRequestException(HttpRequestError.Unknown);
                        if (WebFolder.Refused(response) is { } why) throw new IOException(why);
                        if (response.StatusCode != HttpStatusCode.PartialContent || response.Content.Headers.ContentRange?.From != file.Position) { kept.Safe = 0; file.SetLength(0); file.Position = 0; } // from the start
                        if (file.Position == 0)
                        {
                            if (response.StatusCode == HttpStatusCode.PartialContent) throw new IOException("The server sent another part of the file than asked for.");
                            kept.Size = response.Content.Headers.ContentLength ?? -1;
                            kept.Modified = response.Content.Headers.LastModified;
                            kept.Same = response.Headers.ETag is { IsWeak: false } tag ? new(tag) : kept.Modified is { } m ? new(m) : null;
                            if (kept.Size > most) throw new IOException("The file is too large for this.");
                            if (response.Content.Headers.ContentType?.MediaType == "text/html" && !IsPage(name)) throw new IOException("The server sent a web page instead of the file.");
                            CheckSpace(folder, kept.Size);
                        }
                        using var body = response.Content.ReadAsStream(silence.Token);
                        var buffer = new byte[256 * 1024];
                        while (WebFolder.Read(body, buffer, silence.Token) is > 0 and var n)
                        {
                            silence.CancelAfter(Silence);
                            if (file.Position + n > most) throw new IOException("The file is too large for this.");
                            Write(file, buffer, n);
                            if (partial != null && file.Position - kept.Safe >= SecureEvery) Secure();
                            got?.Invoke(file.Position, kept.Size);
                        }
                        return kept.Size < 0 || file.Position == kept.Size ? true : throw new TimeoutException();
                    }
                    catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new TimeoutException(); }
                    catch (Exception ex) when (cancel.IsCancellationRequested && ex is IOException or HttpRequestException) { throw new OperationCanceledException(cancel); } // broken off by us, not by the server
                }
            }
            // as a browser does: Windows then warns before a downloaded program runs
            ZoneInfo.Write(part, $"[ZoneTransfer]\r\nZoneId=3\r\nHostUrl={url}\r\n");
            if (kept.Modified is { } time) try { File.SetLastWriteTimeUtc(part, time.UtcDateTime); } catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { }
            // the old file stays until the new one is complete; if it can't go, both are kept
            if (replace && File.Exists(Path.Combine(folder, name))) Discard(Path.Combine(folder, name));
            while (true)
            {
                var final = FileOps.UniqueName(folder, name);
                try { File.Move(part, final); kept.File = null; return final; }
                catch (IOException) when (FileOps.Exists(final)) { } // another program was faster
            }
        }
        finally { if (partial == null || kept.File is { } left && new FileInfo(left) is not { Exists: true, Length: > 0 }) kept.Delete(); }
    }

    /// <summary>Puts a replaced file into the Recycle Bin. Tests must not use the real one.</summary>
    internal static Action<string> Discard { get; set; } = path => FileOps.RunOnShellThreadAsync(() => FileOps.Delete([path], permanent: false, IntPtr.Zero, silent: true)).GetAwaiter().GetResult();

    private static bool IsPage(string name) => Path.GetExtension(name).ToLowerInvariant() is ".html" or ".htm" or ".xhtml" or ".php" or ".asp" or ".aspx" or ".jsp" or "";

    internal sealed class DiskFullException(string message) : IOException(message);

    private static void CheckSpace(string folder, long size)
    {
        if (size <= 0) return;
        long free;
        try { free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return; } // a network folder: seen when it is full
        if (free < size) throw new DiskFullException($"There isn't enough space: {FileOps.FormatSize(size)} are needed, {FileOps.FormatSize(free)} are free.");
    }

    private static void Write(FileStream file, byte[] buffer, int count)
    {
        try { file.Write(buffer, 0, count); }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is 0x70 or 0x27) { throw new DiskFullException("The disk is full."); }
    }

    /// <summary>A name from a server as a name Windows accepts, which can't lead to another folder.</summary>
    internal static string SafeName(string name)
    {
        var safe = new StringBuilder(name.Length);
        foreach (char c in name) safe.Append(c < ' ' || c is '\u202e' or '\u202d' || Array.IndexOf(FileOps.InvalidNameChars, c) >= 0 ? '_' : c);
        var s = safe.ToString().Trim().TrimEnd('.', ' ');
        if (s.Length > 200) { var ext = Path.GetExtension(s); if (ext.Length > 20) ext = ""; s = s[..(200 - ext.Length)].TrimEnd('.', ' ') + ext; }
        if (s.Length == 0) return "_";
        var stem = s.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length == 4 && stem[..3] is "COM" or "LPT" && char.IsDigit(stem[3]) ? "_" + s : s;
    }
}
