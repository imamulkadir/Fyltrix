using System.Windows.Media;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>The icon of each command that can be added to the toolbar. Every one has its own, and none has that of another toolbar button.</summary>
internal static class CommandIcons
{
    /// <summary>By the command's ID. A new command needs an entry here (a test says so).</summary>
    internal static readonly IReadOnlyDictionary<string, string> Glyphs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["New tab"] = "\uECC8", ["Reopen closed tab"] = "\uE81C", ["Pin tab"] = "\uE718", ["Move tab to new window"] = "\uE78B", ["Move tab left"] = "\uE76B", ["Move tab right"] = "\uE76C", ["Close tab"] = "\uE8BB",
        ["Collapse sidebar"] = "\uE90C", ["Show hidden files"] = "\uED1A", ["Reset this folder's view"] = "\uE777", ["Go to the other side"] = "\uE89F", ["Focus address bar"] = "\uE70F",
        ["Extra large icons (this folder)"] = "\uE91B", ["Large icons (this folder)"] = "\uF0E2", ["Medium icons (this folder)"] = "\uECA5", ["Small icons (this folder)"] = "\uE80A", ["Details (this folder)"] = "\uE71D",
        ["Search this folder"] = "\uE721", ["Advanced search…"] = "\uE71C", ["Manage New-menu templates…"] = "\uE8F1", ["Batch rename…"] = "\uE762", ["Copy path"] = "\uE71B",
        ["Share on this network…"] = "\uE968", ["Active shares…"] = "\uE72D", ["Check for updates…"] = "\uE895", ["Tags…"] = "\uE8EC", ["Properties"] = "\uE946",
        ["Find duplicate files…"] = "\uE7C4", ["Folder sizes…"] = "\uEB05", ["Compare folders…"] = "\uE8F7", ["Checksums…"] = "\uE8FB", ["Convert…"] = "\uE8EE", ["PDF tools…"] = "\uEA90", ["Merge PDFs…"] = "\uEA3C",
        ["Compress…"] = "\uE7B8", ["Extract to…"] = "\uE8DA", ["Open Git Bash here"] = "\uEC7A", ["Automation rules…"] = "\uE99A",
    };
    internal const string SavedSearch = "\uE773", Action = "\uE945";

    /// <summary>A program's or file type's own icon, or else a glyph.</summary>
    internal static (ImageSource? Image, string Glyph) For(string command, AppSettings settings, IEnumerable<Core.Templates.FileTemplate> templates)
    {
        var id = CommandId.ForSaved(command);
        if (Glyphs.TryGetValue(id, out var glyph)) return (null, glyph);
        ImageSource? image = id switch
        {
            "Open Command Prompt here" => ShellInfo.Icon(Terminal.CommandPrompt, false),
            "Open PowerShell here" => ShellInfo.Icon(Terminal.WindowsPowerShell, false),
            _ => null,
        };
        if (image != null) return (image, Action);
        if (id.StartsWith("Run saved search: ", StringComparison.Ordinal)) return (null, SavedSearch);
        if (id.StartsWith("New ", StringComparison.Ordinal) && templates.FirstOrDefault(t => id == "New " + t.Name) is { } template) return (ShellInfo.Icon("file" + template.Extension, false, assumeType: true), "\uE8A5");
        if (id.StartsWith("Open in ", StringComparison.Ordinal) && IdeCatalog.MenuEntries(settings.Ides).FirstOrDefault(e => id == "Open in " + e.Name) is { ResolvedProgram: { } ide }) return (ShellInfo.Icon(ide, false), "\uE943");
        if (settings.CustomActions.FirstOrDefault(a => a.Name == id)?.Program.Trim().Trim('"') is { Length: > 0 } program && Path.IsPathFullyQualified(program)) return (ShellInfo.Icon(program, false), Action);
        return (null, Action);
    }
}
