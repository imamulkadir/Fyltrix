using System.Text.Json;
using System.Windows;
using Fyltrix.Core;
using Fyltrix.Core.Browser;
using Fyltrix.Core.Web;
using Fyltrix.UI;
using Microsoft.Win32;

namespace Fyltrix.Tests;

/// <summary>Downloads from a browser: the messages of the add-on, the check that Fyltrix gets the same file, cookies, the question where to, and the registration.</summary>
[Collection("UI")]
public sealed class BrowserTests
{
    private static BrowserRequest Offer(WebServerFixture s, string path, long size = -1, string? cookies = null) => new() { Type = "download", Url = s.Root + path, Name = "from browser.bin", Size = size, Mime = "application/octet-stream", Cookies = cookies, Referrer = s.Root + "/page", Agent = "Mozilla/5.0 Test" };

    // ------------------------------------------------------------------ messages

    [Fact]
    public void Messages_are_read_and_written_as_browsers_do()
    {
        var m = new MemoryStream(); var body = """{"type":"download","url":"http://s/ä.zip","name":"ä.zip","size":12,"cookies":"a=b; c=d","unknown":1}"""u8.ToArray();
        m.Write(BitConverter.GetBytes(body.Length)); m.Write(body); m.Position = 0;
        var r = BrowserHost.Read(m)!; Assert.Equal(("download", "http://s/ä.zip", "ä.zip", 12L, "a=b; c=d"), (r.Type, r.Url, r.Name, r.Size, r.Cookies));
        Assert.Null(BrowserHost.Read(new MemoryStream())); Assert.Null(BrowserHost.Read(new MemoryStream([1, 0]))); Assert.Null(BrowserHost.Read(new MemoryStream(BitConverter.GetBytes(int.MaxValue)))); Assert.Null(BrowserHost.Read(new MemoryStream(BitConverter.GetBytes(-5))));
        Assert.Throws<EndOfStreamException>(() => BrowserHost.Read(new MemoryStream([9, 0, 0, 0, 1])));
        var o = new MemoryStream(); BrowserHost.Write(o, new("refused", "why")); Assert.Equal("""{"state":"refused","why":"why"}""", System.Text.Encoding.UTF8.GetString(o.ToArray()[4..])); Assert.Equal(o.Length - 4, BitConverter.ToInt32(o.ToArray()));
        Assert.True(BrowserHost.IsStart([$"chrome-extension://{BrowserLink.AddOnId}/", "--parent-window=0"])); Assert.False(BrowserHost.IsStart([@"C:\x"])); Assert.False(BrowserHost.IsStart([]));
    }

    [Fact]
    public void Clicks_and_the_held_key_follow_the_settings_also_when_the_add_on_has_old_ones()
    {
        using var t = new TempDir(); var before = AppSettings.Folder; AppSettings.Folder = t.Path;
        try
        {
            var o = BrowserOptions.Read(); Assert.True(o.Clicks); Assert.Equal("Alt", o.Key); Assert.Contains("mkv", o.Types); // no file yet
            BrowserRequest Click(params string[] held) => new() { Click = true, Held = held }; Assert.Null(o.WhyNot(Click())); Assert.Contains("Alt", o.WhyNot(Click("Alt"))); Assert.Null(o.WhyNot(Click("Ctrl")));
            new AppSettings { BrowserClicks = false, BrowserClickTypes = "*.MKV, .iso;mkv  <x> verylongextension", BrowserHoldKey = "Shift" }.Save(); o = BrowserOptions.Read();
            Assert.Equal(["mkv", "iso"], o.Types); Assert.Contains("left to the browser", o.WhyNot(Click())); Assert.Null(o.WhyNot(new() { Held = ["Alt"] })); Assert.Contains("Shift", o.WhyNot(new() { Held = ["Shift"] })); // a download the browser began isn't a click
            t.File("settings.json", "{broken"); Assert.True(BrowserOptions.Read().Clicks); Assert.Equal(["settings.json"], WebFolderTests.Files(t.Path)); // only read
            t.File("settings.json", """{"BrowserHoldKey":"Hyper","BrowserClicks":"yes"}"""); Assert.Equal((true, "Alt"), (BrowserOptions.Read().Clicks, BrowserOptions.Read().Key));
        }
        finally { AppSettings.Folder = before; }
    }

