using Fyltrix.UI;

namespace Fyltrix.Core;

/// <summary>No button twice: which commands the toolbar has buttons for already, so they aren't added a second time under "More buttons".</summary>
internal static class ToolbarCommands
{
    /// <summary>The toolbar's own buttons that do the same as a command (button id → command id).</summary>
    internal static readonly IReadOnlyDictionary<string, string> Own = new Dictionary<string, string>
    {
        ["newfolder"] = "New folder", ["cut"] = "Cut", ["copy"] = "Copy", ["paste"] = "Paste", ["rename"] = "Rename", ["delete"] = "Delete to Recycle Bin", ["undo"] = "Undo",
        ["quickview"] = "Quick view", ["compare"] = "Compare files", ["favourite"] = "Add this folder to Favourites", ["explorer"] = "Open in File Explorer", ["terminal"] = "Open terminal here",
        ["downloads"] = "Download manager", ["sides"] = "Two folders side by side", ["settings"] = "Settings…", ["preview"] = "Show preview pane",
    };
    /// <summary>Beside the address, and always there.</summary>
    private static readonly HashSet<string> Always = new(StringComparer.OrdinalIgnoreCase) { "Back", "Forward", "Up one level", "Refresh" };

    internal static bool HasButton(string command) => Always.Contains(CommandId.ForSaved(command)) || OwnFor(command) != null;
    private static string? OwnFor(string command) => Own.FirstOrDefault(o => string.Equals(o.Value, CommandId.ForSaved(command), StringComparison.OrdinalIgnoreCase)).Key;

    /// <summary>Takes out added buttons that are there twice. If the toolbar's own one was hidden it is shown instead: no command is lost.</summary>
    internal static void RemoveDoubles(AppSettings settings)
    {
        if (settings.ToolbarExtras is not { Count: > 0 } added) return;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<string>();
        foreach (var command in added)
        {
            if (!seen.Add(CommandId.ForSaved(command)) || Always.Contains(CommandId.ForSaved(command))) continue;
            if (OwnFor(command) is { } own) settings.HiddenToolbarButtons?.RemoveAll(h => string.Equals(h, own, StringComparison.OrdinalIgnoreCase));
            else kept.Add(command);
        }
        if (kept.Count < added.Count) settings.ToolbarExtras = kept;
    }
}
