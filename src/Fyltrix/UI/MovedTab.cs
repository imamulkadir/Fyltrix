using System.Text.Json;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>A folder as a tab shows it: where it is, where Back and Forward lead, its order and what is selected.</summary>
internal sealed record MovedFolder
{
    public string Path { get; init; } = "";
    public string[] Back { get; init; } = Array.Empty<string>();
    public string[] Forward { get; init; } = Array.Empty<string>();
    public SortColumn Sort { get; init; }
    public bool Ascending { get; init; } = true;
    public string[] Selected { get; init; } = Array.Empty<string>();
}

/// <summary>A tab on its way to a window of its own. That window is another copy of Fyltrix, started with the file this is written to.
/// It removes the file once it shows the tab; only then does the tab close where it was, so it can't get lost on the way.</summary>
internal sealed record MovedTab
{
    public const string Argument = "--moved-tab";

    public MovedFolder First { get; init; } = new();
    public MovedFolder? Second { get; init; }
    public bool OnSecond { get; init; }
    public double Split { get; init; } = 0.5;
    /// <summary>Where the tab was let go, in pixels of the whole desktop.</summary>
    public int X { get; init; }
    public int Y { get; init; }
    public double Width { get; init; } = 1100;
    public double Height { get; init; } = 750;

    /// <summary>The window is being prepared while the tab is still dragged: it waits until the tab is let go. The process that says so.</summary>
    public int? WaitsFor { get; init; }

    private string? _file;
    private static string GoFile(string file) => file + ".go";

    /// <summary>The tab was let go at this point of the desktop: the prepared window can appear.</summary>
    public static void Go(string file, int x, int y)
    {
        var pending = GoFile(file) + ".tmp";
        File.WriteAllText(pending, $"{x} {y}");
        File.Move(pending, GoFile(file)); // never half written
    }

    /// <summary>Null: not yet. Otherwise where the window goes, or nowhere when the tab stays after all.</summary>
    internal (bool Shows, int X, int Y)? Answer()
    {
        try
        {
            if (File.Exists(GoFile(_file!)) && File.ReadAllText(GoFile(_file!)).Split(' ') is [var x, var y] && int.TryParse(x, out int left) && int.TryParse(y, out int top)) return (true, left, top);
            if (!File.Exists(_file)) return (false, 0, 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } // look again
        return null;
    }

    internal static string NewFile() => System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"Fyltrix-tab-{Guid.NewGuid():N}.json");

    public string Write(string? file = null)
    {
        file ??= NewFile();
        File.WriteAllText(file, JsonSerializer.Serialize(this));
        return file;
    }

    /// <summary>Null when there is no such file any more: the tab stayed where it was.</summary>
    public static MovedTab? Read(string file)
    {
        try
        {
            if (new FileInfo(file) is not { Exists: true, Length: < 4 * 1024 * 1024 }) return null;
            if (JsonSerializer.Deserialize<MovedTab>(File.ReadAllText(file)) is not { First: not null } moved) return null;
            moved._file = file;
            return moved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException) { return null; }
    }

    /// <summary>The tab is shown: the window it came from can close it.</summary>
    public void Arrived() { if (_file != null) Remove(_file); }

    internal static void Remove(string file)
    {
        for (int i = 0; i < 5; i++)
        {
            try { File.Delete(GoFile(file)); File.Delete(file); return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Thread.Sleep(40); }
        }
    }
}
