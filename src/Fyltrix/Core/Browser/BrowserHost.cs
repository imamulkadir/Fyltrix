using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Fyltrix.Core.Browser;

/// <summary>Fyltrix as the program the add-on talks to. The browser starts it for one message (its standard input and output are the
/// connection); it has no window, gives the download to the Fyltrix that is open, or starts one, and ends with the answer.</summary>
internal static class BrowserHost
{
    internal const string Name = "com.fyltrix.downloads", Origin = "chrome-extension://";
    internal const string Offer = "browser ", HowFar = "browser? ";
    private const int MaxMessage = 1024 * 1024;
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    /// <summary>The browser gives the add-on's address as the first argument.</summary>
    internal static bool IsStart(string[] args) => args.Length > 0 && args[0].StartsWith(Origin, StringComparison.Ordinal);

    internal static void Run()
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        try
        {
            if (Read(input) is not { } request) return;
            BrowserLink.Heard(request.Browser, request.AddOn);
            var options = BrowserOptions.Read();
            if (request.Type == "hello") { Write(output, new("ready", Version: typeof(BrowserHost).Assembly.GetName().Version?.ToString(3), Options: options)); return; }
            if (options.WhyNot(request) is { } why) { Write(output, new("refused", why, Options: options)); return; }
            var gone = new CancellationTokenSource();
            new Thread(() => { try { while (input.ReadByte() >= 0) { } } catch (IOException) { } gone.Cancel(); }) { IsBackground = true }.Start(); // the browser was closed
            Write(output, Deliver(request, () => Write(output, new("asking")), gone.Token) with { Options = options });
        }
        catch (Exception ex) when (ex is IOException or JsonException or ObjectDisposedException) { } // the browser has hung up, or sent nonsense: it goes on by itself
    }

    internal static BrowserRequest? Read(Stream input)
    {
        var length = new byte[4];
        if (input.ReadAtLeast(length, 4, throwOnEndOfStream: false) < 4) return null;
        int size = BitConverter.ToInt32(length);
        if (size is <= 0 or > MaxMessage) return null;
        var message = new byte[size];
        input.ReadExactly(message);
        return JsonSerializer.Deserialize<BrowserRequest>(message, Json);
    }

    private static readonly object Writing = new();
    internal static void Write(Stream output, BrowserAnswer answer)
    {
        var message = JsonSerializer.SerializeToUtf8Bytes(answer, Json);
        lock (Writing) { output.Write(BitConverter.GetBytes(message.Length)); output.Write(message); output.Flush(); }
    }

    /// <summary>Tests: what starts Fyltrix when none is open.</summary>
    internal static Action Start { get; set; } = () => Process.Start(new ProcessStartInfo(UI.TaskbarIdentity.Current.Launcher) { UseShellExecute = true })?.Dispose();

    internal static BrowserAnswer Deliver(BrowserRequest request, Action stillAsking, CancellationToken gone)
    {
        var offer = Offer + JsonSerializer.Serialize(request, Json);
        var given = Give(offer);
        if (given == null)
        {
            try { Start(); } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return new("refused", "Fyltrix couldn't be started."); }
            for (long until = Environment.TickCount64 + 20_000; given == null && Environment.TickCount64 < until && !gone.IsCancellationRequested; Thread.Sleep(300)) given = Give(offer);
        }
        if (given is not { } to) return new("refused", "No open Fyltrix could take the download.");
        if (to.Answer.Ticket is not { } ticket) return to.Answer;
        int silent = 0;
        long told = Environment.TickCount64;
        while (!gone.IsCancellationRequested)
        {
            Thread.Sleep(250);
            var now = Parse(CopyLink.AskAsync(to.Process, HowFar + ticket).GetAwaiter().GetResult());
            if (now == null) { if (++silent >= 3) return new("refused", "Fyltrix was closed."); continue; }
            silent = 0;
            if (now.State != "asking") return now with { Ticket = null };
            if (Environment.TickCount64 - told > 5000) { told = Environment.TickCount64; stillAsking(); } // keeps the add-on awake
        }
        return new("refused");
    }

    /// <summary>To the window used last. Null when none can take it: older versions don't know the question.</summary>
    private static (int Process, BrowserAnswer Answer)? Give(string offer)
    {
        foreach (var process in CopyLink.Others().OrderByDescending(p => UI.MainWindow.LastUsedOf(p)))
        {
            AllowSetForegroundWindow(process); // the question for the folder must not open behind the browser
            if (Parse(CopyLink.AskAsync(process, offer).GetAwaiter().GetResult()) is { } answer) return (process, answer);
        }
        return null;
    }

    private static BrowserAnswer? Parse(string? text)
    {
        try { return text == null ? null : JsonSerializer.Deserialize<BrowserAnswer>(text, Json) is { State.Length: > 0 } a ? a : null; }
        catch (JsonException) { return null; }
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
}
