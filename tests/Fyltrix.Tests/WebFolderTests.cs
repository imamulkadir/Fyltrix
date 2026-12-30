using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.Core.Web;
using Fyltrix.Preview;
using Fyltrix.UI;

namespace Fyltrix.Tests;

/// <summary>Web servers that list their files, as folders: reading the lists, downloading, playing, and what the window offers.</summary>
[Collection("UI")]
public sealed class WebFolderTests
{
    private static string Show(IEnumerable<WebEntry>? entries) => entries == null ? "none"
        : string.Join("\n", entries.Select(e => $"{e.Name}{(e.IsDirectory ? "/" : "")} {e.Size} {(e.Modified == DateTime.MinValue ? "-" : e.Modified.ToString("yyyy-MM-dd HH:mm"))} {e.Url}"));
    private static string Parsed(string page, string html) => Show(WebFolder.Parse(new Uri(page), html));

    // ------------------------------------------------------------------ addresses

    [Theory]
    [InlineData("http://10.0.0.1/", "http://10.0.0.1")]
    [InlineData(" \"http://10.0.0.1/A b/ü/\" ", "http://10.0.0.1/A%20b/%C3%BC")]
    [InlineData("https://name:secret@files.example:8443/x/?C=N#top", "https://files.example:8443/x")]
    [InlineData("10.0.0.1/Films", "http://10.0.0.1/Films")]
    [InlineData("10.0.0.1:81", "http://10.0.0.1:81")]
    [InlineData("HTTP://Server/a/../b", "http://server/b")]
    [InlineData("ftp.example.com/", "http://ftp.example.com")] [InlineData("ftp.example.com", "http://ftp.example.com")] [InlineData("example.com/Films/", "http://example.com/Films")] [InlineData("ftp.example.com:8080/a b", "http://ftp.example.com:8080/a%20b")]
    [InlineData("report.txt", null)] [InlineData("my.long.name with space", null)] [InlineData(@"a.b.c\d", null)] [InlineData("..", null)] [InlineData("a/b", null)] [InlineData("ftp://10.0.0.1/", null)] [InlineData(@"C:\http", null)] [InlineData("http://", null)] [InlineData("1.2.3", null)] [InlineData("", null)]
    public void Addresses_are_read_as_they_are_pasted(string text, string? path)
    {
        Assert.Equal(path != null, WebFolder.TryParse(text, out var found));
        if (path != null) { Assert.Equal(path, found); Assert.Equal(path, FolderView.NormalizePath(text)); Assert.True(FolderView.Exists(found)); }
    }

    [Fact]
    public void Names_parents_and_parts_are_those_of_the_folders()
    {
        const string deep = "http://10.0.0.1:81/Films/Old%20%26%20new%20%23%201";
        Assert.Equal("Old & new # 1", WebFolder.Name(deep)); Assert.Equal("10.0.0.1:81", WebFolder.Name("http://10.0.0.1:81"));
        Assert.Equal("http://10.0.0.1:81/Films", WebFolder.Parent(deep)); Assert.Equal("http://10.0.0.1:81", WebFolder.Parent("http://10.0.0.1:81/Films")); Assert.Null(WebFolder.Parent("http://10.0.0.1:81"));
        Assert.Equal(["10.0.0.1:81", "Films", "Old & new # 1"], MainWindow.CrumbsFor(deep, _ => null).Select(c => c.Name));
        Assert.True(WebFolder.LooksLikeFile("http://s/a/film.mkv")); Assert.False(WebFolder.LooksLikeFile("http://s/a/Season.2024")); Assert.False(WebFolder.LooksLikeFile("http://s/index.php")); Assert.False(WebFolder.LooksLikeFile("http://files.example.org"));
        Assert.True(AppSettings.SameFolder(deep, deep)); Assert.Equal(deep, AppSettings.ViewKey(deep));
    }

    [Fact]
    public void The_reason_a_certificate_is_refused_is_said()
    {
        using var key = System.Security.Cryptography.RSA.Create(2048); var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=x", key, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        string Says(int from, int to, System.Net.Security.SslPolicyErrors e) { using var c = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(from), DateTimeOffset.Now.AddDays(to)); return WebFolder.WhatIsWrong(c, e); }
        const System.Net.Security.SslPolicyErrors chain = System.Net.Security.SslPolicyErrors.RemoteCertificateChainErrors, name = System.Net.Security.SslPolicyErrors.RemoteCertificateNameMismatch;
        Assert.StartsWith("its certificate expired on", Says(-9, -1, chain)); Assert.Contains("clock", Says(1, 9, chain)); Assert.Contains("another server", Says(-1, 9, name)); Assert.StartsWith("nobody", Says(-1, 9, chain));
    }

