using System.Diagnostics;
using System.Reflection;
using System.Text;
using Fyltrix.Launcher;
using Fyltrix.Updates;

namespace Fyltrix.Updates.Tests;

/// <summary>Only what is certainly left over goes: never the running version, the one before it, or anything somebody else put there.</summary>
public sealed class OldVersionsTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "Fyltrix-Old-" + Guid.NewGuid().ToString("N"));
    private string App(string version) => Path.Combine(root, "app-" + version);
    public OldVersionsTests()
    {
        foreach (var v in new[] { "0.1.9", "0.1.15", "0.1.18", "0.1.20", "0.1.21", "0.1.22" })
        {
            Directory.CreateDirectory(Path.Combine(App(v), "runtimes", "win"));
            File.WriteAllText(Path.Combine(App(v), "Fyltrix.exe"), v); File.WriteAllText(Path.Combine(App(v), "a.dll"), v); File.WriteAllText(Path.Combine(App(v), "runtimes", "win", "b.dll"), v);
        }
        File.WriteAllText(Path.Combine(root, "Fyltrix.exe"), "launcher");
        File.WriteAllText(Path.Combine(root, UpdateProtocol.CapabilityFile), UpdateProtocol.Capability); File.WriteAllBytes(Path.Combine(root, UpdateProtocol.GateFile), []);
        Point("0.1.22", "\"0.1.21\"");
    }
    public void Dispose() { foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(root, true); }
    private void Point(string current, string previous) => File.WriteAllText(Path.Combine(root, "current.json"), $"{{\"current\":\"{current}\",\"previous\":{previous}}}");
    private string[] Left() => Directory.GetDirectories(root).Select(d => Path.GetFileName(d)[4..]).OrderBy(v => Version.Parse(v)).ToArray();
    private IReadOnlyList<string> Remove(string running = "0.1.22", Func<string, bool>? inUse = null) => OldVersions.Remove(root, running, inUse ?? (_ => false));

    [Fact]
    public void The_running_version_and_the_one_before_stay()
    {
        File.SetAttributes(Path.Combine(App("0.1.15"), "a.dll"), FileAttributes.ReadOnly | FileAttributes.Hidden);
        var others = Directory.GetFiles(root).Order().ToArray();
        Assert.Equal(new[] { "0.1.20", "0.1.18", "0.1.15", "0.1.9" }, Remove()); Assert.Equal(new[] { "0.1.21", "0.1.22" }, Left());
        Assert.Equal(others, Directory.GetFiles(root).Order()); Assert.Equal(3, Directory.GetFiles(App("0.1.21"), "*", SearchOption.AllDirectories).Length);
        Assert.Empty(Remove());                                                                       // nothing left to do
        Assert.Equal("0.1.22", ReleaseLayout.Resolve(root)!.Version); Directory.Delete(App("0.1.22"), true); var back = ReleaseLayout.Resolve(root)!; Assert.True(back.UsedPrevious); Assert.Equal("0.1.21", back.Version); // going back works
    }

    [Fact]
    public void After_Setup_which_names_no_previous_version_the_newest_other_one_stays()
    {
        Point("0.1.22", "null"); Remove(); Assert.Equal(new[] { "0.1.21", "0.1.22" }, Left());
    }

    [Fact]
    public void Nothing_goes_when_this_isnt_the_selected_version_or_an_update_is_going_on()
    {
        Assert.Empty(Remove("0.1.21")); Assert.Empty(Remove("0.1.23"));
        File.WriteAllText(Path.Combine(root, UpdateProtocol.JournalFile), "{}"); Assert.Empty(Remove()); File.Delete(Path.Combine(root, UpdateProtocol.JournalFile));
        File.WriteAllText(Path.Combine(root, "current.json"), "damaged"); Assert.Empty(Remove());
        Point("0.1.22", "\"0.1.21\""); File.Delete(Path.Combine(root, UpdateProtocol.CapabilityFile)); Assert.Empty(Remove()); Assert.Equal(6, Left().Length);
        File.WriteAllText(Path.Combine(root, UpdateProtocol.CapabilityFile), UpdateProtocol.Capability);
        Point("0.1.20", "\"0.1.18\""); Remove("0.1.20"); Assert.Equal(new[] { "0.1.18", "0.1.20", "0.1.21", "0.1.22" }, Left()); // newer ones are not old
    }

    [Fact]
    public void What_is_in_use_or_has_a_foreign_file_stays()
    {
        string probe = Path.ChangeExtension(Assembly.Load("Fyltrix.HandoverProbe").Location, ".exe");
        Assert.True(File.Exists(probe));
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), Path.Combine(App("0.1.18"), "Fyltrix.exe"), true); // a program that runs from there for a while
        using var runs = Process.Start(new ProcessStartInfo(Path.Combine(App("0.1.18"), "Fyltrix.exe"), "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })!;
        try
        {
            File.WriteAllText(Path.Combine(root, UpdateTransaction.InventoryName), "[UpdateFiles]\r\nSchema=1\r\n" + string.Concat(new[] { "Fyltrix.exe", "a.dll", "runtimes/win/b.dll" }.Select((f, i) => $"[File{i}]\r\nPath=app-0.1.20/{f}\r\nHash=0\r\n")), Encoding.Unicode);
            File.WriteAllText(Path.Combine(App("0.1.20"), "my notes.txt"), "precious");
            Assert.Equal(new[] { "0.1.15" }, Remove(inUse: f => f == App("0.1.9")));                   // 0.1.9: a shortcut points there
            Assert.Equal(new[] { "0.1.9", "0.1.18", "0.1.20", "0.1.21", "0.1.22" }, Left()); Assert.Equal(3, Directory.GetFiles(App("0.1.18"), "*", SearchOption.AllDirectories).Length);
        }
        finally { runs.Kill(); runs.WaitForExit(); }
        File.Delete(Path.Combine(App("0.1.20"), "my notes.txt")); Thread.Sleep(200); Remove(); Assert.Equal(new[] { "0.1.21", "0.1.22" }, Left()); // at a later start
    }

    [Fact]
    public void Links_to_other_places_are_not_followed()
    {
        var elsewhere = root + "-elsewhere"; Directory.CreateDirectory(elsewhere); File.WriteAllText(Path.Combine(elsewhere, "mine.txt"), "x");
        try
        {
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{Path.Combine(App("0.1.15"), "link")}\" \"{elsewhere}\"") { UseShellExecute = false, CreateNoWindow = true })!) p.WaitForExit();
            Assert.True(Directory.Exists(Path.Combine(App("0.1.15"), "link")));
            Remove(); Assert.Equal(new[] { "0.1.15", "0.1.21", "0.1.22" }, Left()); Assert.True(File.Exists(Path.Combine(elsewhere, "mine.txt"))); Assert.True(File.Exists(Path.Combine(App("0.1.15"), "Fyltrix.exe")));
            Directory.Delete(Path.Combine(App("0.1.15"), "link"));
        }
        finally { Directory.Delete(elsewhere, true); }
    }

    [Fact]
    public async Task The_list_of_files_forgets_versions_that_are_gone()
    {
        string hash = new('a', 64);
        await UpdateTransaction.RecordFilesAsync(root, [new("app-0.1.20/a.dll", hash), new("app-0.1.20/Fyltrix.exe", hash), new("app-0.1.20/runtimes/win/b.dll", hash), new("app-0.1.21/a.dll", hash)], default);
        Remove();
        await UpdateTransaction.RecordFilesAsync(root, [new("app-0.1.22/a.dll", hash)], default);
        var list = UpdateTransaction.ReadIni(Path.Combine(root, UpdateTransaction.InventoryName));
        Assert.Equal("2", list["UpdateFiles/Count"]); Assert.Equal(new[] { "app-0.1.21/a.dll", "app-0.1.22/a.dll" }, new[] { list["File0/Path"], list["File1/Path"] }.Order());
    }
}
