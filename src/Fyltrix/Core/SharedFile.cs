using System.Security.Cryptography;
using System.Text;

namespace Fyltrix.Core;

/// <summary>A small file that several running copies of Fyltrix read and write (settings, tags). Each takes its turn, so what one
/// reads, changes and writes back can't be overtaken by another.</summary>
internal static class SharedFile
{
    /// <summary>For what only one running copy may do: a hold on it until the result is disposed or the process ends, or null while
    /// another copy has it. Doesn't wait.</summary>
    public static IDisposable? TryHold(string what)
    {
        try { return new FileStream(LockFile(what), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static string LockFile(string path) => Path.Combine(Path.GetTempPath(),
        $"Fyltrix-{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())), 0, 12)}.lock");

    /// <summary>Waits for this copy's turn with the file, until the result is disposed. Null when that isn't possible: carrying on
    /// is then better than not saving. The lock is a file in the temporary folder that Windows removes with its last handle, also
    /// after a crash. It is never in the settings folder, which an update copies and compares.</summary>
    public static IDisposable? Enter(string path)
    {
        var file = LockFile(path);
        for (var clock = System.Diagnostics.Stopwatch.StartNew(); ;)
        {
            try { return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (DirectoryNotFoundException) { return null; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) // someone else's turn, or just being removed
            {
                if (clock.ElapsedMilliseconds > 2000) return null;
                Thread.Sleep(5);
            }
        }
    }

    /// <summary>The text of the file, or null when there is none. Doesn't keep another copy from replacing it meanwhile.</summary>
    public static string? Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(file);
            return reader.ReadToEnd();
        }
        catch (FileNotFoundException) { return null; }
    }

    /// <summary>Replaces the file in one step: it is never seen half written, and stays as it was when this fails.</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = $"{path}.{Environment.ProcessId}.tmp";
        try
        {
            File.WriteAllText(tmp, text);
            for (int attempt = 1; ; attempt++)
            {
                try { File.Move(tmp, path, overwrite: true); return; }
                catch (Exception ex) when (attempt < 4 && (ex is IOException or UnauthorizedAccessException)) { Thread.Sleep(30); } // being read for a moment
            }
        }
        catch
        {
            try { File.Delete(tmp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }
}
