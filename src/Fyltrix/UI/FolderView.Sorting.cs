using System.Windows;
using System.Windows.Data;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Sorting a folder. A small one is sorted at once. In a large one, names alone take Windows half a second to compare: that
/// happens beside the window, which goes on showing the old order until the new one is ready.</summary>
public sealed partial class FolderView
{
    /// <summary>From this many items on, sorting leaves the window's thread.</summary>
    internal const int LargeFolder = 3_000;

    /// <summary>All that decides the order, taken from the window before the sorting starts.</summary>
    internal readonly record struct SortOrder(SortColumn Column, bool Ascending, bool Grouped, DateTime Now)
    {
        internal bool SameAs(SortOrder other) => (Column, Ascending, Grouped) == (other.Column, other.Ascending, other.Grouped) && (!Grouped || Now.Date == other.Now.Date);
    }

    /// <summary>What is compared, read once: a rename in the window can't change it half-way.</summary>
    private readonly record struct SortKey(FileItem Item, string Name, int Group);

    private int _sortVersion;
    private bool _sortWhenFound;
    /// <summary>A large folder is being sorted.</summary>
    internal bool IsSorting { get; private set; }

    private SortOrder OrderNow() => new(Sort, Ascending, WantsDateGroups, DateTime.Now);

    /// <summary>The items in this order; may run on any thread.</summary>
    internal static List<FileItem> Sorted(IReadOnlyCollection<FileItem> items, SortOrder order)
    {
        var keys = new SortKey[items.Count];
        int n = 0;
        foreach (var i in items) keys[n++] = new(i, i.Name, order.Grouped ? DateGroups.Rank(i.Modified, order.Now) : 0);
        var comparer = Comparer<SortKey>.Create((a, b) => Compare(a, b, order));
        if (n < 20_000 || Environment.ProcessorCount < 4) Array.Sort(keys, comparer);
        else keys = SortQuarters(keys, comparer);
        var sorted = new List<FileItem>(n);
        foreach (var k in keys) sorted.Add(k.Item);
        return sorted;
    }

    /// <summary>Four quarters side by side, then merged: a large folder is ready in less than half the time.</summary>
    private static SortKey[] SortQuarters(SortKey[] keys, IComparer<SortKey> comparer)
    {
        int n = keys.Length, half = n / 2;
        int[] at = { 0, half / 2, half, half + (n - half) / 2, n };
        Parallel.For(0, 4, i => Array.Sort(keys, at[i], at[i + 1] - at[i], comparer));
        var halves = new SortKey[n];
        Parallel.Invoke(() => Merge(keys, at[0], at[1], at[2], halves, comparer), () => Merge(keys, at[2], at[3], at[4], halves, comparer));
        Merge(halves, 0, half, n, keys, comparer);
        return keys;
    }

    private static void Merge(SortKey[] from, int start, int middle, int end, SortKey[] to, IComparer<SortKey> comparer)
    {
        for (int a = start, b = middle, i = start; i < end; i++)
            to[i] = b >= end || a < middle && comparer.Compare(from[a], from[b]) <= 0 ? from[a++] : from[b++];
    }

    private static int Compare(in SortKey x, in SortKey y, SortOrder order)
    {
        // the date group first (newest first; oldest first when sorted by date ascending), then the column
        if (x.Group != y.Group) return order.Column == SortColumn.Modified && order.Ascending ? y.Group.CompareTo(x.Group) : x.Group.CompareTo(y.Group);
        var (a, b) = (x.Item, y.Item);
        if (a.IsDirectory != b.IsDirectory && order.Column != SortColumn.Folder) return a.IsDirectory ? -1 : 1;
        int r = order.Column switch
        {
            SortColumn.Modified => a.Modified.CompareTo(b.Modified),
            SortColumn.Type => ReferenceEquals(a.TypeName, b.TypeName) ? 0 : string.Compare(a.TypeName, b.TypeName, StringComparison.CurrentCultureIgnoreCase),
            SortColumn.Size => a.Size.CompareTo(b.Size),
            SortColumn.Folder => string.Compare(a.Folder, b.Folder, StringComparison.CurrentCultureIgnoreCase),
            _ => 0,
        };
        if (r == 0) r = NameCompare(x.Name, y.Name);
        return order.Ascending ? r : -r;
    }

    /// <summary>Puts what is shown into the order chosen now. The selection stays.</summary>
    private void SortAgain(Func<int, bool> scrollToSelection)
    {
        int v = ++_sortVersion;
        if (IsSearching) _sortWhenFound = true; // what is still to be found gets its place at the end
        if (Items.Count >= LargeFolder) { _ = SortLargeAsync(v, scrollToSelection); return; }
        IsSorting = false;
        var order = OrderNow();
        ShowSorted(Sorted(Items, order), order, scrollToSelection);
    }

    private async Task SortLargeAsync(int v, Func<int, bool> scrollToSelection)
    {
        IsSorting = true;
        try
        {
            var shown = Items;
            var items = shown.ToList();
            var order = OrderNow();
            var sorted = await Task.Run(() => Sorted(items, order));
            // sorted again, or read again meanwhile: whatever comes next has the new order
            if (v != _sortVersion || _closed || !ReferenceEquals(shown, Items)) return;
            if (shown.Count != items.Count) { _sortWhenFound = true; return; } // a search has found more; sorted when it is done
            ShowSorted(sorted, order, scrollToSelection);
        }
        finally { if (v == _sortVersion) IsSorting = false; }
    }

    private void ShowSorted(List<FileItem> sorted, SortOrder order, Func<int, bool> scrollToSelection)
    {
        _groupNow = order.Now;
        var selected = SelectedItems.Select(i => i.FullPath).ToList();
        SetItems(sorted, selected, scrollToSelection(selected.Count));
    }

    /// <summary>The view of a new list with its filter and groups, put together once instead of again for each of them.</summary>
    private void PrepareView(System.Collections.ObjectModel.ObservableCollection<FileItem> items)
    {
        var view = CollectionViewSource.GetDefaultView(items);
        using (view.DeferRefresh())
        {
            view.Filter = FilterNow();
            IsGroupedByDate = WantsDateGroups;
            if (IsGroupedByDate && Mode == ViewMode.Details) view.GroupDescriptions.Add(new DateGroupDescription(_groupNow));
        }
    }
}