    // ------------------------------------------------------------------ is it the same file

    [Fact]
    public void Only_the_same_file_is_taken()
    {
        using var s = new WebServerFixture(); s.Add("a.bin", new byte[500]).Add("b c.zip", "zip");
        var (file, _) = Offer(s, "/a.bin?token=1&x=%20", 500).Look(default); Assert.Equal((s.Root + "/a.bin?token=1&x=%20", "from browser.bin", 500L), (file.Url, file.Name, file.Size));
        Assert.Contains("another file", Assert.Throws<IOException>(() => Offer(s, "/a.bin", 499).Look(default)).Message);
        Assert.Contains("no longer", Assert.Throws<IOException>(() => Offer(s, "/gone.bin").Look(default)).Message);
        s.Pages["/form"] = "<p>Send the form first</p>"; Assert.Contains("web page", Assert.Throws<IOException>(() => Offer(s, "/form").Look(default)).Message);
        foreach (var bad in new[] { "blob:http://s/1", "data:text/plain,x", "ftp://s/x", "http://name:secret@s/x", "nonsense" }) Assert.Throws<IOException>(() => new BrowserRequest { Url = bad }.Look(default));

        var named = Offer(s, "/b%20c.zip"); named.Name = null; Assert.Equal("b c.zip", named.Look(default).File.Name); s.FileHeaders = "Content-Disposition: attachment; filename=\"real name.zip\"\r\n"; Assert.Equal("real name.zip", named.Look(default).File.Name);
        named.Name = @"..\..\evil.exe"; Assert.Equal("evil.exe", named.Look(default).File.Name);
    }

    [Fact]
    public void Cookies_go_to_their_own_server_and_nowhere_else()
    {
        using var s = new WebServerFixture(); using var other = new WebServerFixture(); s.Add("a.bin", new byte[500]); other.Add("b.bin", new byte[700]); s.NeedsCookie = "id=1; key=2";
        Assert.Contains("web page", Assert.Throws<IOException>(() => Offer(s, "/a.bin").Look(default)).Message); s.Seen.Clear();
        Assert.Equal(500, Offer(s, "/a.bin", 500, "id=1; key=2").Look(default).File.Size); var h = Assert.Single(s.Seen).Headers; Assert.Equal(("Mozilla/5.0 Test", s.Root + "/page"), (h["User-Agent"], h["Referer"]));

        s.Redirects["/go"] = other.Root + "/b.bin"; var (file, _) = Offer(s, "/go", 700, "id=1; key=2").Look(default); Assert.Equal(700, file.Size); Assert.False(Assert.Single(other.Seen).Headers.ContainsKey("Cookie")); // the port differs: another server
        s.Redirects["/round"] = "/round"; Assert.Contains("can't follow", Assert.Throws<IOException>(() => Offer(s, "/round").Look(default)).Message); s.Redirects["/file"] = "file:///C:/x"; Assert.Throws<IOException>(() => Offer(s, "/file").Look(default));
        s.Seen.Clear(); Assert.Throws<IOException>(() => Offer(s, "/a.bin", 500, "id=1; key=2\r\nX-Evil: 1").Look(default)); Assert.False(Assert.Single(s.Seen).Headers.ContainsKey("Cookie")); // refused as a whole
    }

    // ------------------------------------------------------------------ the window

