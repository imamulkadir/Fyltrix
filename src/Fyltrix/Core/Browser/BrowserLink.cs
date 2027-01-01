using System.Text.Json;
using Microsoft.Win32;

namespace Fyltrix.Core.Browser;

/// <summary>Registers Fyltrix with the browsers, for this user only: a small file that names the program and the one add-on that may
/// start it, and an entry for each browser that points to it. The add-on's files are put beside it, at a place that stays the same.</summary>
internal sealed class BrowserLink(string folder, string program, string root = "Software")
{
    internal sealed record Kind(string Name, string Key, string Exe, string AddOnsPage, string Brand);
    internal static readonly Kind[] Browsers =
    [
        new("Google Chrome", @"Google\Chrome", "chrome.exe", "chrome://extensions", "Google Chrome"),
        new("Microsoft Edge", @"Microsoft\Edge", "msedge.exe", "edge://extensions", "Microsoft Edge"),
        new("Brave", "Chromium", /* tried with Brave 159: it looks there and in Chrome's place, not in one of its own */ "brave.exe", "brave://extensions", "Brave"),
    ];
    /// <summary>Follows from the key in the add-on's manifest.json.</summary>
    internal const string AddOnId = "dnapllbgmfjgdkbkkcddgoheiijggepj";

    private string FileOf => Path.Combine(folder, BrowserHost.Name + ".json");
    internal string AddOnFolder => Path.Combine(folder, "AddOn");
    private string KeyOf(Kind b) => $@"{root}\{b.Key}\NativeMessagingHosts\{BrowserHost.Name}";

    internal static bool IsInstalled(Kind b) => ProgramOf(b) != null;
    internal static string? ProgramOf(Kind b)
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = hive.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\{b.Exe}");
            if ((key?.GetValue("") as string)?.Trim('"') is { Length: > 0 } exe && File.Exists(exe)) return exe;
        }
        return null;
    }

    internal bool IsConnected(Kind b)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyOf(b));
        return string.Equals(key?.GetValue("") as string, FileOf, StringComparison.OrdinalIgnoreCase) && File.Exists(FileOf);
    }

    /// <summary>The add-on has spoken to Fyltrix from this browser: its version, or null when it never did. Fyltrix can't look into a
    /// browser; without the add-on the connection alone does nothing.</summary>
    internal string? AddOnIn(Kind b) { using var key = Registry.CurrentUser.OpenSubKey(KeyOf(b)); return key?.GetValue("AddOn") as string; }

    /// <summary>The version this Fyltrix has with it.</summary>
    internal static string Newest { get; } = ReadVersion();
    private static string ReadVersion()
    {
        using var manifest = typeof(BrowserLink).Assembly.GetManifestResourceStream("BrowserAddOn/manifest.json")!;
        using var json = JsonDocument.Parse(manifest);
        return json.RootElement.GetProperty("version").GetString()!;
    }

    internal static void Heard(string? browser, string? version, string root = "Software")
    {
        if (string.IsNullOrEmpty(browser) || string.IsNullOrEmpty(version) || version.Length > 20 || Array.Find(Browsers, b => browser.Contains(b.Brand, StringComparison.OrdinalIgnoreCase)) is not { } from) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{root}\{from.Key}\NativeMessagingHosts\{BrowserHost.Name}", writable: true);
            if (key != null && key.GetValue("AddOn") as string != version) key.SetValue("AddOn", version);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    internal void Connect(Kind b)
    {
        WriteFiles();
        using var key = Registry.CurrentUser.CreateSubKey(KeyOf(b));
        key.SetValue("Program", program); // the uninstaller removes what belongs to its copy
        key.SetValue("", FileOf);
    }

    internal void Disconnect(Kind b)
    {
        if (!IsConnected(b)) return;
        Registry.CurrentUser.DeleteSubKeyTree(KeyOf(b), false);
        var hosts = Path.GetDirectoryName(KeyOf(b))!;
        using (var left = Registry.CurrentUser.OpenSubKey(hosts)) if (left is not { SubKeyCount: 0, ValueCount: 0 }) return;
        Registry.CurrentUser.DeleteSubKey(hosts, false);
    }

    /// <summary>At a start: after an update the program is in another folder, and the add-on may be newer. Another copy that is still
    /// there keeps its connection, except that an installed one takes it over from one that was only tried out.</summary>
    internal bool Follow()
    {
        var connected = Browsers.Where(IsConnected).ToList();
        if (connected.Count == 0) return false;
        var now = ProgramNow();
        bool installedNow = InstallationOf(program) != null && now != null && InstallationOf(now) == null;
        if (now != null && !Same(now, program) && File.Exists(now) && !installedNow && !Same(InstallationOf(now), InstallationOf(program))) return false;
        foreach (var b in connected) Connect(b);
        return true;
    }

    private static bool Same(string? a, string? b) => a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    /// <summary>...\Fyltrix for ...\Fyltrix\app-0.1.19\Fyltrix.exe; nothing for a portable copy.</summary>
    private static string? InstallationOf(string exe) => Path.GetDirectoryName(exe) is { } app && Path.GetFileName(app).StartsWith("app-", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(app) : null;

    /// <summary>The program browsers start now, or null.</summary>
    internal string? ProgramNow()
    {
        try { using var json = JsonDocument.Parse(File.ReadAllBytes(FileOf)); return json.RootElement.GetProperty("path").GetString(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    private void WriteFiles()
    {
        Directory.CreateDirectory(AddOnFolder);
        var assembly = typeof(BrowserLink).Assembly;
        const string prefix = "BrowserAddOn/";
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
        {
            using var from = assembly.GetManifestResourceStream(name)!;
            using var to = File.Create(Path.Combine(AddOnFolder, name[prefix.Length..]));
            from.CopyTo(to);
        }
        File.WriteAllText(FileOf, JsonSerializer.Serialize(new { name = BrowserHost.Name, description = "Downloads with Fyltrix", path = program, type = "stdio", allowed_origins = new[] { $"{BrowserHost.Origin}{AddOnId}/" } }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
