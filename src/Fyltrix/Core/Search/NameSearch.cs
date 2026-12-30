namespace Fyltrix.Core.Search;

/// <summary>A search for names below a folder: with the index where it knows the folder, on the disk otherwise. The results are the same;
/// only their order differs.</summary>
internal static class NameSearch
{
    internal static IEnumerable<FileSystemInfo> Find(string root, string pattern, EnumerationOptions rules, bool hidden, NameIndex? index, CancellationToken cancel)
    {
        var answer = index?.Find(root, pattern, rules.MatchCasing == MatchCasing.CaseSensitive, hidden);
        HashSet<string>? shown = null;
        if (answer != null)
        {
            if (!answer.Complete) shown = new(StringComparer.Ordinal);
            // each folder is read as always, so size, date and whether the file is still there are those of now
            var here = new EnumerationOptions { RecurseSubdirectories = false, IgnoreInaccessible = rules.IgnoreInaccessible, MatchCasing = rules.MatchCasing, MatchType = rules.MatchType, AttributesToSkip = rules.AttributesToSkip };
            foreach (var folder in answer.Folders)
            {
                if (cancel.IsCancellationRequested) yield break;
                foreach (var info in InFolder(folder, pattern, here))
                {
                    shown?.Add(info.FullName);
                    yield return info;
                }
            }
            if (answer.Complete) yield break;
        }
        foreach (var info in new DirectoryInfo(root).EnumerateFileSystemInfos(pattern, rules))
            if (shown?.Contains(info.FullName) != true) yield return info;
    }

    private static List<FileSystemInfo> InFolder(string folder, string pattern, EnumerationOptions rules)
    {
        try { return new DirectoryInfo(folder).EnumerateFileSystemInfos(pattern, rules).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return new(); } // gone since
    }
}
