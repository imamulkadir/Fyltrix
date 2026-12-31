using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Core.Tools;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Large folders are sorted beside the window: the same order as before, the last choice wins, and nothing gets lost.</summary>
[Collection("UI")]
public sealed class LargeFolderTests
{
    /// <summary>The order as it was worked out before, item by item in the window.</summary>
    private static List<FileItem> Before(List<FileItem> items, FolderView.SortOrder o)
    {
        int Cmp(FileItem a, FileItem b)
        {
            if (o.Grouped)
            {
                int g = DateGroups.Rank(a.Modified, o.Now).CompareTo(DateGroups.Rank(b.Modified, o.Now));
                if (g != 0) return o.Column == SortColumn.Modified && o.Ascending ? -g : g;
            }
            if (a.IsDirectory != b.IsDirectory && o.Column != SortColumn.Folder) return a.IsDirectory ? -1 : 1;
            int r = o.Column switch
            {
                SortColumn.Modified => a.Modified.CompareTo(b.Modified),
                SortColumn.Type => string.Compare(a.TypeName, b.TypeName, StringComparison.CurrentCultureIgnoreCase),
                SortColumn.Size => a.Size.CompareTo(b.Size),
                SortColumn.Folder => string.Compare(a.Folder, b.Folder, StringComparison.CurrentCultureIgnoreCase),
                _ => 0,
            };
            if (r == 0) r = Native.StrCmpLogicalW(a.Name, b.Name);
            return o.Ascending ? r : -r;
        }
        var list = items.ToList(); list.Sort(Cmp); return list;
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(700)] [InlineData(20_003)] // the last one is sorted in quarters
    public void The_order_is_the_same_as_before(int n)
    {
        var random = new Random(4); var now = new DateTime(2026, 12, 30, 15, 0, 0);
        string[] types = { "Text", "text", "PDF", "Word", "Folder" };
        var items = Enumerable.Range(0, n).Select(i =>
        {
            int number = i * 7919 % Math.Max(n, 1);
            return new FileItem($@"C:\t\{(char)('a' + number % 3)}\Item {number}{(i % 5 == 0 ? "" : ".x" + i % 4)} n{i}", i % 9 == 0, random.Next(50), now.AddHours(-random.Next(9000))) { TypeName = types[i % types.Length] };
        }).ToList();
        foreach (var column in Enum.GetValues<SortColumn>())
            foreach (var ascending in new[] { true, false })
                foreach (var grouped in new[] { false, true })
                {
                    var order = new FolderView.SortOrder(column, ascending, grouped, now);
                    Assert.True(Before(items, order).SequenceEqual(FolderView.Sorted(items, order)), $"{column} {ascending} {grouped}");
                }
    }

