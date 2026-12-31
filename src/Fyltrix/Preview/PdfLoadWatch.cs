using System.IO;
using System.Runtime.InteropServices;
using Fyltrix.UI;

namespace Fyltrix.Preview;

/// <summary>Very rarely Microsoft's PDF viewer reports a PDF as loaded but never lays out its pages; only loading it again helps. When a
/// visible PDF has no pages for several seconds, it is loaded once more. Never while it may be waiting for a password.</summary>
internal sealed class PdfLoadWatch(PreviewPane pane)
{
    internal static TimeSpan Every = TimeSpan.FromSeconds(2); // tests shorten it
    /// <summary>Looks in a row without pages before the PDF is loaded again.</summary>
    internal const int Patience = 4;
    /// <summary>Tests: what the viewer is said to show; null asks it.</summary>
    internal static Func<PreviewPane, bool?>? HasPagesForTest;
    private readonly PdfPageOutline _page = new(pane);
    private int _round;
    private string? _again;
    internal int Reloads { get; private set; }

    /// <summary>A PDF was loaded.</summary>
    internal async void Loaded(string path)
    {
        int round = ++_round;
        if (_again != path) _again = null; // another file
        try
        {
            // a large file takes the viewer longer, for example from a network folder
            int patience = Patience + (int)Math.Min(60, new FileInfo(path).Length / (20 << 20)), empty = 0;
            for (int look = 0; look < 90; look++)
            {
                await Task.Delay(Every);
                if (round != _round || !pane.ShowsNativePdf || pane.CurrentPath != path) return;
                if (!pane.IsVisible) { empty = 0; continue; } // nobody sees it, and a hidden viewer may wait
                bool? pages = HasPagesForTest?.Invoke(pane) ?? await _page.HasPagesAsync();
                if (pages == true) { _again = null; return; }
                empty = pages == false ? empty + 1 : 0;
                if (empty < patience) continue;
                if (_again == path || await Task.Run(() => MayAskForPassword(path)) || round != _round) return; // once is enough
                _again = path; Reloads++;
                Core.Diagnostics.Info("Preview engine", "the PDF viewer showed no pages; loaded again", path);
                pane.Web.CoreWebView2.Reload();
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or COMException) { } // the file or the viewer is gone
    }

    /// <summary>Encrypted PDFs name their encryption in plain text.</summary>
    internal static bool MayAskForPassword(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new byte[1 << 20]; int kept = 0, read; var word = "/Encrypt"u8;
        while ((read = file.Read(buffer, kept, buffer.Length - kept)) > 0)
        {
            int all = kept + read;
            if (buffer.AsSpan(0, all).IndexOf(word) >= 0) return true;
            kept = Math.Min(word.Length - 1, all);
            buffer.AsSpan(all - kept, kept).CopyTo(buffer);
        }
        return false;
    }
}
