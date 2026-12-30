using System.Diagnostics;
using System.Text.Json;

namespace Fyltrix.Core.Web;

/// <summary>A download as it is kept on the disk. No passwords and no cookies.</summary>
internal sealed class SavedDownload
{
    internal sealed record File(string Url, string Folder, string Name, long Size);

    public string Url { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsDirectory { get; set; }
    public long Size { get; set; } = -1;
    public DateTime Modified { get; set; }
    public string Folder { get; set; } = "";
    public bool Replace { get; set; }
    public bool FromBrowser { get; set; }
    public DownloadState State { get; set; }
    public string? Error { get; set; }

    // what has arrived of the current file: only what Windows has surely written counts after a power cut
    public string? Part { get; set; }
    public long PartSafe { get; set; }
    public long PartSize { get; set; } = -1;
    public string? PartTag { get; set; }
    public DateTimeOffset? PartModified { get; set; }

    // a folder that has been read
    public string? Target { get; set; }
    public int Files { get; set; } = 1;
    public int FilesDone { get; set; }
    public long Finished { get; set; }
    public long Total { get; set; } = -1;
    public List<string> Made { get; set; } = new();
    public List<File>? Left { get; set; }

    /// <summary>The file may be damaged or written by hand: nothing outside the chosen folder may be touched because of it.</summary>
    internal bool IsSound()
    {
        try
        {
            if (!WebFolder.TryParse(Url, out _) || !Path.IsPathFullyQualified(Folder) || Name.Length == 0 || State is not (DownloadState.Queued or DownloadState.Paused or DownloadState.Failed)) return false;
            if (Part != null && !(Inside(Part) && Part.EndsWith(".part", StringComparison.Ordinal))) return false;
            return (Target == null || Inside(Target)) && Made.All(Inside) && (Left == null || Target != null && Left.All(f => WebFolder.TryParse(f.Url, out _) && Inside(f.Folder) && WebDownload.SafeName(f.Name) == f.Name));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException) { return false; }
    }

    private bool Inside(string path) => Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder)) + "\\", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Keeps unfinished downloads on the disk, one file for each running Fyltrix. The next one that starts takes over what a closed one left.</summary>
internal sealed class DownloadStore(string folder, int process, Func<int, bool> isRunning)
{
    private string FileOf => Path.Combine(folder, process + ".json");

    internal static bool FyltrixRuns(int id)
    {
        try { using var p = Process.GetProcessById(id); return p.ProcessName.Equals("Fyltrix", StringComparison.OrdinalIgnoreCase); }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return false; }
    }

    internal List<SavedDownload> TakeOver()
    {
        var all = new List<SavedDownload>();
        try
        {
            if (!Directory.Exists(folder)) return all;
            foreach (var file in Directory.GetFiles(folder, "*.json").OrderBy(File.GetLastWriteTimeUtc))
            {
                if (!int.TryParse(Path.GetFileNameWithoutExtension(file), out int id) || id != process && isRunning(id)) continue;
                var mine = file + "." + Guid.NewGuid().ToString("N")[..8] + ".taken";
                try { File.Move(file, mine); } catch (IOException) { continue; } // another copy that starts at the same time has it
                try { all.AddRange((JsonSerializer.Deserialize<List<SavedDownload>>(File.ReadAllBytes(mine)) ?? new()).Where(d => d?.IsSound() == true)); }
                catch (JsonException ex) { Diagnostics.Log("Downloads", ex, "the saved list is damaged"); }
                File.Delete(mine);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Diagnostics.Log("Downloads", ex, "load"); }
        return all;
    }

    internal void Save(List<SavedDownload> downloads)
    {
        try
        {
            if (downloads.Count == 0) { File.Delete(FileOf); return; }
            Directory.CreateDirectory(folder);
            var pending = FileOf + ".tmp";
            using (var f = new FileStream(pending, FileMode.Create, FileAccess.Write)) { JsonSerializer.Serialize(f, downloads); f.Flush(flushToDisk: true); }
            File.Move(pending, FileOf, overwrite: true);
        }
        catch (DirectoryNotFoundException) { } // nothing was ever saved
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Diagnostics.Log("Downloads", ex, "save"); }
    }
}
