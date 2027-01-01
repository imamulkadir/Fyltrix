using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Fyltrix.Core;

/// <summary>"Show in folder" of other programs: Windows opens the folder with the default file manager, tells it only the folder, and then waits
/// up to twenty seconds for a window that shows it, to hand over the files to select. This is that window for Windows: for a short time it
/// is listed among the folder windows (IShellWindows, documented) and passes the files on. It has a thread of its own, so a File Explorer
/// that doesn't answer holds up nothing.</summary>
internal sealed class ShownFolder : IDisposable
{
    /// <summary>As long as Windows waits. And after the files have come, a moment for further ones of the same request.</summary>
    internal static TimeSpan Stay = TimeSpan.FromSeconds(20), AfterFiles = TimeSpan.FromMilliseconds(700); // tests shorten it
    /// <summary>Tests: after the window has been announced and before it is listed.</summary>
    internal static Action? AnnouncedForTest;
    private readonly Dispatcher _own;
    private readonly string _folder;
    private readonly Action<IReadOnlyList<string>> _select;
    private readonly List<string> _files = new();
    private readonly DispatcherTimer _end;
    private IShellWindows? _windows;
    private readonly List<int> _listed = new();
    /// <summary>Windows knows the window now.</summary>
    internal Task<bool> Listed => _isListed.Task;
    private readonly TaskCompletionSource<bool> _isListed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <param name="select">Called with all files of the request so far, on a thread of this class.</param>
    internal ShownFolder(string folder, nint window, Action<IReadOnlyList<string>> select)
    {
        (_folder, _select) = (folder, select);
        using var ready = new ManualResetEventSlim();
        Dispatcher? own = null; DispatcherTimer? end = null;
        var thread = new Thread(() =>
        {
            own = Dispatcher.CurrentDispatcher;
            end = new DispatcherTimer(DispatcherPriority.Normal, own) { Interval = Stay };
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "Show in folder" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        (_own, _end) = (own!, end!);
        _end.Tick += (_, _) => Leave();
        _own.BeginInvoke(() => Enter(window));
    }

    public void Dispose() => _own.BeginInvoke(Leave);

    private void Enter(nint window)
    {
        try
        {
            var names = NamesOf(_folder);
            if (names.Count == 0) { Leave(); return; }
            object none = null!;
            _windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), throwOnError: true)!)!;
            // Announced with its place first, under every name: only then does a request that is already waiting notice the window. Windows
            // matches the two by the thread the window belongs to.
            var announced = new Dictionary<int, byte[]>();
            foreach (var name in names)
            {
                object place = name;
                Marshal.ThrowExceptionForHR(_windows.RegisterPending(GetWindowThreadProcessId(window, 0), ref place, ref none, Browser, out int pending));
                _listed.Add(pending);
                announced[pending] = name;
            }
            if (AnnouncedForTest is { } test) { test(); }
            while (announced.Count > 0)
            {
                Marshal.ThrowExceptionForHR(_windows.Register(new FolderWindow(window, OnSelect), (int)window, Browser, out int listed));
                // normally it takes the place of one that was announced; which one is up to Windows
                if (!announced.Remove(listed, out var name))
                {
                    _listed.Add(listed);
                    (int left, name) = announced.First();
                    announced.Remove(left);
                    _windows.Revoke(left); // left alone, later requests would wait for it
                    _listed.Remove(left);
                }
                object place = name;
                Marshal.ThrowExceptionForHR(_windows.OnNavigate(listed, ref place));
                Marshal.ThrowExceptionForHR(_windows.OnActivated(listed, true));
            }
            _end.Start();
            _isListed.TrySetResult(true);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or UnauthorizedAccessException or TypeLoadException) { Diagnostics.Log("Show in folder", ex); Leave(); } // the folder is open all the same
    }

    private void Leave()
    {
        _end.Stop();
        _isListed.TrySetResult(false);
        if (_windows is { } windows)
        {
            _windows = null;
            try { foreach (int one in _listed) windows.Revoke(one); }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException) { } // File Explorer was restarted
            Marshal.FinalReleaseComObject(windows);
        }
        _own.BeginInvokeShutdown(DispatcherPriority.Background);
    }

    private void OnSelect(nint item, uint how)
    {
        const uint select = 1, deselectOthers = 4;
        if ((how & deselectOthers) != 0) _files.Clear();
        if ((how & select) != 0 && item != 0 && PathOf(item) is { } path) _files.Add(path);
        if (_files.Count == 0) return;
        _select(_files.ToArray());
        _end.Interval = AfterFiles; _end.Stop(); _end.Start();
    }

    /// <summary>The item is named relative to the folder.</summary>
    private string? PathOf(nint item)
    {
        if (SHParseDisplayName(_folder, 0, out nint folder, 0, out _) != 0) return null;
        nint whole = ILCombine(folder, item);
        Marshal.FreeCoTaskMem(folder);
        if (whole == 0) return null;
        try { return SHGetNameFromIDList(whole, unchecked((int)0x80058000) /* SIGDN_FILESYSPATH */, out var path) == 0 ? path : null; }
        finally { Marshal.FreeCoTaskMem(whole); }
    }

    /// <summary>Windows has several names for one folder, and doesn't see that they mean the same: below the user's own folder it makes a
    /// difference whether a program starts from the path as it is shown, from the path on the disk, or asks for "the Downloads folder". Each
    /// program has its way, so the window is listed under all of them.</summary>
    internal static List<byte[]> NamesOf(string folder)
    {
        var names = new List<byte[]>();
        void Add(nint list)
        {
            if (list == 0) return;
            try { var name = BytesOf(list); if (!names.Any(n => n.AsSpan().SequenceEqual(name))) names.Add(name); }
            finally { Marshal.FreeCoTaskMem(list); }
        }
        if (SHParseDisplayName(folder, 0, out nint shown, 0, out _) == 0) Add(shown);
        Add(ILCreateFromPathW(folder));
        Add(SHSimpleIDListFromPath(folder));
        foreach (var known in Known)
            if (SHGetKnownFolderPath(known, 0x4000 /* KF_FLAG_DONT_VERIFY */, 0, out var path) == 0 && string.Equals(path.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                && SHGetKnownFolderIDList(known, 0, 0, out nint list) == 0) Add(list);
        return names;
    }

    private static readonly Guid[] Known =
    [
        new("374DE290-123F-4565-9164-39C4925E467B") /* Downloads */, new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641") /* Desktop */, new("FDD39AD0-238F-46AF-ADB4-6C85480369C7") /* Documents */,
        new("33E28130-4E1E-4676-835A-98395C3BC3BB") /* Pictures */, new("4BD8D571-6D19-48D3-BE97-422220080E43") /* Music */, new("18989B1D-99B5-455B-841C-AB7C74E4DDFC") /* Videos */, new("5E6C858F-0E22-4760-9AFE-EA3317B67173") /* the user's own */,
    ];

    /// <summary>Tests: the window Windows would hand the files of this folder to; 0 if none.</summary>
    internal static nint WindowFor(string folder) => NamesOf(folder) is [var first, ..] ? WindowFor(first) : 0;
    internal static nint WindowFor(byte[] name)
    {
        object place = name, none = null!;
        var windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), throwOnError: true)!)!;
        return windows.FindWindowSW(ref place, ref none, Browser, out int handle, 1, out var window) == 0 && window != null ? handle : 0;
    }

    private static byte[] BytesOf(nint list) { var bytes = new byte[ILGetSize(list)]; Marshal.Copy(list, bytes, 0, bytes.Length); return bytes; }

    private const int Browser = 1; // SWC_BROWSER: the kind this request looks for
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string name, nint context, out nint list, uint ask, out uint attributes);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHGetNameFromIDList(nint list, int form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern nint ILCreateFromPathW(string path);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "#162")] private static extern nint SHSimpleIDListFromPath(string path);
    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderIDList(in Guid id, uint flags, nint token, out nint list);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, [MarshalAs(UnmanagedType.LPWStr)] out string path);
    [DllImport("shell32.dll")] private static extern int ILGetSize(nint list);
    [DllImport("shell32.dll")] private static extern nint ILCombine(nint folder, nint item);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(nint window, nint process);

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface IShellWindows
    {
        [PreserveSig] int get_Count(out int count);
        [PreserveSig] int Item(object index, [MarshalAs(UnmanagedType.IDispatch)] out object? window);
        [PreserveSig] int _NewEnum([MarshalAs(UnmanagedType.IUnknown)] out object? all);
        [PreserveSig] int Register([MarshalAs(UnmanagedType.IDispatch)] object window, int handle, int kind, out int cookie);
        [PreserveSig] int RegisterPending(int thread, ref object place, ref object root, int kind, out int cookie);
        [PreserveSig] int Revoke(int cookie);
        [PreserveSig] int OnNavigate(int cookie, ref object place);
        [PreserveSig] int OnActivated(int cookie, [MarshalAs(UnmanagedType.VariantBool)] bool active);
        [PreserveSig] int FindWindowSW(ref object place, ref object root, int kind, out int handle, int options, [MarshalAs(UnmanagedType.IDispatch)] out object? window);
    }
}

