using System.IO;
using System.Runtime.InteropServices;
using Fyltrix.Core;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>The logo of Fyltrix's own shortcuts. Everything is in a temporary folder: the user's shortcuts and pins are not touched.</summary>
[Collection("UI")]
public class ShortcutLogoTests
{
    private const string Id = "Fyltrix.Desktop";

    /// <summary>A shortcut with everything set that must survive.</summary>
    private static string Link(string path, string target, string icon = "", int index = 0, string arguments = "")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link = shell.CreateShortcut(path);
        link.TargetPath = target; link.Arguments = arguments; link.WorkingDirectory = Path.GetDirectoryName(target); link.Description = "My note"; link.Hotkey = "CTRL+ALT+F9"; link.WindowStyle = 3;
        if (icon.Length > 0) link.IconLocation = icon + "," + index;
        link.Save();
        AppId(path, Id);
        return path;
    }

    private static (string, string, int) Rest(string path)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic link = shell.CreateShortcut(path);
        return ((string)link.Description, (string)link.Hotkey, (int)link.WindowStyle);
    }

    [Fact]
    public void Shortcuts_and_pins_of_this_copy_get_the_logo_file_and_keep_everything_else()
    {
        using var t = new TempDir();
        var launcher = t.File("Programs/Fyltrix/Fyltrix.exe"); var app = t.File("Programs/Fyltrix/app-0.1.14/Fyltrix.exe"); var root = t["Programs/Fyltrix"];
        Sta.Run(() =>
        {
            var logo = ShortcutLogo.EnsureFile(t["Local/Logo"], AppIcon.Bytes()!)!;
            var start = Link(t["Start/Fyltrix.lnk"], launcher);
            var desktop = Link(t["Desktop/Fyltrix.lnk"], launcher, t["Programs/Fyltrix/app-0.1.15/Fyltrix.exe"]); // as Setup makes it
            var pin = Link(t["Pins/Fyltrix.lnk"], launcher, launcher, arguments: "\"C:\\My folder\"");
            var oldPin = Link(t["Pins/Fyltrix (2).lnk"], app);
            var earlier = Link(t["Pins/earlier logo.lnk"], launcher, t["Local/Logo/Fyltrix-0123456789ab.ico"]);
            var links = new[] { start, desktop, pin, oldPin, earlier };
            var before = links.Select(l => (ShortcutLogo.Read(l), Rest(l))).ToList();

            var folders = new[] { t["Start"], t["Desktop"], t["Pins"], t["not there"] };
            // a version something still points to isn't removed (OldVersions): by its icon, by its target, not by a similar name
            Assert.Equal(new[] { true, true, false, false }, new[] { "app-0.1.15", "app-0.1.14", "app-0.1.1", "app-0.1.16" }.Select(v => ShortcutLogo.PointsInto(folders, Path.Combine(root, v))));
            Assert.Equal(links.Order(), ShortcutLogo.Update(folders, root, logo).Order());
            foreach (var (link, (was, rest)) in links.Zip(before))
            {
                Assert.Equal(was with { Icon = logo, Index = 0 }, ShortcutLogo.Read(link));
                Assert.Equal(rest, Rest(link));
                Assert.Equal(Id, AppId(link)); // one button on the taskbar depends on it
            }
            Assert.Empty(ShortcutLogo.Update(folders, root, logo)); // nothing to do the next time
        });
    }

    [Fact]
    public void Other_programs_other_copies_and_icons_the_user_chose_are_left_alone()
    {
        using var t = new TempDir();
        var launcher = t.File("Programs/Fyltrix/Fyltrix.exe"); var root = t["Programs/Fyltrix"];
        var portable = t.File("Portable/Fyltrix.exe"); var inside = t.File("Programs/Fyltrix/tools/Fyltrix.exe"); var other = t.File("Programs/Fyltrix/unins000.exe"); var similar = t.File("Programs/Fyltrix2/Fyltrix.exe");
        var own = t.File("Pictures/mine.ico");
        Sta.Run(() =>
        {
            var logo = ShortcutLogo.EnsureFile(t["Local/Logo"], AppIcon.Bytes()!)!;
            Link(t["Pins/portable.lnk"], portable); Link(t["Pins/inside.lnk"], inside); Link(t["Pins/other.lnk"], other); Link(t["Pins/similar.lnk"], similar);
            Link(t["Pins/chosen.lnk"], launcher, own); Link(t["Pins/windows icon.lnk"], launcher, @"%SystemRoot%\System32\shell32.dll", 4);
            File.WriteAllText(t["Pins/broken.lnk"], "not a shortcut");
            var protectedLink = Link(t["Pins/protected.lnk"], launcher);
            File.SetAttributes(protectedLink, FileAttributes.ReadOnly);
            var before = Directory.GetFiles(t["Pins"]).ToDictionary(f => f, File.ReadAllBytes);
            try
            {
                Assert.Empty(ShortcutLogo.Update(new[] { t["Pins"] }, root, logo));
                foreach (var (file, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(file));
            }
            finally { File.SetAttributes(protectedLink, FileAttributes.Normal); }
        });
    }

    [Fact]
    public void The_logo_file_is_named_after_the_picture_and_repaired()
    {
        using var t = new TempDir();
        var logo = AppIcon.Bytes()!;
        Assert.Null(ShortcutLogo.Existing(t["Logo"], logo));
        var path = ShortcutLogo.EnsureFile(t["Logo"], logo)!;
        Assert.Matches(@"^Fyltrix-[0-9a-f]{12}\.ico$", Path.GetFileName(path));
        Assert.Equal(logo, File.ReadAllBytes(path));
        Assert.Equal(path, ShortcutLogo.Existing(t["Logo"], logo));
        var written = File.GetLastWriteTimeUtc(path);
        Assert.Equal(path, ShortcutLogo.EnsureFile(t["Logo"], logo));
        Assert.Equal(written, File.GetLastWriteTimeUtc(path)); // not written at every start

        File.WriteAllBytes(path, logo[..100]); // half a file
        Assert.Null(ShortcutLogo.Existing(t["Logo"], logo));
        Assert.Equal(path, ShortcutLogo.EnsureFile(t["Logo"], logo));
        Assert.Equal(logo, File.ReadAllBytes(path));
        Assert.NotEqual(path, ShortcutLogo.EnsureFile(t["Logo"], logo.Append((byte)0).ToArray())); // another picture, another name
        Assert.Equal(2, Directory.GetFiles(t["Logo"]).Length); // no temporary files left

        t.File("blocked", "a file where the folder should be");
        Assert.Null(ShortcutLogo.EnsureFile(t["blocked"], logo));
    }

    [Fact]
    public void Only_the_installed_copy_does_this()
    {
        Assert.NotEqual(Launcher.WindowsAppIdentity.ProductionId, TaskbarIdentity.Current.Id); // tests, portable and development copies
        Assert.Contains(ShortcutLogo.Folders(), f => f.EndsWith(@"User Pinned\TaskBar", StringComparison.Ordinal));
    }

    [Fact]
    public void A_pin_made_from_a_window_gets_the_logo_file_too() => Sta.Run(() =>
    {
        var window = new System.Windows.Window { Width = 200, Height = 100 };
        Sta.ShowOffscreen(window);
        try
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
            foreach (var (icon, expected) in new[] { ((string?)null, TaskbarIdentity.Current.IconResource), (@"C:\x\Fyltrix-1.ico,0", @"C:\x\Fyltrix-1.ico,0") })
            {
                TaskbarIdentity.Write(hwnd, TaskbarIdentity.Current, icon);
                var iid = typeof(TaskbarIdentity.IPropertyStore).GUID;
                Marshal.ThrowExceptionForHR(TaskbarIdentity.SHGetPropertyStoreForWindow(hwnd, ref iid, out var store));
                var key = Key with { Id = 3 };
                Marshal.ThrowExceptionForHR(store.GetValue(ref key, out var value));
                Assert.Equal(expected, Marshal.PtrToStringUni(value.Pointer));
                TaskbarIdentity.PropVariantClear(ref value);
                Marshal.FinalReleaseComObject(store);
            }
        }
        finally { TaskbarIdentity.Clear(new System.Windows.Interop.WindowInteropHelper(window).Handle); window.Close(); }
    });

    // ---- System.AppUserModel.ID of a shortcut
    private static TaskbarIdentity.PropertyKey Key => new() { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
    private static void AppId(string link, string id) => Store(link, 2 /* GPS_READWRITE */, store =>
    {
        var key = Key;
        var value = new TaskbarIdentity.PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(id) };
        Marshal.ThrowExceptionForHR(store.SetValue(ref key, ref value));
        Marshal.ThrowExceptionForHR(store.Commit());
        TaskbarIdentity.PropVariantClear(ref value);
    });
    private static string? AppId(string link)
    {
        string? id = null;
        Store(link, 0, store =>
        {
            var key = Key;
            Marshal.ThrowExceptionForHR(store.GetValue(ref key, out var value));
            id = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
            TaskbarIdentity.PropVariantClear(ref value);
        });
        return id;
    }
    private static void Store(string link, int flags, Action<TaskbarIdentity.IPropertyStore> use)
    {
        var iid = typeof(TaskbarIdentity.IPropertyStore).GUID;
        Marshal.ThrowExceptionForHR(SHGetPropertyStoreFromParsingName(link, IntPtr.Zero, flags, ref iid, out var store));
        try { use(store); } finally { Marshal.FinalReleaseComObject(store); }
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr context, int flags, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out TaskbarIdentity.IPropertyStore store);
}
