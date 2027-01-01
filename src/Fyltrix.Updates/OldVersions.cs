using Fyltrix.Launcher;

namespace Fyltrix.Updates;

/// <summary>Removes versions that updates have left behind: everything older than the running version and the one before it, which stays
/// for going back. Called by the running application, whose shared lease on the startup gate keeps an update from starting meanwhile.</summary>
public static class OldVersions
{
    /// <param name="running">The version that calls; nothing happens unless it is the selected one.</param>
    /// <param name="inUse">True for a folder something outside still points to: a shortcut, a pin, a browser.</param>
    /// <returns>The versions that are gone now.</returns>
    public static IReadOnlyList<string> Remove(string root, string running, Func<string, bool> inUse, CancellationToken token = default)
    {
        var removed = new List<string>();
        try
        {
            root = StagingArea.CanonicalPath(root);
            StagingArea.RejectLinks(root);
            if (!UpdateProtocol.Supported(root) || File.Exists(Path.Combine(root, UpdateProtocol.JournalFile))) return removed;
            var file = Path.Combine(root, "current.json");
            if (new FileInfo(file).Length > ReleaseLayout.MaxPointerBytes || ReleaseLayout.ParsePointer(File.ReadAllBytes(file)) is not { } pointer || pointer.Current != running) return removed;
            var current = ReleaseVersion.Parse(running)!;
            var older = new DirectoryInfo(root).EnumerateDirectories("app-*")
                .Select(d => (Folder: d, Version: ReleaseVersion.Parse(d.Name[4..])))
                .Where(d => d.Version != null && d.Version.CompareTo(current) < 0).OrderByDescending(d => d.Version).ToList();
            static bool Complete(DirectoryInfo d) => File.Exists(Path.Combine(d.FullName, "Fyltrix.exe"));
            // Setup doesn't name a previous version: then the newest of the others is the one to go back to
            var back = older.FirstOrDefault(d => d.Folder.Name == "app-" + pointer.Previous && Complete(d.Folder)).Folder ?? older.FirstOrDefault(d => Complete(d.Folder)).Folder;
            var known = UpdateTransaction.ReadIni(Path.Combine(root, UpdateTransaction.InventoryName)).Where(e => e.Key.EndsWith("/Path", StringComparison.OrdinalIgnoreCase)).Select(e => e.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var (folder, _) in older)
            {
                token.ThrowIfCancellationRequested();
                if (folder.Name == back?.Name || folder.Name == "app-" + pointer.Previous || inUse(folder.FullName)) continue;
                try { if (RemoveOne(folder, known, token)) removed.Add(folder.Name[4..]); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // the rest goes at another start
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or OperationCanceledException) { }
        return removed;
    }

    private static bool RemoveOne(DirectoryInfo folder, HashSet<string> known, CancellationToken token)
    {
        var everything = new EnumerationOptions { RecurseSubdirectories = false, AttributesToSkip = 0 };
        var files = new List<FileInfo>();
        var folders = new List<DirectoryInfo>();
        bool Look(DirectoryInfo at)
        {
            if ((at.Attributes & FileAttributes.ReparsePoint) != 0) return false; // leads somewhere else
            folders.Add(at);
            foreach (var entry in at.EnumerateFileSystemInfos("*", everything))
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                if (entry is DirectoryInfo inside) { if (!Look(inside)) return false; }
                else files.Add((FileInfo)entry);
            }
            return true;
        }
        if (!Look(folder)) return false;
        // Somebody has put a file of their own there. A version that Setup installed isn't in the list at all.
        string Name(FileInfo f) => folder.Name + "/" + Path.GetRelativePath(folder.FullName, f.FullName).Replace('\\', '/');
        if (known.Any(k => k.StartsWith(folder.Name + "/", StringComparison.OrdinalIgnoreCase)) && files.Any(f => !known.Contains(Name(f)))) return false;

        var program = files.FirstOrDefault(f => f.Name.Equals("Fyltrix.exe", StringComparison.OrdinalIgnoreCase) && f.Directory!.FullName == folder.FullName);
        if (program != null)
        {
            program.IsReadOnly = false;
            using (program.Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } // refused while it runs
            program.Delete(); // first: half a version can never be started
        }
        foreach (var file in files.Where(f => f != program))
        {
            token.ThrowIfCancellationRequested();
            if (file.IsReadOnly) file.IsReadOnly = false;
            file.Delete();
        }
        for (int i = folders.Count - 1; i >= 0; i--) folders[i].Delete();
        return true;
    }
}
