using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Why an inline rename ends.</summary>
internal enum RenameEnd
{
    /// <summary>Enter, or a click elsewhere in Fyltrix: a problem is shown, and the name can be corrected.</summary>
    Finish,
    /// <summary>The user went to another tab or program: a problem only marks the name, which waits for them.</summary>
    Leave,
}

/// <summary>Renaming in the list, as in File Explorer. Whatever ends it goes through <see cref="EndRename"/>, which does it once:
/// a click often causes several events (mouse, focus, tab). Esc is the only way that never renames.</summary>
public sealed partial class FolderView
{
    private sealed class RenameEdit
    {
        /// <summary>The file, also after a refresh or sorting replaced the list's items.</summary>
        public required FileItem Item { get; set; }
        public TextBox? Box { get; set; }
        /// <summary>Being renamed, or its problem is being shown: events meanwhile are not new wishes to rename.</summary>
        public bool Ending { get; set; }
        /// <summary>The list is getting new items: its box loses the keyboard by that, not by the user.</summary>
        public bool Moving { get; set; }
    }

    private RenameEdit? _rename;
    private RenameEdit? Renaming => _rename is { Item.IsEditing: true } edit ? edit : null;
    internal bool IsRenaming => Renaming != null;
    internal TextBox? RenameBox => Renaming?.Box;

    /// <summary>Tests: a dialog of Fyltrix's own has the focus.</summary>
    internal static bool? BehindDialogForTest;

    public void BeginRename()
    {
        if (List.SelectedItem is not FileItem item || item.IsDrive || item.IsVirtual) return;
        if (!EndRename(RenameEnd.Finish)) return;
        if (List.SelectedItems.Count > 1) { List.SelectedItems.Clear(); List.SelectedItem = item; }
        item.EditName = item.Name;
        item.IsEditing = true;
        _rename = new RenameEdit { Item = item };
        List.ScrollIntoView(item);
        int stem = item.IsDirectory ? item.Name.Length : Path.GetFileNameWithoutExtension(item.Name).Length;
        FocusRenameBox((0, stem == 0 ? item.Name.Length : stem));
    }

    /// <summary>Renames the file to what was typed. True when no edit is left; false when the name was refused and stays to be corrected.</summary>
    /// <param name="select">Select and show the renamed file; otherwise the selection stays as the user's click left it.</param>
    internal bool EndRename(RenameEnd how, bool select = false)
    {
        if (Renaming is not { } edit) { _rename = null; return true; }
        if (edit.Ending) return false;
        var name = edit.Item.EditName.Trim();
        if (name.Length == 0 || name == edit.Item.Name) { CancelRename(); return true; }

        edit.Ending = true;
        try
        {
            if (_host.CommitRename(this, edit.Item, name, select) is not { } problem) { CloseEdit(edit); return true; }
            _host.SetStatus($"Not renamed: {problem}");
            Mark(edit, problem);
            if (how == RenameEnd.Finish)
            {
                _host.ShowRenameProblem(problem);
                FocusRenameBox(null);
            }
            return false;
        }
        finally { edit.Ending = false; }
    }

    /// <summary>Esc: the file keeps its name.</summary>
    internal void CancelRename()
    {
        if (Renaming is not { } edit) return;
        edit.Item.EditName = edit.Item.Name;
        CloseEdit(edit);
    }

    private void CloseEdit(RenameEdit edit)
    {
        Unmark(edit.Box);
        if (ReferenceEquals(_rename, edit)) _rename = null;
        edit.Item.IsEditing = false;
    }

    internal bool IsInRenameBox(object? source) => Renaming?.Box is { } box && source is DependencyObject d && (ReferenceEquals(d, box) || box.IsAncestorOf(d as System.Windows.Media.Visual ?? List));

    // ------------------------------------------------------------------ keyboard and focus

