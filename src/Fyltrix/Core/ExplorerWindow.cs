using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Fyltrix.Core;

/// <summary>With Fyltrix as the default file manager, Windows starts it for every double-click on a folder, also inside File Explorer, and
/// doesn't say where the click was. The user expects File Explorer to go on in its own window. So Fyltrix looks: when a File Explorer
/// window is in front and exactly this folder is selected in it, that window opens it. Uses the documented Shell.Application objects;
/// nothing is hooked or installed in File Explorer.</summary>
internal static class ExplorerWindow
{
    /// <summary>A tab of a File Explorer window: what is selected in it, and whether it is the one shown.</summary>
    internal sealed record Tab(nint Window, bool Shown, IReadOnlyList<string> Selected, Action<string> Go);

    /// <summary>File Explorer opens this folder itself: it was double-clicked there. False: it is Fyltrix's to open.</summary>
    internal static bool Keeps(string folder)
    {
        nint front = GetAncestor(GetForegroundWindow(), 2);
        var name = new StringBuilder(64);
        if (front == 0 || GetClassName(front, name, name.Capacity) == 0 || name.ToString() is not ("CabinetWClass" or "ExploreWClass")) return false; // the desktop is no such window
        // a File Explorer that doesn't answer must not keep the user waiting; what it says later is no longer followed
        using var given = new CancellationTokenSource();
        bool kept = false;
        var asking = new Thread(() =>
        {
            try { kept = Keeps(folder, front, Tabs(front), OpenAnother, given.Token); }
            catch (Exception ex) when (Expected(ex)) { Diagnostics.Log("File Explorer", ex); }
        }) { IsBackground = true, Name = "File Explorer" };
        asking.SetApartmentState(ApartmentState.STA);
        asking.Start();
        if (asking.Join(TimeSpan.FromSeconds(2))) return kept;
        given.Cancel();
        return false;
    }

    internal static bool Keeps(string folder, nint front, IEnumerable<Tab> tabs, Action<string> openAnother, CancellationToken given = default)
    {
        var from = tabs.Where(t => t.Window == front && t.Selected.Any(s => Same(s, folder))).OrderByDescending(t => t.Shown).FirstOrDefault();
        if (from is not { Shown: true } || given.IsCancellationRequested) return false;
        // Several folders opened together: each gets a window, as without Fyltrix. Going there would lose the selection the others need.
        if (from.Selected.Count > 1) openAnother(folder);
        else from.Go(folder);
        return true;
    }

    private static bool Same(string a, string b) => string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static void OpenAnother(string folder) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = false })?.Dispose();

    // ------------------------------------------------------------------ File Explorer's own objects

    private static List<Tab> Tabs(nint front)
    {
        var found = new List<Tab>();
        if (Type.GetTypeFromProgID("Shell.Application") is not { } type || Activator.CreateInstance(type) is not { } shell) return found;
        var windows = Call(shell, "Windows")!;
        int count = Convert.ToInt32(Get(windows, "Count"));
        for (int i = 0; i < count; i++)
        {
            try
            {
                if (Call(windows, "Item", i) is not { } tab || new nint(Convert.ToInt64(Get(tab, "HWND"))) != front) continue;
                if (Get(tab, "Document") is not { } view || Call(view, "SelectedItems") is not { } items) continue;
                var selected = new List<string>();
                for (int k = 0, all = Math.Min(Convert.ToInt32(Get(items, "Count")), 100); k < all; k++)
                    if (Call(items, "Item", k) is { } item) selected.Add(FolderOf(item));
                found.Add(new(front, IsShown(tab), selected, folder => Call(tab, "Navigate2", ListOf(folder))));
            }
            catch (Exception ex) when (Expected(ex)) { } // closed just now, or not a folder
        }
        return found;
    }

    /// <summary>The item's path; for a shortcut, the folder it leads to, because that is what Windows passes on.</summary>
    private static string FolderOf(object item)
    {
        var path = Get(item, "Path") as string ?? "";
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return path;
        try { return Get(item, "GetLink") is { } link && Get(link, "Path") is string { Length: > 0 } target ? target : path; }
        catch (Exception ex) when (Expected(ex)) { return path; }
    }

    /// <summary>The place as Windows' own item list: in a text, signs such as # and % would be taken for parts of a web address.</summary>
    private static object ListOf(string folder)
    {
        if (SHParseDisplayName(folder, 0, out nint list, 0, out _) != 0 || list == 0) return folder;
        try
        {
            var bytes = new byte[ILGetSize(list)];
            Marshal.Copy(list, bytes, 0, bytes.Length);
            return bytes;
        }
        finally { Marshal.FreeCoTaskMem(list); }
    }

    /// <summary>Windows 11 has several tabs in one window; only one is shown.</summary>
    private static bool IsShown(object tab)
    {
        if (tab is not IServiceProvider services) return true;
        var browser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
        var window = typeof(IOleWindow).GUID;
        if (services.QueryService(ref browser, ref window, out var at) != 0 || at is not IOleWindow shown) return true;
        return shown.GetWindow(out nint hwnd) != 0 || IsWindowVisible(hwnd);
    }

    private static object? Get(object o, string name) => o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null);
    private static object? Call(object o, string name, params object[] args) => o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, args);
    private static bool Expected(Exception ex) => ex is COMException or TargetInvocationException or MissingMemberException or InvalidCastException or InvalidComObjectException or InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException;

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider { [PreserveSig] int QueryService(ref Guid service, ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object? found); }
    [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IOleWindow { [PreserveSig] int GetWindow(out nint window); [PreserveSig] int ContextSensitiveHelp(bool enter); }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint which);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint window, StringBuilder name, int size);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string name, nint context, out nint list, uint ask, out uint attributes);
    [DllImport("shell32.dll")] private static extern int ILGetSize(nint list);
}