    private static void Window(Action<MainWindow, WebServerFixture, TempDir> test)
    {
        using var t = new TempDir(); using var s = new WebServerFixture(); t.File("here/mine.txt"); t.Dir("to"); for (int i = 0; i < 4; i++) s.Add($"f{i}.bin", WebFolderTests.Bytes(2000 + i, i)); s.NeedsCookie = "id=1";
        Sta.Run(() => { var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false; w.PickDownloadFolderForTest = () => t["to"]; try { test(w, s, t); } finally { w.CloseChoiceForTest = () => "stop"; w.Close(); } });
    }
    private static BrowserAnswer Say(MainWindow w, string question) { var a = w.AnswerAsync(question); Sta.WaitUntil(() => a.IsCompleted, "answer"); return JsonSerializer.Deserialize<BrowserAnswer>(a.Result.Reply, BrowserHost.Json)!; }
    private static string Give(MainWindow w, BrowserRequest r) { var a = Say(w, BrowserHost.Offer + JsonSerializer.Serialize(r, BrowserHost.Json)); Assert.Equal("asking", a.State); return a.Ticket!; }
    private static BrowserAnswer End(MainWindow w, string ticket) { BrowserAnswer? a = null; Sta.WaitUntil(() => (a = Say(w, BrowserHost.HowFar + ticket)).State != "asking", "decided"); return a!; }

    [Fact]
    public void A_download_from_the_browser_is_asked_about_and_comes_into_the_list() => Window((w, s, t) =>
    {
        Assert.Equal("taken", End(w, Give(w, Offer(s, "/f0.bin", 2000, "id=1"))).State); Sta.WaitUntil(() => w.Downloads.Jobs.Count == 1 && w.Downloads.Unfinished == 0, "downloaded"); Assert.Equal(s.Files["/f0.bin"], File.ReadAllBytes(t["to/from browser.bin"])); Assert.True(Native.HasMarkOfTheWeb(t["to/from browser.bin"]));

        var refused = End(w, Give(w, Offer(s, "/f1.bin", 2001))); Assert.Equal("refused", refused.State); Assert.Contains("web page", refused.Why); // not signed in: the browser keeps it
        w.PickDownloadFolderForTest = () => null; Assert.Equal("cancelled", End(w, Give(w, Offer(s, "/f1.bin", 2001, "id=1"))).State);
        w.PickDownloadFolderForTest = () => t["to"]; w.ConflictForTest = _ => (ConflictChoice.Cancel, false); Assert.Equal("cancelled", End(w, Give(w, Offer(s, "/f1.bin", 2001, "id=1"))).State); Assert.Single(w.Downloads.Jobs);
        Assert.Equal("refused", Say(w, BrowserHost.HowFar + "nonsense").State); Assert.Equal("refused", Say(w, BrowserHost.Offer + "{nonsense").State);
    });

    [Fact]
    public void Several_at_once_are_one_question_and_a_file_that_is_taken_twice_is_one_download() => Window((w, s, t) =>
    {
        int asked = 0; w.ConflictForTest = _ => (ConflictChoice.KeepBoth, true); var tickets = new List<string>();
        w.PickDownloadFolderForTest = () => { if (++asked == 1) { for (int i = 1; i < 4; i++) { var r = Offer(s, $"/f{i}.bin", 2000 + i, "id=1"); r.Name = $"f{i}.bin"; tickets.Add(Give(w, r)); if (i == 3) tickets.Add(Give(w, r)); } Sta.DoEvents(600); } return t["to"]; }; // they come while the first question is open
        Assert.Equal("taken", End(w, Give(w, Offer(s, "/f0.bin", 2000, "id=1"))).State); foreach (var id in tickets) Assert.Equal("taken", End(w, id).State);
        Assert.Equal(2, asked); Sta.WaitUntil(() => w.Downloads.Unfinished == 0, "all"); Assert.Equal(["f1.bin", "f2.bin", "f3.bin", "from browser.bin"], WebFolderTests.Files(t["to"]));
    });

