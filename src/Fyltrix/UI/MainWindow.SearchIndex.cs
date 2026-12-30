using System.Windows.Threading;
using Fyltrix.Core;
using Fyltrix.Core.Search;
using Fyltrix.Launcher;

namespace Fyltrix.UI;

/// <summary>The index of file names for instant searches: started a moment after the window, follows Settings and the favourites, ends
/// with the window.</summary>
public sealed partial class MainWindow
{
    internal static string SearchIndexFile = System.IO.Path.Combine(DataFolders.SearchIndex, "names.bin");
    private NameIndex? _nameIndex;
    private bool _indexAllowed;
    private string _indexUses = "";
    private event Action? IndexChanged;

    /// <summary>Not for update trials and tests, which have nothing to do with the user's files.</summary>
    internal void StartSearchIndex(TimeSpan delay)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = delay };
        timer.Tick += (_, _) => { timer.Stop(); if (_windowClosed) return; _indexAllowed = true; FollowIndexSettings(); };
        timer.Start();
    }

    /// <summary>Settings or favourites changed.</summary>
    private void FollowIndexSettings()
    {
        if (!_indexAllowed) return;
        var now = Settings.WithAppliedValues(); // not what Settings only shows
        if (!now.SearchIndex)
        {
            CloseSearchIndex();
            NameIndex.Delete(SearchIndexFile);
            IndexChanged?.Invoke();
            return;
        }
        var folders = AppSettings.SearchIndexFolders(now.Favourites, now.SearchIndexAdded, now.SearchIndexRemoved);
        var uses = $"{now.ShowHidden}|{string.Join("|", folders)}";
        if (_nameIndex != null && uses == _indexUses) return;
        _indexUses = uses;
        if (_nameIndex == null)
        {
            _nameIndex = NameIndex.Current = new NameIndex(SearchIndexFile);
            _nameIndex.Changed += () => Dispatcher.BeginInvoke(() => IndexChanged?.Invoke());
        }
        _nameIndex.Use(folders, now.ShowHidden);
    }

    private void CloseSearchIndex()
    {
        if (ReferenceEquals(NameIndex.Current, _nameIndex)) NameIndex.Current = null;
        _nameIndex?.Dispose();
        _nameIndex = null;
        _indexUses = "";
    }
}
