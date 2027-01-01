using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Ellipse = System.Windows.Shapes.Ellipse;
using Fyltrix.Core;
using Fyltrix.Core.Tools;

namespace Fyltrix.UI;

/// <summary>Productivity tools: batch rename, duplicates, folder sizes, advanced search, checksums, tags and labels.</summary>
public sealed partial class MainWindow
{
    private string? CurrentFolder => View is { CanModify: true } v ? v.CurrentPath : null;

    private List<object> ToolsMenuItems()
    {
        var sel = View?.SelectedItems.Where(i => !i.IsDrive && !i.IsVirtual).ToList() ?? new List<FileItem>();
        var folder = CurrentFolder;
        return new List<object>
        {
            Theme.MenuItem("Advanced search…", "", AdvancedSearch, Keys("Advanced search…"), folder != null).Id("search-advanced"),
            Theme.MenuItem("Batch rename…", "", () => BatchRenameSelection(), null, sel.Count > 0).Id("batch-rename"),
            new Separator(),
            Theme.MenuItem("Find duplicate files…", "", () => FindDuplicates(folder != null ? new[] { folder } : Array.Empty<string>())).Id("duplicates"),
            Theme.MenuItem("Folder sizes…", "", () => FolderSizes(folder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))).Id("folder-sizes"),
            Theme.MenuItem("Compare folders…", "\uE8AB", () => CompareFolders(folder ?? "", "")).Id("folder-compare"),
            Theme.MenuItem("Download manager", LocationIcons.DownloadManager, () => OpenDownloads(), Keys("Download manager")).Id("download-manager"),
            Theme.MenuItem("Automation…", "\uE945", OpenAutomation).Id("automation"),
            Theme.MenuItem("Active shares…", "\uE72D", OpenShares).Id("shares"),
            Theme.MenuItem("Custom actions…", "\uE945", () => { if (new CustomActionsWindow(this, Settings).ShowDialog() == true) SetStatus("Custom actions saved."); }).Id("custom-actions-manage"),
            ClipboardHistoryMenu(),
            Theme.MenuItem("Checksums…", "", () => Checksums(sel.Where(s => !s.IsDirectory).Select(s => s.FullPath).ToList()), null, sel.Any(s => !s.IsDirectory)).Id("checksums"),
            new Separator(),
            Theme.MenuItem("Clean up tags of missing files", "", () => SetStatus($"Removed tags of {TagStore.Shared.RemoveMissing()} missing item(s).")).Id("tags-clean-up"),
            new Separator(),
            Theme.MenuItem("Command palette…", "\uE721", () => ShowPalette(), Keys("Command palette")).Id("palette"),
            Theme.MenuItem("Settings…", "\uE713", OpenSettings).Id("settings"),
            Theme.MenuItem("Check for updates…", "\uE895", CheckForUpdates).Id("updates"),
            Theme.MenuItem($"About {ProductBranding.Name}", "\uE946", () => AppIcon.ShowAbout(this)).Id("about"),
        };
    }

    private void ShowToolsMenu(UIElement anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
        foreach (var i in ToolsMenuItems()) menu.Items.Add(i);
        menu.IsOpen = true;
    }

    private MenuItem ShareItem(List<FileItem> real) => Theme.MenuItem("Share on this network…", "\uE72D", () => ShareWith(real.Select(r => r.FullPath))).Id("share");

    private MenuItem TagsMenu(List<FileItem> real) => MenuGroup.Create("Tags and labels", "\uE8EC", "group-tags",
        new object?[] { Theme.MenuItem("Tags…", "", () => EditTags(real.Select(r => r.FullPath).ToList())).Id("tags"), new Separator() }
            .Concat(Enum.GetValues<ColorLabel>().Select(l => (object?)LabelItem(l, real).Id("label"))).ToArray());

    /// <summary>The user's own actions that apply to all of the selection, or null.</summary>
    private MenuItem? CustomActionsMenu(List<FileItem> real)
    {
        if (real.Count == 0) return null;
        var actionItems = real.Select(r => (r.FullPath, r.IsDirectory)).ToList();
        var actions = Settings.CustomActions.Where(a => a.AppliesTo(actionItems)).ToList();
        return actions.Count == 0 ? null : Theme.SubMenu("Actions", "\uE945", actions.Select(a => (object)Theme.MenuItem(a.Name, null, () => RunCustomAction(a, actionItems.Select(i => i.FullPath).ToList())))).Id("custom-actions");
    }

    /// <summary>The tools that apply to a selection, for its Tools submenu.</summary>
    private IEnumerable<object?> ToolItems(FolderView view, List<FileItem> real)
    {
        if (real.Count == 0) yield break;
        if (view.CanModify && real.Count > 1) yield return Theme.MenuItem("Batch rename…", "", () => BatchRenameSelection()).Id("batch-rename");
        if (real.Any(r => !r.IsDirectory)) yield return Theme.MenuItem("Checksums…", "", () => Checksums(real.Where(r => !r.IsDirectory).Select(r => r.FullPath).ToList())).Id("checksums");
        var convertible = real.Where(r => !r.IsDirectory && (Core.Imaging.ImageService.CanDecode(r.FullPath)
            || FileKinds.KindFor(r.FullPath, false) is PreviewKind.Media or PreviewKind.NativeMedia)).Select(r => r.FullPath).ToList();
        if (convertible.Count > 0 && convertible.Count == real.Count) yield return Theme.MenuItem("Convert…", "", () => Convert(convertible)).Id("convert");
        var images = real.Where(r => !r.IsDirectory && Core.Imaging.ImageService.CanDecode(r.FullPath)).Select(r => r.FullPath).ToList();
        if (images.Count > 0 && view.CanModify) yield return Theme.MenuItem(images.Count == 1 ? "Convert to PDF" : $"Combine {images.Count} images into a PDF", "", () => ImagesToPdf(images)).Id("images-to-pdf");
        var pdfs = real.Where(r => !r.IsDirectory && r.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)).Select(r => r.FullPath).ToList();
        if (pdfs.Count == 1 && real.Count == 1) yield return Theme.MenuItem("PDF tools…", "", () => OpenPdfTools(pdfs[0])).Id("pdf-tools");
        if (pdfs.Count >= 2) yield return Theme.MenuItem($"Merge {pdfs.Count} PDFs…", "", () => MergePdfs(pdfs)).Id("pdf-merge");
        if (!real.All(r => r.IsDirectory)) yield break;
        yield return Theme.MenuItem("Find duplicates in…", "", () => FindDuplicates(real.Select(r => r.FullPath).ToList())).Id("duplicates-in");
        if (real.Count == 1) yield return Theme.MenuItem("Folder sizes…", "", () => FolderSizes(real[0].FullPath)).Id("folder-sizes");
        if (real.Count == 2) yield return Theme.MenuItem("Compare these folders", "\uE8AB", () => CompareFolders(real[0].FullPath, real[1].FullPath)).Id("compare-folders");
    }

    private MenuItem LabelItem(ColorLabel label, List<FileItem> items)
    {
        var color = TagStore.Color(label);
        var mi = new MenuItem { Header = label == ColorLabel.None ? "No label" : label.ToString() };
        if (color != null) mi.Icon = new Ellipse { Width = 10, Height = 10, Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)) };
        mi.Click += (_, _) =>
        {
            TagStore.Shared.SetLabel(items.Select(i => i.FullPath), label);
            SetStatus(label == ColorLabel.None ? "Label removed." : $"Labelled {items.Count} item(s) {label.ToString().ToLowerInvariant()}.");
        };
        return mi;
    }

    private void EditTags(List<string> paths)
    {
        if (new TagsDialog(this, paths).ShowDialog() == true) SetStatus("Tags saved.");
    }

    /// <summary>Re-reads labels and tags for everything on screen (after any change to the tag store).</summary>
    private void RefreshTags()
    {
        foreach (var view in FolderViews)
            foreach (var i in view.Items) i.ApplyTags(TagStore.Shared.Get(i.FullPath));
        RebuildSidebar();
    }

    // ------------------------------------------------------------------ tools

    private void BatchRenameSelection()
    {
        if (!CanExecute("delete")) return;
        if (View is not { CanModify: true } view) { SetStatus("Batch rename works in a folder (not in search results, archives or This PC)."); return; }
        var sel = view.SelectedItems.Where(i => !i.IsDrive).Select(i => i.FullPath).ToList();
        if (sel.Count == 0) { SetStatus("Select the items to rename first."); return; }
        var w = new BatchRenameWindow(this, sel);
        w.Renamed += (_, result) =>
        {
            ReleasePreviews(result.Renamed.Select(r => r.from));
            foreach (var (from, to) in result.Renamed) TagStore.Shared.Move(from, to);
            FolderIconsFollow(result.Renamed);
            _undo.Push(new BatchRenameUndo(result.Renamed));
            _ = view.Refresh(result.Renamed.Select(r => r.to));
            RefreshOtherViews(view, view.CurrentPath);
            SetStatus($"Renamed {result.Renamed.Count} item(s).{UndoHint}");
        };
        w.ShowDialog();
    }

    private void FindDuplicates(IEnumerable<string> folders)
    {
        var w = new DuplicatesWindow(this, folders);
        w.Recycled += (_, e) =>
        {
            ReleasePreviews(e.paths);
            _undo.Push(new DeleteUndo(e.paths, e.when));
            RefreshFolders(e.paths.Select(p => Path.GetDirectoryName(p) ?? p));
        };
        w.Show();
    }

    private void FolderSizes(string folder)
    {
        var w = new FolderSizeWindow(this, folder);
        w.OpenRequested += (_, path) =>
        {
            if (FolderTab() is not { } view) return;
            if (Directory.Exists(path)) view.Navigate(path);
            else view.Navigate(Path.GetDirectoryName(path)!, select: path);
            Activate();
        };
        w.Show();
    }

    private void Checksums(List<string> files)
    {
        if (files.Count == 0) { SetStatus("Select one or more files first."); return; }
        new ChecksumWindow(this, files).Show();
    }

    /// <summary>Records new files for Undo and shows them.</summary>
    private void FilesCreated(IReadOnlyList<string> files, string description)
    {
        if (files.Count == 0) return;
        _undo.Push(new CreatedUndo(description, files));
        var dirs = files.Select(f => Path.GetDirectoryName(f)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        RefreshFolders(dirs);
        if (View != null && dirs.Any(d => string.Equals(d.TrimEnd('\\'), View.CurrentPath.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
            _ = View.Refresh(files);
    }

    private void OpenPdfTools(string pdf)
    {
        var w = new PdfToolsWindow(this, pdf);
        w.FilesCreated += (_, files) => FilesCreated(files, files.Count == 1 ? $"Create '{Path.GetFileName(files[0])}'" : $"Create {files.Count} files from '{Path.GetFileName(pdf)}'");
        w.Show();
    }

    internal void CompareFolders(string left, string right)
    {
        var w = new FolderCompareWindow(this, left, right);
        w.FoldersChanged += (_, dirs) => RefreshFolders(dirs);
        w.Show();
    }

    private void Convert(List<string> files)
    {
        var w = new ConvertWindow(this, Settings, files);
        w.FilesCreated += (_, created) => FilesCreated(created, created.Count == 1 ? $"Create '{Path.GetFileName(created[0])}'" : $"Convert {created.Count} files");
        w.Show();
    }

    private void MergePdfs(List<string> pdfs)
    {
        var d = new PdfMergeDialog(this, pdfs);
        if (d.ShowDialog() == true && d.Output != null)
        {
            FilesCreated(new[] { d.Output }, $"Create '{Path.GetFileName(d.Output)}'");
            SetStatus($"Merged {pdfs.Count} PDFs into '{Path.GetFileName(d.Output)}'.");
        }
    }

    private async void ImagesToPdf(List<string> images)
    {
        var dir = Path.GetDirectoryName(images[0])!;
        var output = FileOps.UniqueName(dir, (images.Count == 1 ? Path.GetFileNameWithoutExtension(images[0]) : "Images") + ".pdf");
        try
        {
            await JobWindow.RunAsync(this, "Creating PDF", (p, ct) =>
            {
                p.Report(new OperationProgress($"Adding {images.Count} image(s)…"));
                Core.Pdf.PdfService.ImagesToPdf(images, output, ct);
            });
            FilesCreated(new[] { output }, $"Create '{Path.GetFileName(output)}'");
            SetStatus($"Created '{Path.GetFileName(output)}'.");
        }
        catch (OperationCanceledException) { SetStatus("Cancelled."); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or InvalidOperationException)
        {
            Dialogs.Error(this, "Convert to PDF", ex.Message);
        }
    }

    private void RunCustomAction(CustomAction a, List<string> paths)
    {
        try
        {
            a.Run(paths);
            SetStatus($"Started '{a.Name}'.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Dialogs.Error(this, a.Name, "The program couldn't be started: " + ex.Message);
        }
    }

    private SearchCriteria? _lastSearch;

    private void AdvancedSearch()
    {
        if (View == null || View.IsThisPC || View.IsArchive || View.IsWeb) { SetStatus("Open a folder first; the search covers it and its subfolders."); return; }
        if (View.IsSearchResults) View.EndSearch();
        var dlg = new SearchDialog(this, Settings, View.CurrentPath, _lastSearch);
        if (dlg.ShowDialog() != true || dlg.Result is not { } c) return;
        _lastSearch = c;
        View.StartSearch(c, c.Title);
        View.FocusList();
    }

    private void ShowTagged(string title, IEnumerable<string> paths)
    {
        FolderTab()?.ShowResults(title, paths.ToList());
    }

}
