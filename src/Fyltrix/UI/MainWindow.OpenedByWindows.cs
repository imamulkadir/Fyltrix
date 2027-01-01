using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>A folder that Windows or another program opens comes to a window that is already open, as a new tab. Only when there is none
/// a new one starts.</summary>
public sealed partial class MainWindow
{
    private const string CanOpenQuestion = "open?", OpenRequest = "open ", ComeBackRequest = "back from downloading";
    private long _lastUsed = Environment.TickCount64;

    /// <summary>Set for a normal start: the choice of the default file manager in Settings.</summary>
    internal FolderApp? FolderApp { get; set; }

    internal sealed record OpenAnswer(bool Can, long LastUsed);

    /// <summary>Before anything of a window is loaded: gives the folder to the window used last. False when a new
    /// window has to start.</summary>
    internal static bool GiveToOpenWindow(string folder)
    {
        var patience = TimeSpan.FromMilliseconds(600); // an older or stuck copy must not keep the user waiting
        var answers = CopyLink.Others().Select(p => (Process: p, Answer: CopyLink.AskAsync(p, CanOpenQuestion, patience))).ToList();
        foreach (var (process, _) in answers.Select(a => (a.Process, State: ReadAnswer(a.Answer.GetAwaiter().GetResult()))).Where(a => a.State is { Can: true }).OrderByDescending(a => a.State!.LastUsed))
        {
            AllowSetForegroundWindow(process); // Windows lets only the program the user has just started come to the front
            if (ReadAnswer(CopyLink.AskAsync(process, OpenRequest + JsonSerializer.Serialize(folder)).GetAwaiter().GetResult()) is { Can: true }) return true;
        }
        return false;
    }

    /// <summary>Fyltrix was started while a copy without a window is still downloading or copying: that one shows itself again, with its tabs and
    /// downloads. False when there is none.</summary>
    internal static bool BringBackDownloading()
    {
        foreach (var process in CopyLink.Others())
        {
            AllowSetForegroundWindow(process);
            if (ReadAnswer(CopyLink.AskAsync(process, ComeBackRequest, TimeSpan.FromMilliseconds(600)).GetAwaiter().GetResult()) is { Can: true }) return true;
        }
        return false;
    }

    private static OpenAnswer? ReadAnswer(string? text)
    {
        try { return text == null ? null : JsonSerializer.Deserialize<OpenAnswer>(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>Another copy asks on behalf of Windows; null when the question is about something else.</summary>
    private (string, Action?)? AnswerOpen(string question)
    {
        bool can = IsLoaded && IsEnabled && !_installing && _closedForUpdate == null && !_exitUpdatePreparing;
        if (question == CanOpenQuestion) return (JsonSerializer.Serialize(new OpenAnswer(can, _lastUsed)), null);
        if (question == ComeBackRequest)
        {
            can &= _inBackground && (Downloads.Unfinished > 0 || FilesAreBusy);
            return (JsonSerializer.Serialize(new OpenAnswer(can, _lastUsed)), can ? () => Dispatcher.BeginInvoke(ComeForward) : null);
        }
        if (!question.StartsWith(OpenRequest, StringComparison.Ordinal)) return null;
        string folder = "";
        try { folder = JsonSerializer.Deserialize<string>(question[OpenRequest.Length..]) ?? ""; } catch (JsonException) { }
        can &= Directory.Exists(folder);
        return (JsonSerializer.Serialize(new OpenAnswer(can, _lastUsed)), can ? () => Dispatcher.BeginInvoke(() => OpenedByWindows(folder)) : null);
    }

    internal void OpenedByWindows(string folder)
    {
        if (_windowClosed) return;
        var path = FolderView.NormalizePath(folder);
        if (OpenAlready(path) is { } open) ActivateTab(open);
        else AddTab(path, activate: true);
        ComeForward();
        View?.FocusList();
        TakeFilesToSelect(path);
    }

    private ShownFolder? _shownFolder;
    internal ShownFolder? ShownFolderForTest => _shownFolder;

    /// <summary>"Show in folder" of another program: the folder has just been opened for it, and Windows now names the files to select.</summary>
    internal void TakeFilesToSelect(string folder)
    {
        _shownFolder?.Dispose();
        var path = FolderView.NormalizePath(folder);
        _shownFolder = new ShownFolder(path, new WindowInteropHelper(this).Handle, files => Dispatcher.BeginInvoke(() => SelectFor(path, files)));
    }

    /// <summary>Before File Explorer is asked to show something, or it would take this window for its own.</summary>
    internal void StopTakingFiles() { _shownFolder?.Dispose(); _shownFolder = null; }

    private void SelectFor(string folder, IReadOnlyList<string> files)
    {
        if (_windowClosed) return;
        if (OpenAlready(folder) is { } open) ActivateTab(open);
        else AddTab(folder, activate: true); // closed meanwhile
        ComeForward();
        if (View is { } view) view.SelectWhenListed(files);
    }

    /// <summary>The tab that shows just this folder.</summary>
    private Tab? OpenAlready(string path) => FolderTabs.FirstOrDefault(t => t.Second == null && t.First is FolderView { IsSearchResults: false } v && string.Equals(v.CurrentPath, path, StringComparison.OrdinalIgnoreCase));

    private void ComeForward()
    {
        if (_inBackground) RestoreFromTray();
        if (WindowPlacement.OffscreenForTest) return;
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this); // as large as it was
        Activate();
        SetForegroundWindow(new WindowInteropHelper(this).Handle);
    }

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
}
