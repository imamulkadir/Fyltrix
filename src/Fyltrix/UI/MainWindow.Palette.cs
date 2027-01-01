using System.Windows;
using Fyltrix.Core;
using Fyltrix.Core.Archives;
using Fyltrix.Core.Tools;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.UI;

/// <summary>Command palette (Ctrl+Shift+P) and Settings.</summary>
public sealed partial class MainWindow
{
    internal CommandPalette ShowPalette() => ShowPaletteForTest(null);

    /// <summary><paramref name="created"/> gets the palette's window handle before it is shown (tests hide it with DWM cloaking).</summary>
    internal CommandPalette ShowPaletteForTest(Action<IntPtr>? created)
    {
        EndRenames(RenameEnd.Leave); // its commands act on the file
        var p = new CommandPalette(this, PaletteEntries);
        if (created != null) p.SourceInitialized += (_, _) => created(new System.Windows.Interop.WindowInteropHelper(p).Handle);
        p.Show();
        return p;
    }

    private void OpenSettings() => OpenSettings(null);

    /// <summary>Settings has one tab: it is opened, or shown again as it was left.</summary>
    internal SettingsPage OpenSettings(string? category)
    {
        var page = SettingsTab;
        if (page == null)
        {
            page = new SettingsPage(this, Settings, _templates, WindowsNewTypes(), SettingsHostFor());
            var tab = NewTab(page);
            page.Closed += () => RemoveTab(tab);
            page.SearchField.MaxWidth = 480;
            page.SearchField.Margin = new Thickness(Metrics.Now.BarInset, 6, Metrics.Now.BarInset, 6);
            page.SearchField.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        ActivateTab(_tabs.First(t => t.Content == page));
        if (category != null) page.SelectTab(category);
        return page;
    }

    /// <summary>The open Settings page, in whichever tab is shown.</summary>
    internal SettingsPage? SettingsTab => _tabs.Select(t => t.Content).OfType<SettingsPage>().FirstOrDefault();

    /// <summary>Address, toolbar and preview belong to a folder. The sidebar stays with Settings: it shows changes at once, and leads back.</summary>
    private void ShowTabChrome()
    {
        bool folder = _active is not { IsFolder: false };
        foreach (var e in _folderChrome) e.Visibility = folder ? Visibility.Visible : Visibility.Collapsed;
        bool settings = _active is { First: SettingsPage };
        _settingsBar.Child = settings ? SettingsTab?.SearchField : null;
        _settingsBar.Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        FitPreview();
    }

    /// <summary>What Settings needs from this window: toolbar and command catalogues, and actions that act at once.</summary>
    internal SettingsHost SettingsHostFor()
    {
        _shown = ShownSettings();
        return new(
        ToolbarButtons,
        ToolbarCommandChoices(),
        () => RecentFolder is { IsThisPC: false, IsSearchResults: false } v ? v.Title : null,
        () => RecentFolder is { } v && Settings.HasOwnView(ViewKey(v)),
        ResetFolderView,
        () => ClearRecent(),
        () => ClearFavourites())
        {
            ReadUpdateStatus = ReadUpdatesStatus,
            ReadUpdateStep = UpdateStepNow,
            DoUpdateStep = DoUpdateStepAsync,
            ReadUpdateNotes = () => (UpdatesSession.AvailableVersion, UpdatesSession.Notes),
            CanInstallUpdates = UpdatesSession.LayoutRoot != null,
            SubscribeUpdateStatus = handler => updateStatusChanged += handler,
            UnsubscribeUpdateStatus = handler => updateStatusChanged -= handler,
            FolderApp = FolderApp,
            BrowserLink = BrowserLink,
            ReadIndexStatus = () => _nameIndex?.Status(),
            RebuildIndex = () => { _nameIndex?.Rebuild(); IndexChanged?.Invoke(); },
            SubscribeIndex = handler => IndexChanged += handler,
            UnsubscribeIndex = handler => IndexChanged -= handler,
            Show = ShowSettings,
            Status = text => SetStatus(text)
        };
    }

    private (bool Hidden, bool Extensions, ItemTypeFilter Finds, (ThemeMode, ThemeColour, Density, TextSize) Look, bool Rail) ShownSettings() =>
        (Settings.ShowHidden, Settings.ShowExtensions, Settings.SearchFinds, (Settings.Theme, Settings.Colour, Settings.Density, Settings.TextSize), Settings.SidebarCollapsed);
    /// <summary>What this window shows now, to redo only what a change in Settings affects.</summary>
    private (bool Hidden, bool Extensions, ItemTypeFilter Finds, (ThemeMode, ThemeColour, Density, TextSize) Look, bool Rail) _shown;

    /// <summary>Settings changed: shows them at once, as a preview or (<paramref name="applied"/>) for good.</summary>
    private void ShowSettings(bool applied)
    {
        var (before, now) = (_shown, ShownSettings());
        _shown = now;
        if (now.Rail && !before.Rail && _sidebarCol.ActualWidth > Metrics.Now.RailWidth) Settings.SidebarWidth = _sidebarCol.ActualWidth; // to open it as wide again
        if (before.Look != now.Look) Theme.Change(System.Windows.Application.Current, Settings.Theme, Settings.Colour, Settings.Density, Settings.TextSize);
        ApplySettings(before.Hidden != now.Hidden || before.Extensions != now.Extensions, before.Finds != now.Finds, applied);
        foreach (var view in FolderViews) ApplyView(view);
        if (before.Rail != now.Rail) MoveSidebar();
    }

    /// <summary>Puts settings into effect without a restart. A preview (not <paramref name="applied"/>) only changes what is seen.</summary>
    internal void ApplySettings(bool relist = true, bool refilter = true, bool applied = true)
    {
        RefreshShortcutTexts();
        if (applied) FollowIndexSettings();
        if (applied) ReloadTemplates(); // New-menu visibility applies to the next menu
        FileItem.HideExtensions = !Settings.ShowExtensions;
        ShowFolderIcons();
        if (relist) foreach (var view in FolderViews) _ = view.Refresh(); // names with/without extensions, hidden files
        if (refilter) foreach (var view in FolderViews) if (!view.IsSearchResults) view.SetFilter(view.Filter);
        foreach (var t in _tabs) UpdateTabHeader(t);
        ApplyToolbar();
        RebuildSidebar();
        UpdateSearchChrome();
        UpdateCommands();
        if (applied) ApplyUpdatePreferences();
    }

    internal IEnumerable<PaletteEntry> PaletteEntries(string text) => PaletteEntries(text, null);

    private IEnumerable<PaletteEntry> PaletteEntries(string text, CommandState? sharedState, bool includePlaces = true)
    {
        var view = View;
        var sel = view?.SelectedItems.Where(i => !i.IsDrive && !i.IsVirtual).ToList() ?? new List<FileItem>();
        var files = sel.Where(s => !s.IsDirectory).Select(s => s.FullPath).ToList();
        bool canModify = view?.CanModify == true;
        var available = sharedState ?? Availability();
        var list = new List<PaletteEntry>();
        void Cmd(string title, string category, Action run, string? gesture = null, bool when = true, string? detail = null, string? id = null)
        {
            if (ShortcutMap.Command(id ?? title) != null) gesture = Keys(id ?? title); // the user may have chosen others
            if (when) list.Add(new PaletteEntry(title, category, run, gesture, detail) { Id = id ?? title });
        }

        // typed path → go there
        var typed = text.Trim().Trim('"');
        if (typed.Length > 2 && (typed.Contains('\\') || typed.Contains(':') || typed.StartsWith('%')))
        {
            var path = FolderView.NormalizePath(typed);
            if (FolderView.Exists(path)) Cmd($"Go to {path}", "Go to", () => { var v = FolderTab(); v?.Navigate(path); v?.FocusList(); });
            else if (File.Exists(path)) Cmd($"Show {Path.GetFileName(path)}", "Go to", () => FolderTab()?.Navigate(Path.GetDirectoryName(path)!, select: path));
        }

        // navigation and view
        Cmd("Back", "Navigate", () => view?.GoBack(), null, view?.CanGoBack == true);
        Cmd("Forward", "Navigate", () => view?.GoForward(), null, view?.CanGoForward == true);
        Cmd("Up one level", "Navigate", () => view?.GoUp(), null, view?.CanGoUp == true);
        Cmd("Refresh", "View", RefreshActive, null);
        Cmd("New tab", "Tabs", OpenNewTab, null);
        Cmd("Reopen closed tab", "Tabs", ReopenTab, null, _closedTabs.Count > 0);
        Cmd(_active is { Pinned: true } ? "Unpin tab" : "Pin tab", "Tabs", () => { if (_active is { IsFolder: true } t) PinTab(t, !t.Pinned); }, null, _active is { IsFolder: true }, id: "Pin tab");
        Cmd("Move tab to new window", "Tabs", () => { if (_active != null) { var at = PointToScreen(new Point(140, 80)); MoveOut(_active, (int)at.X, (int)at.Y); } }, null, _active != null && CanMoveOut(_active));
        Cmd("Move tab left", "Tabs", () => { if (_active != null) MoveTab(_active, _tabs.IndexOf(_active) - 1); }, null, _tabs.Count > 1);
        Cmd("Move tab right", "Tabs", () => { if (_active != null) MoveTab(_active, _tabs.IndexOf(_active) + 1); }, null, _tabs.Count > 1);
        Cmd("Close tab", "Tabs", () => { if (_active != null) CloseTab(_active); }, null);
        Cmd(Settings.PreviewVisible ? "Hide preview pane" : "Show preview pane", "View", () => SetPreviewVisible(!Settings.PreviewVisible), null, id: "Show preview pane");
        Cmd(Settings.SidebarCollapsed ? "Expand sidebar" : "Collapse sidebar", "View", ToggleSidebar, id: "Collapse sidebar");
        Cmd(Settings.ShowHidden ? "Hide hidden files" : "Show hidden files", "View", ToggleHidden, null, id: "Show hidden files");
        foreach (var (name, size) in ViewChoices) Cmd($"{name} (this folder)", "View", () => SetView(size), null, available.View);
        Cmd("Reset this folder's view", "View", ResetFolderView, null, view != null && Settings.HasOwnView(ViewKey(view)));
        Cmd("Quick view", "View", () => ToggleQuickView(null), null, available.QuickView);
        Cmd(TwoSides ? "Show one folder" : "Two folders side by side", "View", ToggleSides, null, id: "Two folders side by side");
        Cmd("Go to the other side", "Navigate", SwitchSide, null, TwoSides);
        Cmd("Focus address bar", "Navigate", EditAddress, null);
        Cmd("Search this folder", "Search", () => { _search.Focus(); _search.SelectAll(); }, null);
        Cmd("Advanced search…", "Search", AdvancedSearch, null, canModify);
        foreach (var s in Settings.SavedSearches)
        {
            var saved = s;
            Cmd($"Run saved search: {s.Title}", "Search", () => { if (View is { CanModify: true } v) { v.StartSearch(saved, saved.Title); v.FocusList(); } }, null, canModify);
        }

        // files
        Cmd("New folder", "New", NewFolder, null, available.New);
        foreach (var t in _templates.Where(t => t.Enabled))
        {
            var template = t;
            Cmd($"New {t.Name}", "New", () => CreateFromTemplate(template), t.Extension, available.New);
        }
        Cmd("Manage New-menu templates…", "New", ManageTemplates);
        Cmd("Rename", "Edit", RenameSelection, null, available.Rename);
        Cmd("Batch rename…", "Edit", BatchRenameSelection, null, available.Delete);
        Cmd("Copy", "Edit", () => CopySelection(false), null, available.Copy);
        Cmd("Cut", "Edit", () => CopySelection(true), null, available.Cut);
        Cmd("Paste", "Edit", Paste, null, available.Paste);
        Cmd("Delete to Recycle Bin", "Edit", () => DeleteSelection(false), null, available.Delete);
        Cmd("Copy path", "Edit", () => SetClipboardText(string.Join(Environment.NewLine, sel.Select(s => s.FullPath))), null, sel.Count > 0);
        Cmd(_undo.CanUndo ? $"Undo: {_undo.NextDescription}" : "Undo", "Edit", Undo, null, _undo.CanUndo, id: "Undo");
        Cmd("Share on this network…", "Tools", () => ShareWith(sel.Select(s => s.FullPath)), null, sel.Count > 0);
        Cmd("Active shares…", "Tools", OpenShares);
        Cmd("Check for updates…", "Application", CheckForUpdates);
        Cmd("Tags…", "Edit", () => EditTags(sel.Select(s => s.FullPath).ToList()), null, sel.Count > 0);
        Cmd("Properties", "Edit", () => { if (view?.FocusedItem is { IsVirtual: false } f) Shell.Properties(f.FullPath, this); }, null, view?.FocusedItem != null);

        // tools
        Cmd("Find duplicate files…", "Tools", () => FindDuplicates(canModify ? new[] { view!.CurrentPath } : Array.Empty<string>()));
        Cmd("Folder sizes…", "Tools", () => FolderSizes(canModify ? view!.CurrentPath : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        Cmd("Compare folders…", "Tools", () => CompareFolders(canModify ? view!.CurrentPath : "", ""));
        Cmd("Compare files", "Tools", CompareSelection, null, available.Compare);
        Cmd("Checksums…", "Tools", () => Checksums(files), null, files.Count > 0);
        Cmd("Convert…", "Tools", () => Convert(files), null, files.Count > 0 && files.All(f => Core.Imaging.ImageService.CanDecode(f) || FileKinds.KindFor(f, false) is PreviewKind.Media or PreviewKind.NativeMedia));
        Cmd("PDF tools…", "Tools", () => OpenPdfTools(files[0]), null, files.Count == 1 && files[0].EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));
        Cmd("Merge PDFs…", "Tools", () => MergePdfs(files), null, files.Count > 1 && files.All(f => f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)));
        Cmd("Compress…", "Archive", () => CompressWithDialog(view!, sel), null, canModify && sel.Count > 0);
        Cmd("Extract to…", "Archive", () => ExtractWithDialog(files[0], null, null), null, files.Count == 1 && ArchiveFormats.IsArchive(files[0]));
        Cmd("Open terminal here", "Tools", () => OpenTerminal(TerminalShell.Default, view!.CurrentPath), null, canModify);
        Cmd("Open Command Prompt here", "Tools", () => OpenTerminal(TerminalShell.CommandPrompt, view!.CurrentPath), null, canModify && Terminal.CanOpen(TerminalShell.CommandPrompt, view!.CurrentPath));
        Cmd("Open PowerShell here", "Tools", () => OpenTerminal(TerminalShell.PowerShell, view!.CurrentPath), null, canModify);
        var ideFolder = sel.Count == 1 && sel[0].IsDirectory ? sel[0].FullPath : canModify ? view!.CurrentPath : null;
        if (ideFolder != null && GitBash.CanOpenIn(ideFolder))
            Cmd("Open Git Bash here", "Tools", () => OpenGitBash(ideFolder), null, true, Path.GetFileName(ideFolder.TrimEnd('\\')));
        if (ideFolder != null)
            foreach (var ide in IdeCatalog.MenuEntries(Settings.Ides))
            {
                var e = ide;
                Cmd("Open in " + e.Name, "IDE", () => OpenInIde(e, ideFolder), null, true, Path.GetFileName(ideFolder.TrimEnd('\\')));
            }
        Cmd("Open in File Explorer", "Tools", () => Shell.ShowInExplorer(view!.CurrentPath), null, canModify);
        Cmd("Settings…", ProductBranding.Name, OpenSettings);
        var actionItems = sel.Select(s => (s.FullPath, s.IsDirectory)).ToList();
        foreach (var act in Settings.CustomActions.Where(a => a.AppliesTo(actionItems)))
        {
            var a = act;
            Cmd(a.Name, "Action", () => RunCustomAction(a, actionItems.Select(i => i.FullPath).ToList()));
        }
        foreach (var clip in _clipHistory) { var e = clip; Cmd($"Copy again: {e.Title}", "Clipboard", () => RestoreClipboard(e), null, true, e.When.ToString("t")); }
        Cmd("Automation rules…", "Tools", OpenAutomation);
        Cmd("Download manager", "Tools", () => OpenDownloads());
        Cmd("Add this folder to Favourites", "Places", () => AddFavourite(view!.CurrentPath), null, canModify || view?.IsWeb == true);

        // places
        if (includePlaces)
        {
            foreach (var f in Settings.Favourites) Place(f, "Favourite");
            foreach (var r in Settings.RecentFolders.Where(Directory.Exists)) Place(r, "Recent");
            foreach (var (name, path) in new[]
                 {
                     ("Home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), ("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.Desktop)),
                     ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
                     ("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")),
                 })
                if (Directory.Exists(path)) Place(path, "Place", name);
            foreach (var d in DriveInfo.GetDrives()) Place(d.Name, "Drive", d.Name.TrimEnd('\\'));
        }
        return list.GroupBy(e => e.Category + "|" + e.Title).Select(g => g.First());

        void Place(string path, string category, string? title = null)
        {
            var name = title ?? FolderView.NameOf(path);
            list.Add(new PaletteEntry(name, category, () => { var v = FolderTab(); v?.Navigate(path); v?.FocusList(); }, null, path));
        }
    }
}