    [Fact]
    public void A_server_without_a_valid_certificate_opens_only_when_the_user_says_so_and_only_that_one()
    {
        using var t = new TempDir(); using var s = new WebServerFixture(secure: true); s.Add("a.txt", "hello"); t.File("here/mine.txt");
        try
        {
            var bad = Assert.Throws<BadCertificateException>(() => WebFolder.List(s.Root, default)); Assert.Equal("localhost", bad.Host); Assert.StartsWith("its certificate expired on", bad.Why);
            Sta.Run(() =>
            {
                var w = MainWindowUiTests.OpenWindow(t, t["here"]); w.Settings.ConfirmCloseTabs = false; var asked = new List<string>(); bool answer = false; w.AcceptCertificateForTest = q => { asked.Add(q); return answer; };
                try
                {
                    var v = w.View!; v.Navigate(s.Root); Sta.WaitUntil(() => v.LoadError != null, "refused"); Assert.Contains("'localhost' can't prove", Assert.Single(asked)); Assert.Contains("expired", v.EmptyTextForTest); Assert.Empty(v.Items);
                    Sta.DoEvents(300); Assert.Single(asked); // not again and again
                    answer = true; w.RefreshActiveForTest(); Sta.WaitUntil(() => v.Items.Count == 1, "opened"); Assert.Equal(2, asked.Count); w.RefreshActiveForTest(); Sta.DoEvents(300); Assert.Equal(2, asked.Count); Assert.Null(v.LoadError);
                    w.DropWeb([new(s.Root + "/a.txt", "a.txt", false, 5, default)], t.Dir("to")); Sta.WaitUntil(() => File.Exists(t["to/a.txt"]), "downloads work, too");

                    s.UseCertificate(-9, -2); answer = false; w.RefreshActiveForTest(); Sta.WaitUntil(() => v.LoadError != null, "another certificate"); Assert.Equal(3, asked.Count); // what was accepted was the other one
                }
                finally { w.CloseChoiceForTest = () => "stop"; w.Close(); }
            });
        }
        finally { WebFolder.ForgetAccepted(); }
        Assert.Throws<BadCertificateException>(() => WebFolder.List(s.Root, default));
    }

    // ------------------------------------------------------------------ the pages of different servers

    [Fact]
    public void Lists_of_nginx_and_apache()
    {
        Assert.Equal("""
            A & B/ -1 2026-07-03 16:06 http://s/x/A%20%26%20B
            a very long name that the server has cut off here.iso 1234567 2020-10-15 08:20 http://s/x/a%20very%20long%20name%20that%20the%20server%20has%20cut%20off%20here.iso
            """.ReplaceLineEndings("\n"), Parsed("http://s/x/", """
            <html><head><title>Index of /x/</title></head><body><h1>Index of /x/</h1><hr><pre><a href="../">../</a>
            <a href="A%20%26%20B/">A &amp; B/</a>        03-Jul-2026 16:06       -
            <a href="a%20very%20long%20name%20that%20the%20server%20has%20cut%20off%20here.iso">a very long name that the server has cut off h..&gt;</a> 15-Oct-2020 08:20   1234567
            </pre></body></html>
            """));
        Assert.Equal("notes.txt 14336 2024-05-06 07:08 http://s/x/notes.txt\nold/ -1 2024-01-02 03:04 http://s/x/old", Parsed("http://s/x/", """
            <title>Index of /x</title><table><tr><th><a href="?C=N;O=D">Name</a></th></tr><tr><td><a href="/">Parent Directory</a></td><td>&nbsp;</td><td>  - </td></tr>
            <tr><td><img src="/icons/text.gif" alt="[TXT]"></td><td><a href="notes.txt">notes.txt</a></td><td align="right">2024-05-06 07:08  </td><td align="right"> 14K</td></tr>
            <tr><td><a href='old/'>old/</a></td><td>2024-01-02 03:04  </td><td>  - </td></tr></table>
            """));
    }

