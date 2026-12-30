using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace Fyltrix.Core;

/// <summary>How running copies of Fyltrix ask each other something: each answers on a pipe named after its process, one line in, one
/// line out. Only for the same Windows user, on this computer.</summary>
internal static class CopyLink
{
    private const int MaxLength = 2 * 1024 * 1024;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    /// <summary>Tests: the other copies, instead of the ones that really run.</summary>
    internal static Func<IReadOnlyList<int>>? OthersForTest;

    internal static string PipeName(int process) => $"Fyltrix.Copy.{process}";

    /// <summary>The other running copies of Fyltrix, wherever they were started from: they share the settings, so an update needs them all
    /// closed. Empty in any other program (tests), which must never touch the Fyltrix somebody is using.</summary>
    internal static IReadOnlyList<int> Others()
    {
        if (OthersForTest != null) return OthersForTest();
        if (!string.Equals(Path.GetFileName(Environment.ProcessPath), "Fyltrix.exe", StringComparison.OrdinalIgnoreCase)) return Array.Empty<int>();
        var found = new List<int>();
        foreach (var process in Process.GetProcessesByName("Fyltrix").Concat(Process.GetProcessesByName("FileLens")))
            using (process) if (process.Id != Environment.ProcessId && !IsLauncher(process)) found.Add(process.Id);
        return found;
    }

    /// <summary>The small program an installed copy is started with. It has the same name, no window, and stays until the window it
    /// started has closed: it belongs to that window and can't answer for itself.</summary>
    internal static bool IsLauncher(Process process)
    {
        try { return process.MainModule?.FileName is { } file && IsLauncher(file); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { return false; } // another user's, or just gone
    }

    internal static bool IsLauncher(string program) =>
        Path.GetDirectoryName(program) is { } folder && File.Exists(Path.Combine(folder, "current.json")) && File.Exists(Path.Combine(folder, Launcher.UpdateProtocol.CapabilityFile));

    /// <summary>Answers questions until disposed. <paramref name="answer"/> gives the reply, and what to do once it has been sent.</summary>
    internal static IDisposable Listen(int process, Func<string, Task<(string Reply, Action? After)>> answer)
    {
        var stop = new CancellationTokenSource();
        _ = Task.Run(() => ListenAsync(PipeName(process), answer, stop.Token));
        return new Listener(stop);
    }
    private sealed class Listener(CancellationTokenSource stop) : IDisposable { public void Dispose() => stop.Cancel(); }

    private static async Task ListenAsync(string name, Func<string, Task<(string, Action?)>> answer, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            Action? after = null;
            try
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
                limit.CancelAfter(Patience);
                if (await ReadAsync(pipe, limit.Token).ConfigureAwait(false) is { } question)
                {
                    (var reply, after) = await answer(question).ConfigureAwait(false);
                    await WriteAsync(pipe, reply, limit.Token).ConfigureAwait(false);
                    await ReadAsync(pipe, limit.Token).ConfigureAwait(false); // the other side has read it and hangs up
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                after = null; // the answer did not arrive, so nothing follows from it
                try { await Task.Delay(200, stop).ConfigureAwait(false); } catch (OperationCanceledException) { }
            }
            after?.Invoke();
        }
    }

    /// <summary>The other copy's answer, or null when it gives none: it is an older version, belongs to someone else or is stuck.</summary>
    internal static async Task<string?> AskAsync(int process, string question, TimeSpan? patience = null)
    {
        using var limit = new CancellationTokenSource(patience ?? Patience);
        try
        {
            using var pipe = new NamedPipeClientStream(".", PipeName(process), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(1500, limit.Token).ConfigureAwait(false);
            await WriteAsync(pipe, question, limit.Token).ConfigureAwait(false);
            return await ReadAsync(pipe, limit.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException) { return null; }
    }

    /// <summary>Waits until the copy has closed; false when it is still there after <paramref name="limit"/>.</summary>
    internal static async Task<bool> WaitForExitAsync(int process, TimeSpan limit)
    {
        try
        {
            using var other = Process.GetProcessById(process);
            using var clock = new CancellationTokenSource(limit);
            await other.WaitForExitAsync(clock.Token).ConfigureAwait(false);
            return true;
        }
        catch (ArgumentException) { return true; }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    private static Task WriteAsync(Stream pipe, string line, CancellationToken token) => pipe.WriteAsync(Encoding.UTF8.GetBytes(line.ReplaceLineEndings(" ") + "\n"), token).AsTask();

    private static async Task<string?> ReadAsync(Stream pipe, CancellationToken token)
    {
        var line = new MemoryStream();
        var part = new byte[4096];
        while (line.Length < MaxLength)
        {
            int n = await pipe.ReadAsync(part, token).ConfigureAwait(false);
            if (n == 0) return null;
            int end = Array.IndexOf(part, (byte)'\n', 0, n);
            line.Write(part, 0, end < 0 ? n : end);
            if (end >= 0) return Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length);
        }
        return null;
    }
}