/// <summary>What Windows wants to see of a folder window: a window handle, and a list in which an item can be selected. Everything else of these
/// large interfaces isn't there. They have to be public and complete, or Windows can't call them from another program.</summary>
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch), System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public sealed class FolderWindow : StandardOleMarshalObject, IServiceProviderOfWindow, IShellView, IWebBrowser2, ICustomQueryInterface
{
    private const int NotThere = unchecked((int)0x80004001);
    private readonly nint window;
    private readonly Action<nint, uint> selected;
    internal FolderWindow(nint window, Action<nint, uint> selected) => (this.window, this.selected) = (window, selected);

    /// <summary>The two older forms of IWebBrowser2 begin with the same methods.</summary>
    CustomQueryInterfaceResult ICustomQueryInterface.GetInterface(ref Guid wanted, out nint found)
    {
        found = 0;
        if (wanted != new Guid("0002DF05-0000-0000-C000-000000000046") && wanted != new Guid("EAB22AC1-30C1-11CF-A7EB-0000C05BAE0B")) return CustomQueryInterfaceResult.NotHandled;
        return As(typeof(IWebBrowser2).GUID, out found) == 0 ? CustomQueryInterfaceResult.Handled : CustomQueryInterfaceResult.Failed;
    }

    private int As(Guid wanted, out nint found)
    {
        nint me = Marshal.GetIUnknownForObject(this);
        try { return Marshal.QueryInterface(me, in wanted, out found); }
        finally { Marshal.Release(me); }
    }

    int IServiceProviderOfWindow.QueryService(ref Guid service, ref Guid wanted, out nint found) => As(wanted, out found);

    int IShellView.GetWindow(out nint a) { a = window; return 0; }
    int IShellView.ContextSensitiveHelp(bool a) => NotThere;
    int IShellView.TranslateAccelerator(nint a) => NotThere;
    int IShellView.EnableModeless(bool a) => NotThere;
    int IShellView.UIActivate(uint a) => 0;
    int IShellView.Refresh() => 0;
    int IShellView.CreateViewWindow(nint a, nint b, nint c, nint d, out nint e) { e = 0; return NotThere; }
    int IShellView.DestroyViewWindow() => NotThere;
    int IShellView.GetCurrentInfo(nint a) => NotThere;
    int IShellView.AddPropertySheetPages(uint a, nint b, nint c) => NotThere;
    int IShellView.SaveViewState() => NotThere;
    int IShellView.SelectItem(nint item, uint how) { selected(item, how); return 0; }
    int IShellView.GetItemObject(uint a, ref Guid b, out nint c) { c = 0; return NotThere; }

    int IWebBrowser2.GoBack() => NotThere;
    int IWebBrowser2.GoForward() => NotThere;
    int IWebBrowser2.GoHome() => NotThere;
    int IWebBrowser2.GoSearch() => NotThere;
    int IWebBrowser2.Navigate(nint a, nint b, nint c, nint d, nint e) => NotThere;
    int IWebBrowser2.Refresh() => NotThere;
    int IWebBrowser2.Refresh2(nint a) => NotThere;
    int IWebBrowser2.Stop() => NotThere;
    int IWebBrowser2.get_Application(nint r) => NotThere;
    int IWebBrowser2.get_Parent(nint r) => NotThere;
    int IWebBrowser2.get_Container(nint r) => NotThere;
    int IWebBrowser2.get_Document(nint r) { Marshal.WriteIntPtr(r, Marshal.GetIDispatchForObject(this)); return 0; }
    int IWebBrowser2.get_TopLevelContainer(nint r) => NotThere;
    int IWebBrowser2.get_Type(nint r) => NotThere;
    int IWebBrowser2.get_Left(nint r) => NotThere;
    int IWebBrowser2.put_Left(int v) => NotThere;
    int IWebBrowser2.get_Top(nint r) => NotThere;
    int IWebBrowser2.put_Top(int v) => NotThere;
    int IWebBrowser2.get_Width(nint r) => NotThere;
    int IWebBrowser2.put_Width(int v) => NotThere;
    int IWebBrowser2.get_Height(nint r) => NotThere;
    int IWebBrowser2.put_Height(int v) => NotThere;
    int IWebBrowser2.get_LocationName(nint r) => NotThere;
    int IWebBrowser2.get_LocationURL(nint r) => NotThere;
    int IWebBrowser2.get_Busy(nint r) => NotThere;
    int IWebBrowser2.Quit() => NotThere;
    int IWebBrowser2.ClientToWindow(nint a, nint b) => NotThere;
    int IWebBrowser2.PutProperty(nint a, nint b, nint c, nint d) => NotThere;
    int IWebBrowser2.GetProperty(nint a, nint r) => NotThere;
    int IWebBrowser2.get_Name(nint r) => NotThere;
    int IWebBrowser2.get_HWND(nint r) { Marshal.WriteIntPtr(r, window); return 0; }
    int IWebBrowser2.get_FullName(nint r) => NotThere;
    int IWebBrowser2.get_Path(nint r) => NotThere;
    int IWebBrowser2.get_Visible(nint r) => NotThere;
    int IWebBrowser2.put_Visible(short v) => NotThere;
    int IWebBrowser2.get_StatusBar(nint r) => NotThere;
    int IWebBrowser2.put_StatusBar(short v) => NotThere;
    int IWebBrowser2.get_StatusText(nint r) => NotThere;
    int IWebBrowser2.put_StatusText(nint v) => NotThere;
    int IWebBrowser2.get_ToolBar(nint r) => NotThere;
    int IWebBrowser2.put_ToolBar(int v) => NotThere;
    int IWebBrowser2.get_MenuBar(nint r) => NotThere;
    int IWebBrowser2.put_MenuBar(short v) => NotThere;
    int IWebBrowser2.get_FullScreen(nint r) => NotThere;
    int IWebBrowser2.put_FullScreen(short v) => NotThere;
    int IWebBrowser2.Navigate2(nint a, nint b, nint c, nint d, nint e) => NotThere;
    int IWebBrowser2.QueryStatusWB(int a, nint b) => NotThere;
    int IWebBrowser2.ExecWB(int a, int b, nint c, nint d) => NotThere;
    int IWebBrowser2.ShowBrowserBar(nint a, nint b, nint c) => NotThere;
    int IWebBrowser2.get_ReadyState(nint r) => NotThere;
    int IWebBrowser2.get_Offline(nint r) => NotThere;
    int IWebBrowser2.put_Offline(short v) => NotThere;
    int IWebBrowser2.get_Silent(nint r) => NotThere;
    int IWebBrowser2.put_Silent(short v) => NotThere;
    int IWebBrowser2.get_RegisterAsBrowser(nint r) => NotThere;
    int IWebBrowser2.put_RegisterAsBrowser(short v) => NotThere;
    int IWebBrowser2.get_RegisterAsDropTarget(nint r) => NotThere;
    int IWebBrowser2.put_RegisterAsDropTarget(short v) => NotThere;
    int IWebBrowser2.get_TheaterMode(nint r) => NotThere;
    int IWebBrowser2.put_TheaterMode(short v) => NotThere;
    int IWebBrowser2.get_AddressBar(nint r) => NotThere;
    int IWebBrowser2.put_AddressBar(short v) => NotThere;
    int IWebBrowser2.get_Resizable(nint r) => NotThere;
    int IWebBrowser2.put_Resizable(short v) => NotThere;
}