    [Fact]
    public void Lists_with_a_theme_h5ai_and_windows()
    {
        Assert.Equal("Films/ -1 2026-12-07 02:41 http://s/Films\n001 Welcome.mp4 14889779 2020-10-16 00:46 http://s/001%20Welcome.mp4", Parsed("http://s/", """
            <title>FILES</title><script>var x = '<a href="no.txt">no.txt</a>';</script><!-- <a href="old.txt">old.txt</a> --><tbody>
            <tr><td class="link"><a href="Films/" title="Films">Films/</a></td><td class="size">-</td><td class="date">2026-Dec-07 02:41</td></tr>
            <tr><td class="link"><a href="001%20Welcome.mp4" title="001 Welcome.mp4">001 Welcome.mp4</a></td><td class="size">14.2 MiB</td><td class="date">2020-Oct-16 00:46</td></tr>
            """));
        Assert.Equal("(1960-1994)/ -1 2026-04-10 22:55 http://s/F/English%20Movies/%281960-1994%29\nA.1997.mkv 1019932672 2022-05-26 23:14 http://s/F/English%20Movies/A.1997.mkv", Parsed("http://s/F/English%20Movies/", """
            <title>index - powered by h5ai v0.29.0 (https://larsjung.de/h5ai/)</title><a href="https://larsjung.de/h5ai/">h5ai</a><table>
            <tr><td><a href="..">Parent Directory</a></td></tr>
            <tr><td><img src="/_h5ai/folder.png" alt="folder"/></td><td class="fb-n"><a href="/F/English%20Movies/%281960-1994%29/">(1960-1994)</a></td><td class="fb-d">2026-04-10 22:55</td><td class="fb-s"></td></tr>
            <tr><td><img src="/_h5ai/file.png" alt="file"/></td><td class="fb-n"><a href="/F/English%20Movies/A.1997.mkv">A.1997.mkv</a></td><td class="fb-d">2022-05-26 23:14</td><td class="fb-s">996028 KB</td></tr></table>
            """));
        Assert.Equal("Films/ -1 2015-10-15 18:46 http://s/pub/Films\na.zip 1234 2015-10-16 09:05 http://s/pub/a.zip", Parsed("http://s/pub/", """
            <head><title>s - /pub/</title></head><H1>s - /pub/</H1><hr><pre><A HREF="/">[To Parent Directory]</A><br><br>
            10/15/2015  6:46 PM        &lt;dir&gt; <A HREF="/pub/Films/">Films</A><br> 10/16/2015  9:05 AM         1234 <A HREF="/pub/a.zip">a.zip</A><br></pre><hr>
            """));
    }

    [Fact]
    public void A_start_page_gives_the_folders_it_leads_to_and_other_pages_nothing()
    {
        const string start = """
            <title>Films</title><link href="css/style.css"><a href="index.html">Home</a><a href="#">Movies</a>
            <a href="http://172.16.50.7/FLIX-7/English%20Movies/">Movies</a><a href="http://172.16.50.12/FLIX-12/TV/"><b>TV</b></a><a href="http://172.16.50.7/FLIX-7/English%20Movies/">again</a>
            <a href="https://www.example.com/channel/">Elsewhere</a><a href="mailto:a@b.c">mail</a><a href="javascript:void(0)">x</a>
            """;
        Assert.Equal("English Movies/ -1 - http://172.16.50.7/FLIX-7/English%20Movies\nTV/ -1 - http://172.16.50.12/FLIX-12/TV", Parsed("http://172.16.50.7/", start));
        Assert.Equal("none", Parsed("http://www.example.org/", start)); // a page of the internet doesn't lead into the user's network
        // websites, whose links look like folders or are named like their addresses
        Assert.Equal("none", Parsed("https://www.youtube.com/", "<title>YouTube</title><a href='https://www.youtube.com/about/'>About</a><a href='/about/press/'>Press</a><a href='/creators/'>Creators</a><a href='/ads/'>Advertise</a><a href='/t/terms'>Terms</a>"));
        Assert.Equal("none", Parsed("https://a.example/", "<title>Blog</title><a href='about/'>about</a><a href='posts/'>posts</a><a href='../'>../</a>"));
        Assert.Equal("none", Parsed("https://code.example/me/app/", "<title>me/app</title><a href='/login'>Sign in</a><a href='/features'>Features</a><a href='src/'>src</a> 2026-01-02 03:04<a href='readme.md'>readme.md</a> 2026-01-02 03:04"));
        Assert.Equal("", Parsed("http://s/x/", "<title>FILES</title><a href='?C=N'>Name</a><a href='../'>Parent directory/</a>")); // an empty folder of a server with a theme
        Assert.Equal("none", Parsed("http://s/", "<p>Hello <a href='about.html'>About us</a></p>"));
        Assert.Equal("", Parsed("http://s/x/", "<title>Index of /x/</title><a href='../'>../</a>")); // an empty folder
    }

    [Fact]
    public void Nothing_but_what_is_directly_inside_is_taken_as_inside() =>
        Assert.Equal("ok.txt -1 - http://s/x/ok.txt", Parsed("http://s/x/", "<title>Index of /x/</title><a href='ok.txt'>ok.txt</a><a href='a/b.txt'>b</a><a href='../c.txt'>c</a><a href='http://other/x/d.txt'>d</a><a href='//other/x/e'>e</a><a href='..%2Ff.txt/../g/h'>h</a>"));