    [Fact]
    public void Cookies_are_never_saved_and_after_a_new_start_it_is_said_what_to_do()
    {
        using var quick = new WebFolderTests.Quick(); using var t = new TempDir(); using var s = new WebServerFixture { SlowMs = 20, NeedsCookie = "id=TOPSECRET" }; s.Add("a.bin", WebFolderTests.Bytes(3_000_000)); t.Dir("to");
        var (file, session) = Offer(s, "/a.bin", 3_000_000, "id=TOPSECRET").Look(default); var m = new DownloadManager(); m.Keep(new DownloadStore(t["store"], 1, _ => true)); m.Add([file], t["to"], null, _ => session);
        Assert.True(SpinWait.SpinUntil(() => m.Jobs[0].Done > 300_000, 10_000)); m.Close(); var saved = File.ReadAllText(t["store/1.json"]); Assert.DoesNotContain("TOPSECRET", saved); Assert.Contains("\"FromBrowser\":true", saved);

        var next = new DownloadManager(); next.Keep(new DownloadStore(t["store"], 2, _ => false)); Assert.True(SpinWait.SpinUntil(() => next.Unfinished == 0, 15_000)); Assert.Equal(DownloadState.Failed, next.Jobs[0].State); Assert.EndsWith("Start it again in the browser.", next.Jobs[0].Error); next.Close();
    }

    [Fact]
    public void The_program_of_the_browser_finds_the_window_and_waits_for_the_decision() => Window((w, s, t) =>
    {
        int me = 900_000 + Random.Shared.Next(90_000); var before = CopyLink.OthersForTest; var start = BrowserHost.Start; int started = 0; BrowserHost.Start = () => started++;
        try
        {
            w.AnswerOtherCopies(me); CopyLink.OthersForTest = () => started > 0 ? [me] : []; // none is open at first
            BrowserAnswer Deliver(BrowserRequest r) { var d = Task.Run(() => BrowserHost.Deliver(r, () => { }, default)); Sta.WaitUntil(() => d.IsCompleted, "delivered", 30000); return d.Result; }
            Assert.Equal("taken", Deliver(Offer(s, "/f0.bin", 2000, "id=1")).State); Assert.Equal(1, started); Sta.WaitUntil(() => w.Downloads.Jobs.Count == 1 && w.Downloads.Unfinished == 0, "downloaded"); Assert.Equal(2000, new FileInfo(t["to/from browser.bin"]).Length);
            Assert.Equal("refused", Deliver(Offer(s, "/f1.bin", 5, "id=1")).State); Assert.Equal(1, started);
        }
        finally { CopyLink.OthersForTest = before; BrowserHost.Start = start; }
    });

    // ------------------------------------------------------------------ registration and Settings

