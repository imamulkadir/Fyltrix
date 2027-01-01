using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The address bar: breadcrumbs (each part goes there, ▸ lists the folders inside it) and, on Ctrl+L, Alt+D,
/// F4 or a click on empty space, the full path to type. Navigation goes through the active tab's own Navigate, so
/// Back/Forward history works as for any other navigation.</summary>
public sealed partial class MainWindow
{
    private CancellationTokenSource? _crumbListing;

    internal BreadcrumbBar AddressCrumbs => _crumbs;
    internal TextBox AddressBox => _address;
    internal bool AddressEditing => Bar.AddressEditing;
    /// <summary>Tests: the modifier keys the window's shortcuts see (no input is sent to the desktop).</summary>
    internal static ModifierKeys? KeyModifiersForTest;
    /// <summary>Tests: replaces the subfolder listing behind a ▸ (path → folders).</summary>
    internal Func<string, CancellationToken, Task<List<FolderEntry>>>? ListFoldersForTest { get; set; }

    private UIElement BuildAddressBar(FolderBar bar, int side)
    {
        var host = new Grid { Margin = new Thickness(4, 6, 0, 6) };
        Sized(() => host.Height = Metrics.Now.FieldHeight);
        bar.Address.Background = Theme.Brush("Bg0");
        bar.Address.Padding = new Thickness(8, 0, 8, 0); // none above and below: in compact rows the text was cut off
        bar.Address.Visibility = Visibility.Hidden; // keeps the bar's height; the breadcrumbs are shown over it
        System.Windows.Automation.AutomationProperties.SetName(bar.Address, "Address");
        bar.Address.KeyDown += OnAddressKey;
        bar.Address.GotKeyboardFocus += (_, _) =>
        {
            if (bar.AddressMenu != null) return; // back from its own menu: the selection and the caret stay
            bar.Address.Dispatcher.BeginInvoke(new Action(bar.Address.SelectAll), System.Windows.Threading.DispatcherPriority.Input);
        };
        // Focus moved elsewhere in Fyltrix: the edit is abandoned (never navigated). Switching to another window keeps it.
        bar.Address.LostKeyboardFocus += (_, e) =>
        {
            if (TextMenu.Of(bar.Address, e.NewFocus) is { } menu)
            {
                // its own Cut/Copy/Paste menu is still editing; ending here hid the box and left the menu nothing to work on
                bar.AddressMenu = menu;
                TextMenu.AfterClosing(menu, () =>
                {
                    if (bar.AddressMenu != menu) return; // a second right-click has opened the next one
                    bar.AddressMenu = null;
                    if (!bar.Address.IsKeyboardFocusWithin && Keyboard.FocusedElement != null) EndAddressEdit(bar);
                });
                return;
            }
            if (e.NewFocus != null && !bar.Address.IsKeyboardFocusWithin) EndAddressEdit(bar);
            // a web page or PDF in the preview takes the keyboard without WPF knowing: then nothing has it, and this window is still in front
            else if (e.NewFocus == null) Dispatcher.BeginInvoke(() => { if (Keyboard.FocusedElement == null && IsInFront()) EndAddressEdit(bar); }, System.Windows.Threading.DispatcherPriority.Input);
        };
        bar.Crumbs.NavigateRequested += path =>
        {
            FocusSide(side);
            if (ViewOf(bar) is not { } view) return;
            view.Navigate(path);
            view.FocusList();
        };
        ShowsKeys(() => System.Windows.Automation.AutomationProperties.SetHelpText(bar.Crumbs, "Each part of the path goes to that folder." + (Keys("Focus address bar") is { } keys ? $" {keys} types a path." : "")));
        bar.Crumbs.EditRequested += () => { FocusSide(side); EditAddress(); };
        bar.Crumbs.FillMenu = FillCrumbMenu;
        host.Children.Add(bar.Address);
        host.Children.Add(bar.Crumbs);
        return host;
    }

    private static string AddressText(FolderView view) =>
        view.IsSearchResults ? $"Search results in {view.CurrentPath}" : view.CurrentPath == FolderView.ThisPC ? "This PC" : view.CurrentPath;

