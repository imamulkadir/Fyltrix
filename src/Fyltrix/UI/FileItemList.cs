using System.Collections;
using System.Collections.ObjectModel;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The items of a folder, which knows where each one is. WPF asks for the place of every selected item and would go through
/// the whole list each time: seconds when thousands of files are selected in a large folder.</summary>
internal sealed class FileItemList : ObservableCollection<FileItem>, IList
{
    /// <summary>So many questions about an unchanged list make it worth remembering all places.</summary>
    private const int WorthRemembering = 8;
    private Dictionary<FileItem, int>? _places;
    private int _asked;

    internal FileItemList() { }
    internal FileItemList(List<FileItem> items) : base(items) { }

    // the views of WPF ask through IList
    int IList.IndexOf(object? value) => value is FileItem item ? Place(item) : -1;
    bool IList.Contains(object? value) => value is FileItem item && Place(item) >= 0;

    private int Place(FileItem item)
    {
        if (_places == null)
        {
            if (++_asked < WorthRemembering) return IndexOf(item);
            _places = new(Count, ReferenceEqualityComparer.Instance);
            for (int i = 0; i < Count; i++) _places.TryAdd(this[i], i);
        }
        return _places.TryGetValue(item, out int at) ? at : -1;
    }

    private void Forget() => (_places, _asked) = (null, 0);
    protected override void InsertItem(int index, FileItem item) { Forget(); base.InsertItem(index, item); }
    protected override void SetItem(int index, FileItem item) { Forget(); base.SetItem(index, item); }
    protected override void MoveItem(int oldIndex, int newIndex) { Forget(); base.MoveItem(oldIndex, newIndex); }
    protected override void RemoveItem(int index) { Forget(); base.RemoveItem(index); }
    protected override void ClearItems() { Forget(); base.ClearItems(); }
}