    [Theory]
    [InlineData("a:b?.txt", "a_b_.txt")] [InlineData("../../evil.exe", ".._.._evil.exe")] [InlineData(@"..\x", ".._x")] [InlineData("CON.txt", "_CON.txt")] [InlineData("com1", "_com1")]
    [InlineData("name. .", "name")] [InlineData("..", "_")] [InlineData("film\u202egpj.exe", "film_gpj.exe")] [InlineData("Ünï 日本.mkv", "Ünï 日本.mkv")]
    public void Names_from_a_server_stay_in_the_folder_and_are_possible(string name, string safe) => Assert.Equal(safe, WebDownload.SafeName(name));

    // ------------------------------------------------------------------ downloading

    internal sealed class Quick : IDisposable
    {
        private readonly TimeSpan _silence = WebDownload.Silence, _retry = WebDownload.BeforeRetry, _timeout = WebFolder.Timeout;
        internal Quick() { WebDownload.Silence = TimeSpan.FromSeconds(1.5); WebDownload.BeforeRetry = TimeSpan.FromMilliseconds(20); WebFolder.Timeout = TimeSpan.FromSeconds(1.5); }
        public void Dispose() { (WebDownload.Silence, WebDownload.BeforeRetry, WebFolder.Timeout) = (_silence, _retry, _timeout); }
    }

