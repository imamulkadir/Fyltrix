using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Send to → Desktop (create shortcut).</summary>
public sealed partial class MainWindow
{
    internal Task SendToTask { get; private set; } = Task.CompletedTask;

    /// <summary>Real files and folders only: not archive entries (no file to point at), not drives (This PC lists them
    /// with their own actions).</summary>
    internal static bool CanSendToDesktop(IList<FileItem> selection) =>
        selection.Count > 0 && selection.All(s => !s.IsVirtual && !s.IsDrive);

    /// <summary>Creates a desktop shortcut for each path, off the UI thread (on the shell's STA thread), and reports the
    /// outcome in the status bar. Ctrl+Z removes the shortcuts created.</summary>
    internal Task SendToDesktopAsync(IReadOnlyList<string> paths)
    {
        return SendToTask = Run();
        async Task Run()
        {
            using var updateWork = TrackUpdateWork();
            var desktop = DesktopShortcuts.DesktopFolder();
            if (desktop == null || !Directory.Exists(desktop)) { SetStatus("The Desktop folder couldn't be found. No shortcut was created."); return; }
            List<ShortcutResult> results;
            try { results = await FileOps.RunOnShellThreadAsync(() => DesktopShortcuts.Create(paths, desktop)); }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                Diagnostics.Log("Send to Desktop", ex);
                SetStatus("Windows couldn't create the shortcut. Nothing was changed.");
                return;
            }
            var created = results.Where(r => r.Created != null).Select(r => r.Created!).ToList();
            var failed = results.Where(r => r.Error != null).ToList();
            if (created.Count > 0)
            {
                _undo.Push(new CreatedUndo(created.Count == 1 ? $"Create shortcut '{Path.GetFileNameWithoutExtension(created[0])}'"
                                                              : $"Create {created.Count} shortcuts on the Desktop", created));
                RefreshFolders(new[] { desktop }); // a tab showing the Desktop lists them at once
            }
            string Name(ShortcutResult r) => Path.GetFileName(r.Source.TrimEnd('\\'));
            SetStatus(failed.Count == 0
                ? created.Count == 1 ? $"Created '{Path.GetFileName(created[0])}' on the Desktop.  Ctrl+Z to undo."
                                     : $"Created {created.Count} shortcuts on the Desktop.  Ctrl+Z to undo."
                : created.Count == 0
                    ? failed.Count == 1 ? $"Couldn't create a shortcut to '{Name(failed[0])}': {failed[0].Error}."
                                        : $"No shortcuts were created. '{Name(failed[0])}': {failed[0].Error}" + (failed.Count > 1 ? $" (and {failed.Count - 1} more)." : ".")
                    : $"Created {created.Count} of {results.Count} shortcuts on the Desktop. Couldn't create '{Name(failed[0])}': {failed[0].Error}"
                      + (failed.Count > 1 ? $" (and {failed.Count - 1} more)." : "."));
            foreach (var f in failed) Diagnostics.Info("Send to Desktop", f.Error!, Path.GetExtension(f.Source));
        }
    }
}
