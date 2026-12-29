using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The context menu's Windows 11-style icon row: the same file-operation commands as the keyboard shortcuts.</summary>
public sealed partial class MainWindow
{
    /// <summary>Adds the icon row (and a separator) at the top of <paramref name="menu"/>. Actions hidden in Settings →
    /// context menu are left out, exactly as their menu entries used to be.</summary>
    private void AddActionBar(ContextMenu menu, IEnumerable<ContextAction> actions)
    {
        var hidden = new HashSet<string>(Settings.HiddenMenuActions, StringComparer.OrdinalIgnoreCase);
        if (ContextActionBar.Create(menu, actions.Where(a => !hidden.Contains(a.Id))) is not { } bar) return;
        menu.Items.Insert(0, bar);
        menu.Items.Insert(1, new Separator());
    }

    /// <summary>Folder background: Paste only (into the folder being shown), and only when there is something to paste.</summary>
    private IEnumerable<ContextAction> BackgroundActions(bool canPaste)
    {
        // Shown only when there is something to paste (as in Windows 11); disabled when the destination can't take it.
        if (_clipboardFiles || _clipboardImage)
            yield return new ContextAction("paste", "Paste", "", WithKeys("Paste", "Paste"), canPaste, _ => Paste());
    }

    /// <summary>Selected items: Cut, Copy, Paste, Rename, Delete, in that order, with the existing availability rules.
    /// Paste on a single folder pastes into that folder (as Explorer does); otherwise into the folder being shown.
    /// Shift+click on Delete deletes permanently through the existing confirmation.</summary>
    private IEnumerable<ContextAction> ItemActions(FolderView view, IList<FileItem> selection)
    {
        var state = Availability(view, selection, executing: true);
        var first = selection[0];
        bool intoFolder = selection.Count == 1 && first.IsDirectory && !first.IsVirtual;
        bool pasteEnabled = intoFolder
            ? (_clipboardFiles || _clipboardImage) && FileAccessPolicy.WritableDirectory(first.FullPath)
            : state.Paste;
        string folderName = Path.GetFileName(first.FullPath.TrimEnd('\\'));
        yield return new ContextAction("cut", "Cut", "", WithKeys("Cut", "Cut"), state.Allows("cut"), _ => CopySelection(true));
        yield return new ContextAction("copy", "Copy", "", WithKeys("Copy", "Copy"), state.Allows("copy"), _ => CopySelection(false));
        // Shown only when there is something to paste (as in Windows 11); disabled when the destination can't take it.
        if (_clipboardFiles || _clipboardImage)
            yield return new ContextAction("paste", "Paste", "", intoFolder ? $"Paste into '{folderName}'" : WithKeys("Paste", "Paste"), pasteEnabled,
                _ => { if (intoFolder) PasteInto(first.FullPath); else Paste(); });
        yield return new ContextAction("rename", "Rename", "",
            selection.Count > 1 ? WithKeys("Rename", "Rename") + ": numbered names for the selected items" : WithKeys("Rename", "Rename"), state.Allows("rename"), _ => RenameSelection());
        yield return new ContextAction("delete", "Delete", "", WithKeys("Delete", "Delete to Recycle Bin") + ". Shift+click: " + WithKeys("delete permanently", "Delete permanently"), state.Allows("delete"),
            shift => DeleteSelection(permanent: shift));
    }
}
