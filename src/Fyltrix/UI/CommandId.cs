using System.Windows;
using System.Windows.Controls;

namespace Fyltrix.UI;

/// <summary>
/// A command's permanent ID, attached to the menu item that runs it. Settings and availability rules use the ID, never the
/// caption, so a caption can be reworded without a hidden item coming back. IDs are saved in settings: never change or reuse one.
/// </summary>
internal static class CommandId
{
    private static readonly DependencyProperty IdProperty = DependencyProperty.RegisterAttached("Id", typeof(string), typeof(CommandId));

    public static MenuItem Id(this MenuItem item, string id)
    {
        item.SetValue(IdProperty, id);
        return item;
    }

    public static string? Of(MenuItem item) => (string?)item.GetValue(IdProperty);

    // ---- command palette and extra toolbar buttons ----
    // Toolbar buttons have always been saved by the palette caption. Those captions, as they were in 0.1.14, are the palette
    // commands' IDs; that way saved settings stay valid, also for an older version after a rollback.

    /// <summary>The ID for a saved toolbar entry. Commands whose caption changes with the state were saved under either caption.</summary>
    public static string ForSaved(string saved) => saved switch
    {
        "Hide preview pane" => "Show preview pane",
        "Hide hidden files" => "Show hidden files",
        _ => saved.StartsWith("Undo: ", StringComparison.Ordinal) ? "Undo" : saved,
    };
}