    internal static byte[] Bytes(int count, int seed = 1) { var b = new byte[count]; new Random(seed).NextBytes(b); return b; }
    /// <summary>Downloads from a folder and waits for the end.</summary>
    private static List<DownloadJob> Get(WebServerFixture s, string folder, string target, params string[] names) =>
        Get(WebFolder.List(s.Root + folder, default).Where(e => names.Length == 0 || names.Contains(e.Name)), target);
    private static List<DownloadJob> Get(IEnumerable<WebEntry> entries, string target)
    {
        var m = new DownloadManager(); m.Add(entries, target); Assert.True(SpinWait.SpinUntil(() => m.Unfinished == 0, 30_000), "finished"); return m.Jobs;
    }
    private static string[] Errors(List<DownloadJob> jobs) => jobs.Where(j => j.Error != null).Select(j => j.Source.Name + ": " + j.Error).ToArray();
    internal static string[] Files(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f)).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void Files_and_whole_folders_arrive_as_they_are_and_replace_nothing()
    {
        using var t = new TempDir(); using var s = new WebServerFixture(); var film = Bytes(3_000_000); var target = t.Dir("to");
        s.Add("x/film 1.mkv", film).Add("x/Series/S 1/a#1.txt", "one").Add("x/Series/S 1/b%.txt", "two").Add("x/Series/c.txt", "three").Add("x/empty.txt", "");
        t.File("to/film 1.mkv", "mine");
        var r = Get(s, "/x", target);
        Assert.Empty(Errors(r)); Assert.Equal((5, 3_000_011L), (r.Sum(j => j.FilesDone), r.Sum(j => j.Done))); Assert.All(r, j => Assert.Equal(j.Total, j.Done));
        Assert.Equal([@"Series\S 1\a#1.txt", @"Series\S 1\b%.txt", @"Series\c.txt", "empty.txt", "film 1 (2).mkv", "film 1.mkv"], Files(target));
        Assert.Equal("mine", File.ReadAllText(t["to/film 1.mkv"])); Assert.Equal(film, File.ReadAllBytes(t["to/film 1 (2).mkv"])); Assert.Equal("two", File.ReadAllText(t["to/Series/S 1/b%.txt"]));
        Assert.Equal(["Series", "empty.txt", "film 1 (2).mkv"], r.Select(j => Path.GetFileName(j.Target)).Order(StringComparer.Ordinal));
        Assert.Equal(WebServerFixture.Modified, File.GetLastWriteTimeUtc(t["to/film 1 (2).mkv"])); Assert.True(Native.HasMarkOfTheWeb(t["to/film 1 (2).mkv"]));
        Assert.Contains("Series (2)", Get(s, "/x", target, "Series").Select(j => Path.GetFileName(j.Target)));
    }

    [Fact]
    public void A_broken_connection_goes_on_where_it_stopped()
    {
        using var quick = new Quick(); using var t = new TempDir(); using var s = new WebServerFixture(); var film = Bytes(2_000_000); s.Add("film.mkv", film);
        s.BreakAfter.Enqueue(700_000); s.BreakAfter.Enqueue(300_000);
        var r = Get(s, "", t.Dir("to")); Assert.Empty(Errors(r)); Assert.Equal(film, File.ReadAllBytes(t["to/film.mkv"]));
        Assert.Contains(s.Requests, q => q.EndsWith("bytes=700000-")); Assert.Contains(s.Requests, q => q.EndsWith("bytes=1000000-"));

        s.Ranges = false; s.BreakAfter.Enqueue(700_000); // it can't go on: from the start
        r = Get(s, "", t.Dir("to2")); Assert.Empty(Errors(r)); Assert.Equal(film, File.ReadAllBytes(t["to2/film.mkv"]));
    }

    [Fact]
    public void A_file_that_changed_meanwhile_is_not_put_together_from_two()
    {
        using var quick = new Quick(); using var t = new TempDir(); using var s = new WebServerFixture(); var later = Bytes(2_000_000, 2); s.Add("film.mkv", Bytes(2_000_000)); s.SlowMs = 5; s.BreakAfter.Enqueue(1_000_000);
        var got = Task.Run(() => Get(s, "", t.Dir("to")));
        SpinWait.SpinUntil(() => s.Requests.Count >= 2, 5000); s.Files["/film.mkv"] = later; s.Tag = "\"two\"";
        Assert.Empty(Errors(got.Result)); Assert.Equal(later, File.ReadAllBytes(t["to/film.mkv"]));
    }

    [Fact]
    public void What_goes_wrong_is_said_and_leaves_no_half_files()
    {
        using var quick = new Quick(); using var t = new TempDir(); using var s = new WebServerFixture(); s.Add("a/film.mkv", Bytes(1_000_000)).Add("a/notes.txt", "fine"); var target = t.Dir("to");
        s.AlwaysBreak = "/a/film.mkv";
        var r = Get(s, "/a", target); Assert.StartsWith("film.mkv: The connection", Assert.Single(Errors(r))); s.AlwaysBreak = null; r[0].Forget(); Assert.Equal(["notes.txt"], Files(target)); // the others still arrive

        s.Pages["/a/film.mkv"] = "<p>Please sign in</p>";
        Assert.Contains("web page instead", Assert.Single(Errors(Get(s, "/a", target, "film.mkv"))));
        Assert.Contains("too large", Assert.Throws<IOException>(() => WebDownload.Fetch(s.Root + "/a/notes.txt", target, "n.txt", 3, null, default)).Message);
        var list = WebFolder.List(s.Root + "/a", default); s.Status = 404;
        Assert.All(Errors(Get(list, target)), e => Assert.EndsWith("no longer on the server.", e));
        Assert.Contains("password", Assert.Throws<IOException>(() => { s.Status = 401; WebFolder.List(s.Root, default); }).Message);
        s.Status = 0; s.Silent = true;
        Assert.Contains("in time", Assert.Throws<IOException>(() => WebFolder.List(s.Root, default)).Message);
        Assert.Equal(["notes.txt"], Files(target));
        WebFolder.Timeout = TimeSpan.FromSeconds(15); // Windows tries a closed port for seconds
        s.Dispose(); Assert.Contains("can't be reached", Assert.Throws<IOException>(() => WebFolder.List("http://127.0.0.1:1", default)).Message);
    }

    // ------------------------------------------------------------------ the window

    private static void Window(Action<MainWindow, WebServerFixture, TempDir, MemoryFileClipboard> test, Action<AppSettings>? settings = null)
    {
        using var t = new TempDir(); using var s = new WebServerFixture(); t.File("here/mine.txt", "mine");
        s.Add("Films/One/one.mkv", Bytes(2000)).Add("Films/a & b.txt", "hello").Add("Films/two.mkv", Bytes(3000)).Add("Films/Two words/x.txt", "x");
        Sta.Run(() =>
        {
            var before = MainWindow.ClipboardFactory; var clipboard = new MemoryFileClipboard(); MainWindow.ClipboardFactory = () => clipboard; t.Dir("Downloads");
            var w = MainWindowUiTests.OpenWindow(t, t["here"], settings); w.Settings.ConfirmCloseTabs = false; w.PickDownloadFolderForTest = () => t["Downloads"];
            try { test(w, s, t, clipboard); }
            finally { OpeningApp.PlayerForTest = null; w.CloseChoiceForTest = () => "stop"; w.Close(); MainWindow.ClipboardFactory = before; }
        });
    }
    private static void Go(MainWindow w, string path, int items) { w.View!.Navigate(path); Sta.WaitUntil(() => w.View.CurrentPath == path && w.View.StartupListingReady && w.View.Items.Count == items, "list of " + path); }
    private static void Select(MainWindow w, params string[] names) { w.View!.List.SelectedItems.Clear(); foreach (var i in w.View.Items.Where(i => names.Contains(i.Name))) w.View.List.SelectedItems.Add(i); Assert.Equal(names.Length, w.View.SelectedItems.Count); }
    private static List<string> Commands(ContextMenu menu) => MainWindowUiTests.AllItems(menu).Select(CommandId.Of).OfType<string>().ToList();

    [Fact]
    public void An_address_opens_as_a_folder_and_leads_on_like_any_other() => Window((w, s, t, _) =>
    {
        w.EditAddress(); w.AddressBox.Text = s.Root + "/Films/";
        w.AddressBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });
        var v = w.View!; Sta.WaitUntil(() => v.Items.Count == 4, "list");
        Assert.Equal(["One", "Two words", "a & b.txt", "two.mkv"], v.Items.Select(i => i.Name)); Assert.Equal("Films", v.Title); Assert.True(v.IsWeb); Assert.False(v.CanModify);
        Assert.Equal([s.Root["http://".Length..], "Films"], MainWindow.CrumbsFor(v.CurrentPath, _ => null).Select(c => c.Name));
        Sta.Render(w, "web-folder");
        w.OpenItem(v, v.Items.First(i => i.Name == "Two words")); Sta.WaitUntil(() => v.Title == "Two words" && v.Items.Count == 1, "folder"); Assert.Equal(s.Root + "/Films/Two%20words", v.CurrentPath);
        v.GoUp(); Sta.WaitUntil(() => v.Items.Count == 4 && v.SelectedItems.Count == 1, "up"); Assert.Equal("Two words", v.SelectedItems[0].Name);
        v.GoUp(); Sta.WaitUntil(() => v.Title.StartsWith("127.") && v.Items.Count == 1, "server"); v.GoUp(); Assert.True(v.IsThisPC);
        v.GoBack(); Sta.WaitUntil(() => v.Title.StartsWith("127.") && v.Items.Count == 1, "back");

        // the address of a file: its folder, with the file selected
        w.EditAddress(); w.AddressBox.Text = s.Root + "/Films/two.mkv";
        w.AddressBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });
        Sta.WaitUntil(() => v.SelectedItems.Count == 1 && v.SelectedItems[0].Name == "two.mkv", "file");

        // a website, or a server of a kind that isn't supported: the folder shown stays, with the reason
        s.Pages["/site/"] = "<title>Site</title><a href='/site/about/'>About us</a><a href='/site/press/'>Press</a>".Replace("/site/", "https://www.example.com/");
        foreach (var (typed, says) in new[] { (s.Root + "/site/", "is a website"), ("sftp://files.example/", "aren't supported yet"), ("ftp://10.0.0.1/x", "aren't supported yet") })
        {
            w.EditAddress(); w.AddressBox.Text = typed;
            w.AddressBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });
            Sta.WaitUntil(() => w.OperationStatusForTest.Contains(says), typed); Assert.Equal((s.Root + "/Films", 4), (v.CurrentPath, v.Items.Count));
        }

        var listed = MainWindow.ListFolders(s.Root + "/Films", false, default); Sta.WaitUntil(() => listed.IsCompleted, "crumb menu"); Assert.Equal(["One", "Two words"], listed.Result.Select(f => f.Name));
    });

    [Fact]
    public void Only_what_works_there_is_offered() => Window((w, s, t, clipboard) =>
    {
        Go(w, s.Root + "/Films", 4); var v = w.View!; OpeningApp.PlayerForTest = _ => ("VLC", @"C:\vlc.exe");
        Select(w, "two.mkv"); Assert.Equal(["open", "quick-view", "download", "copy", "copy-path"], Commands(w.BuildContextMenu(v, v.SelectedItems)));
        Assert.Equal("Play in VLC", MainWindowUiTests.AllItems(w.BuildContextMenu(v, v.SelectedItems)).First().Header);
        OpeningApp.PlayerForTest = _ => null;
        Select(w, "a & b.txt"); Assert.Equal(["open", "quick-view", "download", "copy", "copy-path"], Commands(w.BuildContextMenu(v, v.SelectedItems)));
        Select(w, "One"); Assert.Equal(["open", "open-new-tab", "download", "copy", "copy-path", "favourite-add"], Commands(w.BuildContextMenu(v, v.SelectedItems)));
        Select(w, "One", "two.mkv"); Assert.Equal(["download", "copy", "copy-path"], Commands(w.BuildContextMenu(v, v.SelectedItems)));
        var can = w.Availability(executing: true); Assert.True(can.Copy); Assert.False(can.Cut || can.Rename || can.Delete || can.Paste || can.New || can.Compare);
        v.List.SelectedItems.Clear(); Assert.Equal(["refresh", "open-browser", "copy-folder-path", "favourite-add-folder"], Commands(w.BuildContextMenu(v, v.SelectedItems)));

        v.StartSearch("one"); Assert.False(v.IsSearchResults); Assert.Contains("isn't supported", w.OperationStatusForTest);
        v.SetFilter("two"); Assert.Equal(2, v.List.Items.Count); v.SetFilter("");
        w.FavouriteButton!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Assert.True(w.IsFavourite(s.Root + "/Films")); Assert.Contains("Added 'Films'", w.OperationStatusForTest);
        Assert.DoesNotContain(s.Root + "/Films", w.Settings.RecentFolders);
    });

    [Fact]
    public void Downloads_come_from_the_menu_from_copy_and_paste_and_from_dragging() => Window((w, s, t, clipboard) =>
    {
        Go(w, s.Root + "/Films", 4); var v = w.View!;
        Select(w, "a & b.txt", "One"); MainWindowUiTests.Click(MainWindowUiTests.Item(w.BuildContextMenu(v, v.SelectedItems), "Download 2 items…"));
        Sta.WaitUntil(() => w.Downloads.Jobs.Count == 2 && w.Downloads.Unfinished == 0 && w.OperationStatusForTest.StartsWith("Downloaded '"), "download"); Assert.Equal(["One\\one.mkv", "a & b.txt"], Files(t["Downloads"]));
        w.PickDownloadFolderForTest = () => t.Dir("chosen"); Select(w, "a & b.txt"); MainWindowUiTests.Click(MainWindowUiTests.Item(w.BuildContextMenu(v, v.SelectedItems), "Download…"));
        Sta.WaitUntil(() => File.Exists(t["chosen/a & b.txt"]), "download to");

        Select(w, "two.mkv"); MainWindowUiTests.Click(MainWindowUiTests.Item(w.BuildContextMenu(v, v.SelectedItems), "Copy")); Assert.Equal(s.Root + "/Films/two.mkv", clipboard.Data!.GetData(DataFormats.UnicodeText));
        Go(w, t["here"], 1); w.RefreshClipboardState(); Sta.WaitUntil(() => w.Availability().Paste, "paste possible");
        MainWindowUiTests.Action(w.BuildContextMenu(v, v.SelectedItems), "Paste").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Sta.WaitUntil(() => v.SelectedItems.Count == 1 && v.SelectedItems[0].Name == "two.mkv", "pasted and selected"); Assert.Equal(3000, new FileInfo(t["here/two.mkv"]).Length);

        DragEventArgs Drag(RoutedEvent e) { var a = (DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs), BindingFlags.NonPublic | BindingFlags.Instance, null, [WebItems.Data([FileItem.FromWeb(new(s.Root + "/Films/a%20%26%20b.txt", "a & b.txt", false, 5, default))]), DragDropKeyStates.LeftMouseButton, DragDropEffects.Copy, v.List, new Point(300, 400)], null)!; a.RoutedEvent = e; v.List.RaiseEvent(a); return a; }
        Assert.Equal(DragDropEffects.Copy, Drag(DragDrop.DragOverEvent).Effects); Assert.True(v.DropHereForTest); Drag(DragDrop.DropEvent); Sta.WaitUntil(() => File.Exists(t["here/a & b.txt"]), "dropped");
        Go(w, s.Root + "/Films", 4); Assert.Equal(DragDropEffects.None, Drag(DragDrop.DragOverEvent).Effects);
    });

    [Fact]
    public void Files_open_and_show_from_a_temporary_copy() => Window((w, s, t, _) =>
    {
        Go(w, s.Root + "/Films", 4); var v = w.View!; string? opened = null; w.OpenWebCopyForTest = p => opened = p;
        w.OpenItem(v, v.Items.First(i => i.Name == "a & b.txt")); Sta.WaitUntil(() => opened != null, "opened"); Assert.Equal("a & b.txt", Path.GetFileName(opened)); Assert.Equal("hello", File.ReadAllText(opened!)); Assert.Empty(Files(t["Downloads"]));
        int asked = s.Requests.Count; opened = null; w.OpenItem(v, v.Items.First(i => i.Name == "a & b.txt")); Sta.WaitUntil(() => opened != null, "again"); Assert.Equal(asked, s.Requests.Count); // not fetched twice
        var played = new List<string>(); w.PlayInForTest = (program, address) => played.Add(program + " " + address); OpeningApp.PlayerForTest = ext => ext == ".mkv" ? ("PotPlayer", @"C:\Pot.exe") : null;
        w.OpenItem(v, v.Items.First(i => i.Name == "two.mkv")); Assert.Equal([@"C:\Pot.exe " + s.Root + "/Films/two.mkv"], played); Assert.DoesNotContain(Application.Current.Windows.OfType<QuickViewWindow>(), q => q.Owner == w); // the default player, no preview
        OpeningApp.PlayerForTest = _ => null; w.OpenItem(v, v.Items.First(i => i.Name == "two.mkv")); var player = Application.Current.Windows.OfType<QuickViewWindow>().Single(q => q.Owner == w); Sta.WaitUntil(() => player.Pane.DownloadButton.Visibility == Visibility.Visible, "Download in the player's own window"); player.Close();
    });

    [Fact]
    public void A_slow_or_missing_server_is_said_and_never_shows_the_files_of_the_folder_before()
    {
        using var quick = new Quick();
        Window((w, s, t, _) =>
        {
            var v = w.View!; s.Silent = true; v.Navigate(s.Root + "/Films");
            Sta.WaitUntil(() => v.Items.Count == 0, "emptied"); Assert.Equal("Loading…", v.EmptyTextForTest);
            Sta.WaitUntil(() => v.LoadError != null, "given up"); Assert.Contains("in time", v.EmptyTextForTest);
            s.Silent = false; w.RefreshActiveForTest(); Sta.WaitUntil(() => v.Items.Count == 4, "again"); Assert.Equal("", v.EmptyTextForTest);
            s.Silent = true; v.Navigate(s.Root); Sta.DoEvents(50); v.Navigate(t["here"]); Sta.WaitUntil(() => v.Items.Count == 1 && v.Items[0].Name == "mine.txt", "elsewhere"); s.Silent = false; Sta.DoEvents(300); Assert.Equal("mine.txt", v.Items[0].Name); Assert.Null(v.LoadError);
        });
    }

    // ------------------------------------------------------------------ playing

    /// <summary>Ten seconds of a tone.</summary>
    private static byte[] Tone()
    {
        const int rate = 22050; var ms = new MemoryStream(); using var w = new BinaryWriter(ms); int bytes = rate * 10 * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        for (int i = 0; i < rate * 10; i++) w.Write((short)(Math.Sin(i * .1) * 200));
        w.Flush(); return ms.ToArray();
    }

    [Fact]
    public void The_player_gets_parts_of_the_file_and_only_of_files_the_user_opened()
    {
        using var s = new WebServerFixture(); s.Add("t one.wav", Tone());
        Sta.Run(() =>
        {
            using var h = new PreviewUiTests.Host(); var address = s.Root + "/t%20one.wav";
            h.Pane.Play(address); Sta.WaitUntil(() => h.Eval("String(typeof activeMedia !== 'undefined' && !!activeMedia && !activeMedia.paused)") == "true", "playing", 30000);
            Assert.Contains("00:10", h.ShowAndWaitForText(address).Replace("0:10", "00:10"));
            Assert.Contains(s.Requests, r => r.Contains("bytes=0-")); Assert.DoesNotContain(s.Requests, r => !r.Contains("bytes="));
            Assert.Equal(Visibility.Collapsed, h.Pane.DownloadButton.Visibility); // beside the files the toolbar has it
            string? wanted = null; h.Pane.DownloadRequested += (_, a) => wanted = a; h.Pane.DownloadButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Assert.Equal(address, wanted);
        });
        Assert.Null(WebMedia.AddressOf("/web/99999/x")); Assert.Null(WebMedia.AddressOf("/web/http%3A/x")); Assert.Null(WebMedia.AddressOf("/web/-1/x"));
        s.Ranges = false; s.Add("other.wav", "x"); Assert.Equal(-1, WebMedia.Size(s.Root + "/other.wav"));
    }

    [Fact]
    public void Videos_for_the_windows_player_play_from_the_server_too()
    {
        using var t = new TempDir(); using var s = new WebServerFixture(); MediaFixtures.Avi(t["clip.avi"], frames: 50); s.Add("clip.avi", File.ReadAllBytes(t["clip.avi"]));
        Sta.Run(() =>
        {
            using var h = new PreviewUiTests.Host(); h.Pane.Play(s.Root + "/clip.avi"); var native = h.Pane.NativePlayerForTest;
            Sta.WaitUntil(() => native.IsPlaying, "playing", 20000); Assert.Equal(s.Root + "/clip.avi", native.CurrentPath);
        });
    }
}