    [Fact]
    public void Browsers_are_connected_for_this_user_and_only_our_own_entries_go()
    {
        using var t = new TempDir(); var root = @"Software\Fyltrix.Tests\" + Guid.NewGuid().ToString("N"); var app = t.File("Fyltrix/app-1.0.0/Fyltrix.exe"); var chrome = BrowserLink.Browsers[0];
        try
        {
            var link = new BrowserLink(t["Browser"], app, root); Assert.All(BrowserLink.Browsers, b => Assert.False(link.IsConnected(b))); Assert.False(link.Follow());
            Registry.CurrentUser.CreateSubKey(root + @"\Google\Chrome\NativeMessagingHosts\someone.else").Dispose();
            foreach (var b in BrowserLink.Browsers) { link.Connect(b); Assert.True(link.IsConnected(b)); }
            string Json() => File.ReadAllText(t["Browser/com.fyltrix.downloads.json"]); var json = JsonDocument.Parse(Json()).RootElement; Assert.Equal((app, "stdio", $"chrome-extension://{BrowserLink.AddOnId}/"), (json.GetProperty("path").GetString(), json.GetProperty("type").GetString(), json.GetProperty("allowed_origins")[0].GetString()));
            Assert.Equal(["background.js", "clicks.js", "icon128.png", "icon16.png", "icon48.png", "manifest.json", "popup.html", "popup.js"], WebFolderTests.Files(link.AddOnFolder));

            // the id follows from the key, and the browser lets only this one in
            var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(link.AddOnFolder, "manifest.json"))).RootElement; var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Convert.FromBase64String(manifest.GetProperty("key").GetString()!)))[..32];
            Assert.Equal(BrowserLink.AddOnId, string.Concat(hash.Select(c => (char)('a' + Convert.ToInt32(c.ToString(), 16)))));

            var updated = new BrowserLink(t["Browser"], t.File("Fyltrix/app-1.0.1/Fyltrix.exe"), root); Assert.True(updated.Follow()); Assert.Contains("app-1.0.1", Json());
            Assert.False(new BrowserLink(t["Browser"], t.File("elsewhere/Fyltrix.exe"), root).Follow()); Assert.Contains("app-1.0.1", Json()); // a copy tried out beside it takes nothing
            var tried = new BrowserLink(t["Browser"], t["elsewhere/Fyltrix.exe"], root); tried.Connect(chrome); Assert.True(updated.Follow()); Assert.Contains("app-1.0.1", Json()); // the installed one takes it over from a copy that was only tried out
            foreach (var b in BrowserLink.Browsers) { link.Disconnect(b); Assert.False(link.IsConnected(b)); }
            using var left = Registry.CurrentUser.OpenSubKey(root + @"\Google\Chrome\NativeMessagingHosts"); Assert.Equal(["someone.else"], left!.GetSubKeyNames()); Assert.Null(Registry.CurrentUser.OpenSubKey(root + @"\Microsoft\Edge\NativeMessagingHosts"));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(root, false); }
    }

    [Fact]
    public void Settings_connects_and_disconnects_a_browser()
    {
        using var t = new TempDir(); t.File("a.txt"); var root = @"Software\Fyltrix.Tests\" + Guid.NewGuid().ToString("N");
        try
        {
            Sta.Run(() =>
            {
                var w = MainWindowUiTests.OpenWindow(t, t.Path); w.Settings.ConfirmCloseTabs = false; var link = w.BrowserLink = new BrowserLink(t["Browser"], @"C:\f\Fyltrix.exe", root);
                try
                {
                    var page = w.OpenSettings("Downloads"); Sta.DoEvents(100); Assert.Equal(["Google Chrome", "Microsoft Edge", "Brave"], page.BrowserRows.Keys); var copied = new List<string>(); var started = new List<string>(); page.CopyForTest = copied.Add; page.StartForTest = started.Add;
                    static void Press(System.Windows.Controls.Button x) => x.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    foreach (var b in BrowserLink.Browsers.Where(BrowserLink.IsInstalled))
                    {
                        var row = page.BrowserRows[b.Name]; Assert.Equal("Not connected", row.State.Text); Assert.False(row.Steps.IsVisible); Press(row.Switch); Assert.True(link.IsConnected(b)); Assert.Equal("Disconnect", row.Switch.Content);
                        Assert.Contains("isn't in the browser yet", row.State.Text); Assert.True(row.Steps.IsVisible); copied.Clear(); Press(row.Open); Press(row.CopyFolder); Assert.Equal([b.AddOnsPage, link.AddOnFolder], copied); Assert.Equal(b.Exe, Path.GetFileName(started[^1]).ToLowerInvariant()); Assert.True(File.Exists(Path.Combine(link.AddOnFolder, "manifest.json")));
                        Sta.Render(w, "settings-browser-steps");
                        BrowserLink.Heard("Not A Brand, " + b.Brand, "1.0", root); Sta.WaitUntil(() => row.State.Text.StartsWith("Works with add-on 1.0. For " + BrowserLink.Newest), "an old one"); Assert.False(row.Steps.IsVisible);
                        BrowserLink.Heard("Not A Brand, " + b.Brand, BrowserLink.Newest, root); Sta.WaitUntil(() => row.State.Text == $"Works (add-on {BrowserLink.Newest})", "seen by itself"); Assert.False(row.Steps.IsVisible);
                    }
                    Assert.Empty(page.UnsavedChanges);
                    foreach (var b in BrowserLink.Browsers.Where(BrowserLink.IsInstalled)) { Press(page.BrowserRows[b.Name].Switch); Assert.False(link.IsConnected(b)); BrowserLink.Heard(b.Brand, "1.1", root); Assert.Null(link.AddOnIn(b)); }
                }
                finally { w.Close(); }
            });
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(root, false); }
    }
}