    private static void WithLarge(Action<TempDir, MainWindow, FolderView> check)
    {
        using var t = new TempDir(); var dir = t.Dir("large"); const int n = FolderView.LargeFolder + 50;
        for (int i = 0; i < n; i++) File.WriteAllBytes(Path.Combine(dir, $"f{i}.txt"), new byte[i % 7]);
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, dir); w.Settings.ConfirmCloseTabs = false;
            try { Assert.Equal(n, w.View!.Items.Count); check(t, w, w.View); }
            finally { w.Close(); }
        });
    }
    private static bool InOrder(FolderView view, SortColumn column, bool ascending) =>
        view.Items.SequenceEqual(FolderView.Sorted(view.Items, new(column, ascending, view.IsGroupedByDate, DateTime.Now)));

    [Fact]
    public void Sorting_leaves_the_window_free_keeps_the_selection_and_the_last_choice_wins() => WithLarge((_, _, view) =>
    {
        var before = view.Items; int shown = 0; view.ItemsLoaded += (_, _) => shown++;
        view.SelectPaths(new[] { view.Items[5].FullPath, view.Items[9].FullPath }); var selected = view.SelectedItems.Select(i => i.Name).ToHashSet();
        view.SortBy(SortColumn.Size, true);
        Assert.Same(before, view.Items); Assert.True(view.IsSorting); // it returned at once, the old order is still shown
        view.SortBy(SortColumn.Name, false);
        Sta.WaitUntil(() => !view.IsSorting, "sorted"); Sta.DoEvents(150);
        Assert.Equal(1, shown); Assert.True(InOrder(view, SortColumn.Name, false)); Assert.Equal(before.Count, view.Items.Count);
        Assert.Equal(selected, view.SelectedItems.Select(i => i.Name).ToHashSet());
        view.SortBy(SortColumn.Size, true); view.SelectPaths(new[] { view.Items[1].FullPath }); var meanwhile = view.SelectedItems.Single().Name;
        Sta.WaitUntil(() => !view.IsSorting, "sorted"); Assert.Equal(meanwhile, view.SelectedItems.Single().Name); // chosen while it sorted
    });

    /// <summary>When the keyboard was used last, WPF's list selects the row the keyboard goes to, alone. Fyltrix moves the keyboard after sorting,
    /// refreshing and grouping, and with the arrow keys in the thumbnails: what is selected has to stay.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(96)]
    public void After_using_the_keyboard_a_selection_survives_sorting_refreshing_and_grouping(int tiles)
    {
        using var t = new TempDir();
        for (int i = 0; i < 12; i++) t.File($"data/f{i:00}.txt", new string('x', i % 5));
        Sta.Run(() =>
        {
            var w = MainWindowUiTests.OpenWindow(t, t["data"], s => s.ViewTileSize = tiles);
            try
            {
                var view = w.View!; bool grouped = false; view.GroupByDateFor = _ => grouped;
                string[] some = { "f03.txt", "f04.txt", "f08.txt" };
                void KeyboardWasLast() => typeof(InputManager).GetProperty(nameof(InputManager.MostRecentInputDevice))!.GetSetMethod(true)!.Invoke(InputManager.Current, new object[] { Keyboard.PrimaryDevice });
                void Same(string after)
                {
                    KeyboardWasLast(); Sta.DoEvents(200);
                    Assert.True(some.SequenceEqual(view.SelectedItems.Select(i => i.Name).Order()), $"after {after}: {string.Join(", ", view.SelectedItems.Select(i => i.Name))}");
                }
                view.SelectPaths(new[] { view.Items[0].FullPath });
                Sta.WaitUntil(() => view.List.IsKeyboardFocusWithin && Keyboard.FocusedElement is ListViewItem, "a row has the keyboard");
                KeyboardWasLast(); view.SelectPaths(some.Select(n => t["data/" + n])); Same("selecting");
                foreach (var ascending in new[] { false, true }) { view.SortBy(SortColumn.Size, ascending); Sta.WaitUntil(() => !view.IsSorting, "sorted"); Same("sorting"); }
                for (int i = 0; i < 2; i++) { var refresh = view.Refresh(); KeyboardWasLast(); Sta.WaitUntil(() => refresh.IsCompleted, "refreshed"); Same("refreshing"); }
                foreach (var on in new[] { true, false }) { grouped = on; view.RefreshGrouping(); KeyboardWasLast(); Sta.WaitUntil(() => !view.IsSorting, "grouped"); Same("grouping"); }
                Assert.IsType<ListViewItem>(Keyboard.FocusedElement);     // and the keyboard is still in the list
            }
            finally { w.SetView(0); w.Close(); }
        });
    }

    [Fact]
    public void Another_order_or_groups_chosen_while_the_folder_is_read_are_used() => WithLarge((t, _, view) =>
    {
        bool grouped = false; view.GroupByDateFor = _ => grouped;
        var refresh = view.Refresh(); view.SortBy(SortColumn.Size, false); grouped = true;
        Sta.WaitUntil(() => refresh.IsCompleted && !view.IsSorting, "read again"); Sta.DoEvents(100);
        Assert.True(view.IsGroupedByDate); Assert.True(InOrder(view, SortColumn.Size, false));
        grouped = false; view.RefreshGrouping(); Sta.WaitUntil(() => !view.IsSorting, "ungrouped");
        Assert.False(view.IsGroupedByDate); Assert.True(InOrder(view, SortColumn.Size, false));
        view.SetFilter("f12"); int filtered = view.List.Items.Count; Assert.InRange(filtered, 1, 200);
        view.SortBy(SortColumn.Name, true); Sta.WaitUntil(() => !view.IsSorting, "sorted"); Assert.Equal(filtered, view.List.Items.Count); // the filter stays
    });

    [Fact]
    public void A_large_selection_survives_sorting_refreshing_and_grouping_without_a_long_wait() => WithLarge((_, w, view) =>
    {
        var some = view.Items.Where((_, i) => i % 3 != 0).Select(i => i.FullPath).ToHashSet(); bool grouped = false; view.GroupByDateFor = _ => grouped;
        void Same(string after) { Assert.Equal(some.Count, view.SelectedItems.Count); Assert.True(view.SelectedItems.All(i => some.Contains(i.FullPath)), after); }
        view.SelectPaths(view.Items.Take(50).Select(i => i.FullPath).ToList()); view.SelectPaths(some); Same("select");
        view.SortBy(SortColumn.Size, false); Sta.WaitUntil(() => !view.IsSorting, "sorted"); Same("sort");
        var refresh = view.Refresh(); Sta.WaitUntil(() => refresh.IsCompleted, "refreshed"); Same("refresh");
        grouped = true; view.RefreshGrouping(); Sta.WaitUntil(() => !view.IsSorting, "grouped"); Same("group");
        view.SetFilter("f1"); view.SetFilter(""); view.SelectPaths(some); Same("filter");
        view.List.UnselectAll(); Assert.Empty(view.SelectedItems);
    });

    [Fact]
    public void The_list_knows_where_each_item_is_also_after_changes()
    {
        var items = Enumerable.Range(0, 40).Select(i => new FileItem($@"C:\t\{i}", false, i, DateTime.Now)).ToList();
        var list = new FileItemList(items); System.Collections.IList asked = list; var other = new FileItem(@"C:\t\1", false, 1, DateTime.Now);
        void Check() { for (int round = 0; round < 2; round++) { for (int i = 0; i < list.Count; i++) { Assert.Equal(i, asked.IndexOf(list[i])); Assert.True(asked.Contains(list[i])); } Assert.Equal(-1, asked.IndexOf(other)); Assert.Equal(-1, asked.IndexOf("x")); } }
        Check(); list.RemoveAt(3); Check(); list.Insert(0, items[3]); Check(); list.Move(0, 20); Check();
        list[5] = other; Assert.Equal(5, asked.IndexOf(other)); list[5] = items[3]; list.Clear(); Assert.Equal(-1, asked.IndexOf(items[0])); list.Add(items[0]); Check();
    }

    [Fact]
    public void Leaving_the_folder_while_it_sorts_is_safe() => WithLarge((t, _, view) =>
    {
        t.File("small/a.txt", "a"); view.SortBy(SortColumn.Size, true); view.Navigate(t["small"]);
        Sta.WaitUntil(() => view.Items.Count == 1, "other folder"); Sta.DoEvents(200); Assert.Equal("a.txt", view.Items.Single().Name);
    });

    [Fact]
    public void Sorting_during_a_search_loses_no_results() => WithLarge((_, w, view) =>
    {
        w.Settings.SearchFinds = ItemTypeFilter.All;
        view.StartSearch("f*.txt"); view.SortBy(SortColumn.Name, false);
        Sta.WaitUntil(() => !view.IsSearching && !view.IsSorting, "search and sort"); Sta.DoEvents(100);
        Assert.Equal(FolderView.LargeFolder + 50, view.Items.Count); Assert.True(InOrder(view, SortColumn.Name, false));
    });
}