[ComImport, ComVisible(true), Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IServiceProviderOfWindow { [PreserveSig] int QueryService(ref Guid service, ref Guid wanted, out nint found); }

[ComImport, ComVisible(true), Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IShellView
{
    [PreserveSig] int GetWindow(out nint a);
    [PreserveSig] int ContextSensitiveHelp(bool a);
    [PreserveSig] int TranslateAccelerator(nint a);
    [PreserveSig] int EnableModeless(bool a);
    [PreserveSig] int UIActivate(uint a);
    [PreserveSig] int Refresh();
    [PreserveSig] int CreateViewWindow(nint a, nint b, nint c, nint d, out nint e);
    [PreserveSig] int DestroyViewWindow();
    [PreserveSig] int GetCurrentInfo(nint a);
    [PreserveSig] int AddPropertySheetPages(uint a, nint b, nint c);
    [PreserveSig] int SaveViewState();
    [PreserveSig] int SelectItem(nint item, uint how);
    [PreserveSig] int GetItemObject(uint a, ref Guid b, out nint c);
}

[ComImport, ComVisible(true), Guid("D30C1661-CDAF-11D0-8A3E-00C04FC9E26E"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface IWebBrowser2
{
    [PreserveSig, DispId(100)] int GoBack();
    [PreserveSig, DispId(101)] int GoForward();
    [PreserveSig, DispId(102)] int GoHome();
    [PreserveSig, DispId(103)] int GoSearch();
    [PreserveSig, DispId(104)] int Navigate(nint a, nint b, nint c, nint d, nint e);
    [PreserveSig, DispId(-550)] int Refresh();
    [PreserveSig, DispId(105)] int Refresh2(nint a);
    [PreserveSig, DispId(106)] int Stop();
    [PreserveSig, DispId(200)] int get_Application(nint r);
    [PreserveSig, DispId(201)] int get_Parent(nint r);
    [PreserveSig, DispId(202)] int get_Container(nint r);
    [PreserveSig, DispId(203)] int get_Document(nint r);
    [PreserveSig, DispId(204)] int get_TopLevelContainer(nint r);
    [PreserveSig, DispId(205)] int get_Type(nint r);
    [PreserveSig, DispId(206)] int get_Left(nint r);
    [PreserveSig, DispId(206)] int put_Left(int v);
    [PreserveSig, DispId(207)] int get_Top(nint r);
    [PreserveSig, DispId(207)] int put_Top(int v);
    [PreserveSig, DispId(208)] int get_Width(nint r);
    [PreserveSig, DispId(208)] int put_Width(int v);
    [PreserveSig, DispId(209)] int get_Height(nint r);
    [PreserveSig, DispId(209)] int put_Height(int v);
    [PreserveSig, DispId(210)] int get_LocationName(nint r);
    [PreserveSig, DispId(211)] int get_LocationURL(nint r);
    [PreserveSig, DispId(212)] int get_Busy(nint r);
    [PreserveSig, DispId(300)] int Quit();
    [PreserveSig, DispId(301)] int ClientToWindow(nint a, nint b);
    [PreserveSig, DispId(302)] int PutProperty(nint a, nint b, nint c, nint d);
    [PreserveSig, DispId(303)] int GetProperty(nint a, nint r);
    [PreserveSig, DispId(0)] int get_Name(nint r);
    [PreserveSig, DispId(-515)] int get_HWND(nint r);
    [PreserveSig, DispId(400)] int get_FullName(nint r);
    [PreserveSig, DispId(401)] int get_Path(nint r);
    [PreserveSig, DispId(402)] int get_Visible(nint r);
    [PreserveSig, DispId(402)] int put_Visible(short v);
    [PreserveSig, DispId(403)] int get_StatusBar(nint r);
    [PreserveSig, DispId(403)] int put_StatusBar(short v);
    [PreserveSig, DispId(404)] int get_StatusText(nint r);
    [PreserveSig, DispId(404)] int put_StatusText(nint v);
    [PreserveSig, DispId(405)] int get_ToolBar(nint r);
    [PreserveSig, DispId(405)] int put_ToolBar(int v);
    [PreserveSig, DispId(406)] int get_MenuBar(nint r);
    [PreserveSig, DispId(406)] int put_MenuBar(short v);
    [PreserveSig, DispId(407)] int get_FullScreen(nint r);
    [PreserveSig, DispId(407)] int put_FullScreen(short v);
    [PreserveSig, DispId(500)] int Navigate2(nint a, nint b, nint c, nint d, nint e);
    [PreserveSig, DispId(501)] int QueryStatusWB(int a, nint b);
    [PreserveSig, DispId(502)] int ExecWB(int a, int b, nint c, nint d);
    [PreserveSig, DispId(503)] int ShowBrowserBar(nint a, nint b, nint c);
    [PreserveSig, DispId(-525)] int get_ReadyState(nint r);
    [PreserveSig, DispId(550)] int get_Offline(nint r);
    [PreserveSig, DispId(550)] int put_Offline(short v);
    [PreserveSig, DispId(551)] int get_Silent(nint r);
    [PreserveSig, DispId(551)] int put_Silent(short v);
    [PreserveSig, DispId(552)] int get_RegisterAsBrowser(nint r);
    [PreserveSig, DispId(552)] int put_RegisterAsBrowser(short v);
    [PreserveSig, DispId(553)] int get_RegisterAsDropTarget(nint r);
    [PreserveSig, DispId(553)] int put_RegisterAsDropTarget(short v);
    [PreserveSig, DispId(554)] int get_TheaterMode(nint r);
    [PreserveSig, DispId(554)] int put_TheaterMode(short v);
    [PreserveSig, DispId(555)] int get_AddressBar(nint r);
    [PreserveSig, DispId(555)] int put_AddressBar(short v);
    [PreserveSig, DispId(556)] int get_Resizable(nint r);
    [PreserveSig, DispId(556)] int put_Resizable(short v);
}
