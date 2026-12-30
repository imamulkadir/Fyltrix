using System.Text.Json;

namespace Fyltrix.Core.Browser;

/// <summary>What Settings > Downloads says about clicks in the browser. The add-on gets it with every answer and keeps it.</summary>
internal sealed record BrowserOptions(bool Clicks, IReadOnlyList<string> Types, string Key)
{
    /// <summary>Held down, everything stays with the browser. Ctrl and Shift also mean a new tab or window there.</summary>
    internal static readonly string[] Keys = ["Alt", "Ctrl", "Shift", "None"];
    internal const string DefaultTypes = "mkv mp4 m4v avi mov wmv flv webm ts m2ts mpg mpeg 3gp vob mp3 flac wav m4a aac ogg opus wma";

    internal static BrowserOptions From(AppSettings s) => Of(s.BrowserClicks, s.BrowserClickTypes, s.BrowserHoldKey);
    private static BrowserOptions Of(bool clicks, string? types, string? key) => new(clicks, TypesIn(types), Array.Find(Keys, k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) ?? Keys[0]);

    /// <summary>"*.mkv, .MP4" as mkv and mp4.</summary>
    internal static List<string> TypesIn(string? text) => (text ?? "").Split([' ', ',', ';', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
        .Select(t => t.TrimStart('*', '.').ToLowerInvariant()).Where(t => t.Length is > 0 and <= 10 && t.All(char.IsAsciiLetterOrDigit)).Distinct().Take(200).ToList();

    /// <summary>For the program the browser starts: only read, whatever state the file is in.</summary>
    internal static BrowserOptions Read()
    {
        var standard = new AppSettings();
        try
        {
            if (SharedFile.Read(Path.Combine(AppSettings.Folder, "settings.json")) is not { } text) return From(standard);
            using var json = JsonDocument.Parse(text);
            JsonElement? Value(string name, JsonValueKind kind) => json.RootElement.TryGetProperty(name, out var v) && v.ValueKind == kind ? v : null;
            return Of(Value(nameof(AppSettings.BrowserClicks), JsonValueKind.False) == null, Value(nameof(AppSettings.BrowserClickTypes), JsonValueKind.String)?.GetString() ?? standard.BrowserClickTypes, Value(nameof(AppSettings.BrowserHoldKey), JsonValueKind.String)?.GetString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { return From(standard); }
    }

    /// <summary>The add-on may not know the newest settings yet: decided again here.</summary>
    internal string? WhyNot(BrowserRequest request) =>
        request.Held?.Contains(Key, StringComparer.OrdinalIgnoreCase) == true ? $"{Key} was held down." : request.Click && !Clicks ? "Clicks are left to the browser (Settings > Downloads)." : null;
}