    private void OnRenameKey(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: FileItem item } || !ReferenceEquals(Renaming?.Item, item)) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (EndRename(RenameEnd.Finish, select: true)) FocusItem(item);
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelRename();
            FocusItem(item);
        }
    }

    /// <summary>Stays in the box: the row under it would take the keyboard, and with it end the rename before the text menu opens.</summary>
    private void OnRenameRightDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is TextBox { IsKeyboardFocusWithin: false } box) box.Focus();
    }

    private void OnRenameLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // a box the list has replaced meanwhile, or the box while its rename is under way, has nothing to say
        if (Renaming is not { Ending: false, Moving: false } edit || !ReferenceEquals(sender, edit.Box)) return;
        if (e.NewFocus is DependencyObject to && (to is MenuBase or MenuItem || VisualTree.FindAncestor<MenuBase>(to) != null)) return; // its own Cut/Copy/Paste menu
        if (e.NewFocus != null) EndRename(RenameEnd.Leave);
        else RenameFocusGone(); // to another window, or nowhere
    }

    /// <summary>The window lost the keyboard. To another program: rename. To a dialog of Fyltrix's own, which nobody asked for by
    /// leaving the name: wait for it.</summary>
    internal void RenameFocusGone()
    {
        if (Renaming is not { } edit) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!ReferenceEquals(Renaming, edit) || edit.Box?.IsKeyboardFocusWithin == true || BehindDialog()) return;
            EndRename(RenameEnd.Leave);
        });
    }

    private bool BehindDialog()
    {
        if (BehindDialogForTest is { } test) return test;
        return PresentationSource.FromVisual(this) is HwndSource { Handle: var window } && !IsWindowEnabled(window);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr window);

    /// <summary>Back in the window or the tab: a name that still waits gets the keyboard again.</summary>
    internal bool ResumeRename()
    {
        if (Renaming is not { } edit) return false;
        if (edit.Box?.IsKeyboardFocusWithin != true) FocusRenameBox(null);
        return true;
    }

    /// <param name="selection">What to select in the box; null leaves it as it is.</param>
    private void FocusRenameBox((int Start, int Length)? selection, int triesLeft = 5)
    {
        var edit = Renaming;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (edit == null || !ReferenceEquals(Renaming, edit)) return;
            List.ScrollIntoView(edit.Item);
            List.UpdateLayout();
            var box = List.ItemContainerGenerator.ContainerFromItem(edit.Item) is ListViewItem row ? VisualTree.FindDescendant<TextBox>(row, t => Equals(t.Tag, "rename")) : null;
            if (box == null)
            {
                // the list has not made the row yet, for example just after sorting: what was typed must not be lost for that
                if (triesLeft > 0) Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { if (ReferenceEquals(Renaming, edit)) FocusRenameBox(selection, triesLeft - 1); });
                else if (edit.Box == null) { _host.SetStatus($"'{edit.Item.Name}' could not be shown, so it was not renamed."); CancelRename(); }
                return;
            }
            if (!ReferenceEquals(edit.Box, box)) { box.IsUndoEnabled = false; box.IsUndoEnabled = true; } // rows are used again: nothing of another file's name comes back
            edit.Box = box;
            box.Focus();
            Keyboard.Focus(box);
            if (selection is { } s) box.Select(s.Start, s.Length);
        });
    }

    // ------------------------------------------------------------------ a refused name

    private static void Mark(RenameEdit edit, string problem)
    {
        if (edit.Box is not { } box) return;
        box.BorderBrush = Theme.Brush("Danger");
        box.ToolTip = problem;
        box.TextChanged -= OnMarkedTextChanged;
        box.TextChanged += OnMarkedTextChanged;
    }

    private static void OnMarkedTextChanged(object sender, TextChangedEventArgs e) => Unmark((TextBox)sender);

    private static void Unmark(TextBox? box)
    {
        if (box == null) return;
        box.TextChanged -= OnMarkedTextChanged;
        box.ClearValue(Control.BorderBrushProperty);
        box.ClearValue(ToolTipProperty);
    }

    // ------------------------------------------------------------------ the list gets new items

    /// <summary>After a refresh or sorting: the edit goes on, on the same file.</summary>
    private void MoveRename(RenameEdit edit, (int Start, int Length)? selection)
    {
        edit.Moving = false;
        var item = Items.FirstOrDefault(i => string.Equals(i.FullPath, edit.Item.FullPath, StringComparison.OrdinalIgnoreCase));
        if (ReferenceEquals(item, edit.Item) && ReferenceEquals(_rename, edit)) { FocusRenameBox(selection); return; }
        if (item == null)
        {
            _host.SetStatus($"'{edit.Item.Name}' is no longer here, so it was not renamed.");
            CloseEdit(edit);
            return;
        }
        item.EditName = edit.Item.EditName;
        edit.Item.IsEditing = false;
        edit.Item = item;
        edit.Box = null;
        item.IsEditing = true;
        FocusRenameBox(selection);
    }
}