    /// <summary>Ctrl+L, Alt+D, F4, or a click on empty space: the full path, selected, ready to replace.</summary>
    internal void EditAddress()
    {
        if (View == null) return;
        Bar.AddressEditing = true;
        Bar.AddressEditView = View;
        _address.Text = View.IsSearchResults || View.CurrentPath == FolderView.ThisPC ? AddressText(View) : View.CurrentPath;
        _crumbs.Visibility = Visibility.Collapsed;
        _address.Visibility = Visibility.Visible;
        _address.Focus();
        _address.SelectAll();
    }

    private bool IsInFront() => InFrontForTest ?? (IsActive && GetForegroundWindow() == new System.Windows.Interop.WindowInteropHelper(this).Handle);
    internal static bool? InFrontForTest;
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetForegroundWindow();

    /// <summary>A click outside the address or the search box takes the keyboard from it. Toolbar, sidebar and preview don't take it
    /// themselves, so the box would go on as if nothing had happened. A search stays as it is typed.</summary>
    /// <param name="clicked">What was clicked; null for the title row.</param>
    internal void LeaveTextBoxes(object? clicked)
    {
        bool Inside(FrameworkElement box) => clicked is DependencyObject d && (ReferenceEquals(d, box) || d is System.Windows.Media.Visual v && box.IsAncestorOf(v));
        bool left = false;
        foreach (var (bar, _) in ShownBars.ToList())
        {
            if (bar.AddressEditing && !Inside(bar.Address)) { left |= bar.Address.IsKeyboardFocusWithin; EndAddressEdit(bar); }
            if (bar.Search.IsKeyboardFocusWithin && !Inside(bar.SearchBox)) left = true;
        }
        if (!left) return;
        // what was clicked may take the keyboard itself; otherwise the files get it, as after Esc
        Dispatcher.BeginInvoke(() =>
        {
            if (Keyboard.FocusedElement is not (null or MainWindow) && !ShownBars.Any(b => b.Bar.Search.IsKeyboardFocusWithin && !Inside(b.Bar.SearchBox))) return;
            if (View is { } view) view.FocusList(); else Keyboard.ClearFocus();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Back to breadcrumbs, showing where the active tab is (an unconfirmed edit is dropped).</summary>
    private void EndAddressEdit() => EndAddressEdit(Bar);

    private void EndAddressEdit(FolderBar bar)
    {
        if (!bar.AddressEditing) return;
        bar.AddressEditing = false;
        bar.AddressEditView = null;
        bar.Address.Visibility = Visibility.Hidden;
        bar.Crumbs.Visibility = Visibility.Visible;
        if (bar == Bar) UpdateAddress();
        else if (ViewOf(bar) is { } view) RefreshCrumbs(bar, view);
    }

    /// <summary>Rebuilds the breadcrumbs when the location (or a drive's name) changed.</summary>
    private void RefreshCrumbs()
    {
        foreach (var (bar, view) in ShownBars) RefreshCrumbs(bar, view);
    }

    private void RefreshCrumbs(FolderBar bar, FolderView view)
    {
        var crumbs = CrumbsFor(view.CurrentPath, DriveName, view.ArchiveFile);
        string key = string.Join("|", crumbs.Select(c => c.Name + ">" + c.Path + (c.CanList ? "+" : ""))) + "|" + view.IsSearchResults + "|" + view.SearchQuery;
        if (key == bar.CrumbKey) return;
        bar.CrumbKey = key;
        bar.Crumbs.Show(crumbs, view.IsSearchResults ? $"Search results for '{view.SearchQuery}'" : null);
    }

    /// <summary>The name This PC shows for a drive ("Local Disk (C:)", "Data (D:)"), from the list the sidebar already has.</summary>
    private string? DriveName(string root) =>
        _driveCache?.FirstOrDefault(d => AppSettings.SameFolder(d.FullPath, root))?.Name;

    /// <summary>The parts of <paramref name="path"/>, root first: This PC, the drive, then each folder; a network path
    /// starts at its share (\\server\share). Inside an archive, the parts within it have no ▸ (they aren't folders on disk).
    /// No disk access.</summary>
    internal static List<Crumb> CrumbsFor(string path, Func<string, string?> driveName, string? archiveFile = null)
    {
        var list = new List<Crumb>();
        if (path == FolderView.ThisPC) { list.Add(new("This PC", FolderView.ThisPC, true)); return list; }
        if (Core.Web.WebFolder.Is(path)) return Core.Web.WebFolder.Parts(path).ConvertAll(p => new Crumb(p.Name, p.Path, true));
        string root;
        try { root = Path.GetPathRoot(path) ?? ""; } catch (ArgumentException) { root = ""; }
        if (root.Length == 0) { list.Add(new(path, path, false)); return list; }
        bool unc = root.StartsWith(@"\\", StringComparison.Ordinal);
        string rootPath = unc ? root.TrimEnd('\\') : root.EndsWith('\\') ? root : root + "\\";
        if (!unc) list.Add(new("This PC", FolderView.ThisPC, true));
        list.Add(new(unc ? rootPath : driveName(rootPath) ?? rootPath.TrimEnd('\\'), rootPath, true));
        string current = rootPath;
        foreach (var part in path.Substring(root.Length).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries))
        {
            current = current.EndsWith('\\') ? current + part : current + "\\" + part;
            bool insideArchive = archiveFile != null && current.Length > archiveFile.Length
                && current.StartsWith(archiveFile, StringComparison.OrdinalIgnoreCase);
            bool isArchive = archiveFile != null && string.Equals(current, archiveFile, StringComparison.OrdinalIgnoreCase);
            list.Add(new(part, current, !insideArchive && !isArchive));
        }
        return list;
    }

    /// <summary>The ▸ menu: This PC lists the drives; a folder lists its immediate subfolders, read in the background
    /// (one level only, inaccessible ones skipped, hidden ones only when shown), cancelled when the menu closes.</summary>
    private void FillCrumbMenu(Crumb crumb, ContextMenu menu, string? next)
    {
        bool Current(string p) => next != null && AppSettings.SameFolder(p, next);
        if (crumb.Path == FolderView.ThisPC)
        {
            var drives = (_driveCache ?? []).Select(d => new FolderEntry(d.Name, d.FullPath, Current(d.FullPath))).ToList();
            BreadcrumbBar.SetEntries(menu, drives.Count > 0 ? drives : [new FolderEntry("No drives", null)]);
            return;
        }
        BreadcrumbBar.SetEntries(menu, [new FolderEntry("Loading…", null)]);
        _crumbListing?.Cancel();
        var cts = new CancellationTokenSource();
        _crumbListing = cts;
        menu.Closed += (_, _) => cts.Cancel();
        bool showHidden = Settings.ShowHidden;
        _ = Fill();
        async Task Fill()
        {
            List<FolderEntry> folders;
            try { folders = await (ListFoldersForTest ?? ((p, t) => ListFolders(p, showHidden, t)))(crumb.Path, cts.Token); }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
            {
                if (!cts.IsCancellationRequested) BreadcrumbBar.SetEntries(menu, [new FolderEntry("Can't open this folder", null)]);
                return;
            }
            if (cts.IsCancellationRequested) return; // closed, or another ▸ opened meanwhile
            BreadcrumbBar.SetEntries(menu, folders.Count > 0
                ? folders.Select(f => f with { Current = Current(f.Path!) }).ToList()
                : [new FolderEntry("No folders", null)]);
        }
    }

    internal static Task<List<FolderEntry>> ListFolders(string path, bool showHidden, CancellationToken token) => Task.Run(() =>
    {
        if (Core.Web.WebFolder.Is(path))
            return Core.Web.WebFolder.List(path, token).Where(e => e.IsDirectory).Select(e => new FolderEntry(e.Name, e.Url)).OrderBy(e => e.Name, Comparer<string>.Create(Native.StrCmpLogicalW)).ToList();
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true, RecurseSubdirectories = false,
            AttributesToSkip = showHidden ? 0 : FileAttributes.Hidden | FileAttributes.System,
        };
        var list = new List<FolderEntry>();
        foreach (var dir in new DirectoryInfo(path).EnumerateDirectories("*", options))
        {
            token.ThrowIfCancellationRequested();
            list.Add(new FolderEntry(dir.Name, dir.FullName));
        }
        list.Sort((a, b) => Native.StrCmpLogicalW(a.Name, b.Name)); // as File Explorer orders names
        return list;
    }, token);
}
