using System.Runtime.CompilerServices;

namespace Fyltrix.Tests;

internal static class TestSetup
{
    /// <summary>Before any test: WebView2 gets a profile folder of its own, so a Fyltrix the user has open (same default
    /// folder, so the same browser process) can't block or be disturbed by the previews the tests open.</summary>
    [ModuleInitializer]
    internal static void Init()
    {
        // Even the restored baseline must be disposable: a test must never fall back to the real profile.
        var settings = Path.Combine(Path.GetTempPath(), "FyltrixTests-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(settings);
        Fyltrix.Core.AppSettings.Folder = settings;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(settings, recursive: true); } catch { /* test-owned cleanup only */ }
        };
        // A browser/controller belongs to its test host and desktop. Never reconnect another
        // test process to an earlier host's cached profile or still-exiting browser process.
        Fyltrix.Preview.PreviewPane.WebDataFolder = Path.Combine(settings, "WebView2");
        // Caches too: tests must never write into (or clean) the user's real %LocalAppData%\Fyltrix or FileLens caches.
        Fyltrix.Core.Media.ThumbnailService.DiskCacheFolder = Path.Combine(settings, "Thumbs");
        Fyltrix.Core.Archives.ArchiveBrowser.SetTrialCache(Path.Combine(settings, "ArchiveCache"));
        Fyltrix.UI.MainWindow.ClipboardFactory = () => new MemoryFileClipboard();
        // Nobody can answer a modal box here: it is answered with No / Close and fails the test (see Sta.Run).
        Fyltrix.UI.Dialogs.MessageForTest = (title, message) => Sta.UnexpectedMessages.Enqueue($"{title}: {message}");
        Fyltrix.UI.MainWindow.NotificationsFactoryForTests = session => new Fyltrix.Core.UpdateNotifications(session,
            new Fyltrix.Core.UpdateNotificationStore(Path.Combine(Fyltrix.Core.AppSettings.Folder, "test-update-metadata")));
    }
}

internal sealed class MemoryFileClipboard : Fyltrix.Core.IFileClipboard
{
    internal System.Windows.IDataObject? Data;
    internal System.Windows.Media.Imaging.BitmapSource? Image;
    internal bool Busy;
    public System.Windows.IDataObject? Read() => Busy ? throw new System.Runtime.InteropServices.ExternalException("Clipboard busy") : Data;
    public System.Windows.Media.Imaging.BitmapSource? ReadImage() => Image ?? Data?.GetData(System.Windows.DataFormats.Bitmap) as System.Windows.Media.Imaging.BitmapSource;
    public void Write(System.Windows.IDataObject data) => Data = data;
    public void Clear() { Data = null; Image = null; }
}
