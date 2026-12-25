using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    static class ProbeTests
    {
        static readonly Lazy<X509Certificate2> Certificate = new Lazy<X509Certificate2>(() =>
        {
            using (var key = RSA.Create(2048))
            {
                var request = new CertificateRequest("CN=test.local", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using (var plain = request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1)))
                    return new X509Certificate2(plain.Export(X509ContentType.Pfx, "x"), "x");
            }
        });

        static int visits;

        /// <summary>Runs a server on this computer that behaves like a site or like blocking.</summary>
        static Task<Reach> Against(Func<TcpClient, Task> behave, int bytes = 0, bool trust = true, int limit = 1500) => Serve(behave, port =>
            Probe.TargetAsync(new Target("test.local"), bytes, TimeSpan.FromMilliseconds(limit), CancellationToken.None, IPAddress.Loopback, port, trust ? (s, c, h, e) => true : (RemoteCertificateValidationCallback)null));

        /// <summary>The same with a check that does not give up at once. The second answer is what it wrote for the log.</summary>
        /// <param name="udp">Whether QUIC answers; null: it is not used at all, as when a strategy is chosen.</param>
        static async Task<(Reach, string)> Insist(Func<TcpClient, Task> behave, bool? udp = false, int limit = 1500)
        {
            var said = "";
            Interlocked.Exchange(ref udpVisits, 0);
            var reach = await Serve(behave, port => Probe.InsistAsync(new Target("test.local", "/", 96 * 1024), TimeSpan.FromMilliseconds(limit), TimeSpan.FromMilliseconds(250), t => said += t, CancellationToken.None,
                udp == null ? null : (Func<Target, TimeSpan, Task<bool>>)((t, left) => { Interlocked.Increment(ref udpVisits); return Task.FromResult(udp.Value); }),
                new[] { IPAddress.Loopback, IPAddress.Parse("127.0.0.2") }, port, (s, c, h, e) => true));
            return (reach, said);
        }
        static int udpVisits;

        static async Task<Reach> Serve(Func<TcpClient, Task> behave, Func<int, Task<Reach>> ask)
        {
            Interlocked.Exchange(ref visits, 0);
            var listener = new TcpListener(IPAddress.Any, 0);
            listener.Start();
            var serve = Task.Run(async () =>
            {
                while (true)
                    try
                    {
                        var client = await listener.AcceptTcpClientAsync();
                        Interlocked.Increment(ref visits);
                        _ = AnswerAsync(client, behave);
                    }
                    catch (Exception e) when (e is ObjectDisposedException || e is SocketException || e is InvalidOperationException) { return; }
            });
            try
            {
                return await ask(((IPEndPoint)listener.LocalEndpoint).Port);
            }
            finally { listener.Stop(); }
        }

        static async Task AnswerAsync(TcpClient client, Func<TcpClient, Task> behave)
        {
            using (client)
                try { await behave(client); }
                catch (Exception e) when (e is IOException || e is System.Security.Authentication.AuthenticationException || e is ObjectDisposedException || e is SocketException || e is InvalidOperationException) { }
        }

        static Func<TcpClient, Task> Site(string head, int body, bool hang = false) => async client =>
        {
            using (var secure = new SslStream(client.GetStream()))
            {
                await secure.AuthenticateAsServerAsync(Certificate.Value, false, System.Security.Authentication.SslProtocols.Tls12, false);
                await secure.ReadAsync(new byte[4096], 0, 4096);
                var data = Encoding.ASCII.GetBytes("HTTP/1.1 " + head + "\r\n\r\n" + new string('x', body));
                for (var i = 0; i < data.Length; i += 4000) await secure.WriteAsync(data, i, Math.Min(4000, data.Length - i));
                if (hang) await Task.Delay(4000);
            }
        };

        [Test("an ordinary page: open")]
        public static async Task Open() => Check.Same(Reach.Open, await Against(Site("200 OK", 200000), 96 * 1024));

        [Test("a short redirect and 404: open")]
        public static async Task Short()
        {
            Check.Same(Reach.Open, await Against(Site("301 Moved Permanently", 10), 96 * 1024));
            Check.Same(Reach.Open, await Against(Site("404 Not Found", 10)));
        }

        [Test("stalled after 16 KB: noticed only when downloading")]
        public static async Task Freeze()
        {
            Check.Same(Reach.Stalled, await Against(Site("200 OK", 16000, true), 96 * 1024));
            Check.Same(Reach.Open, await Against(Site("200 OK", 16000, true)));
        }

        [Test("the page is cut off in the middle: not open")]
        public static async Task Cut() => Check.Same(Reach.Stalled, await Against(Site("200 OK", 20000), 96 * 1024));

        [Test("a reset and silence during TLS: blocking")]
        public static async Task Tls()
        {
            Check.Same(Reach.Broken, await Against(async c => { await c.GetStream().ReadAsync(new byte[4096], 0, 4096); c.Client.LingerState = new LingerOption(true, 0); }));
            Check.Same(Reach.Broken, await Against(c => Task.Delay(1500), limit: 400));
        }

        static async Task Reset(TcpClient client)
        {
            await client.GetStream().ReadAsync(new byte[4096], 0, 4096);
            client.Client.LingerState = new LingerOption(true, 0);
        }

        [Test("the first connection is reset, the retry succeeds: open; always reset: blocking after two attempts")]
        public static async Task Again()
        {
            Check.Same(Reach.Open, await Against(c => visits == 1 ? Reset(c) : Site("200 OK", 200000)(c), 96 * 1024));
            Check.Same(2, visits, "attempts");
            Check.Same(Reach.Broken, await Against(Reset));
            Check.Same(2, visits, "attempts");
        }

        [Test("one silent server is not a verdict, another address answers: both when choosing a strategy and when watching over it")]
        public static async Task Silent()
        {
            Func<TcpClient, Task> first = c => visits == 1 ? Task.Delay(1400) : Site("200 OK", 200000)(c);
            Check.Same(Reach.Broken, await Against(first, 96 * 1024, limit: 600), "a single connection");
            foreach (var udp in new bool?[] { null, false })
            {
                var (reach, said) = await Insist(first, udp);
                Check.Same(Reach.Open, reach);
                Check.That(said.Contains("127.0.0.1 молчит") && said.Contains("127.0.0.2 Open"), said);
                Check.Same(udp != null, said.Contains("QUIC"), "QUIC was used");
            }
        }

        [Test("a chosen strategy: TCP is silent, but QUIC answers, as in a browser: open")]
        public static async Task Udp()
        {
            var (reach, said) = await Insist(c => Task.Delay(1400), udp: true);
            Check.Same(Reach.Open, reach);
            Check.That(said.Contains("QUIC Open"), said);
        }

        [Test("a chosen strategy: everything is silent or reset: blocking, and the log tells what was tried")]
        public static async Task Shut()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var (reach, said) = await Insist(c => Task.Delay(1400), limit: 900);
            Check.Same(Reach.Broken, reach);
            Check.Same(3, visits, "connections");
            Check.That(said.Contains("127.0.0.1 Broken") && said.Contains("127.0.0.2 Broken") && said.Contains("QUIC NoConnection"), said);
            Check.That(watch.ElapsedMilliseconds < 1800, "waited " + watch.ElapsedMilliseconds);
            (reach, said) = await Insist(Reset);
            Check.Same(Reach.Broken, reach);
            Check.Same(6, visits, "connections, each address is retried once");
        }

        [Test("a chosen strategy: a site that is fine costs one connection and no notes")]
        public static async Task Fine()
        {
            var (reach, said) = await Insist(Site("200 OK", 200000), udp: true);
            Check.Same(Reach.Open, reach);
            Check.Same("", said);
            Check.Same(1, visits, "connections");
            Check.Same(0, udpVisits, "over QUIC");
        }

        [Test("a provider's stub page instead of TLS: blocking")]
        public static async Task Stub() => Check.Same(Reach.Broken, await Against(async c =>
        {
            var page = Encoding.ASCII.GetBytes("HTTP/1.1 302 Found\r\nLocation: http://warning.example\r\n\r\n");
            await c.GetStream().WriteAsync(page, 0, page.Length);
        }));

        [Test("a foreign certificate: not open")]
        public static async Task Fake() => Check.Same(Reach.Broken, await Against(Site("200 OK", 10), trust: false));

        [Test("nobody listens and there is no address")]
        public static async Task Nobody()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            Check.Same(Reach.NoConnection, await Probe.TargetAsync(new Target("x"), 0, TimeSpan.FromSeconds(4), CancellationToken.None, IPAddress.Loopback, port));
            Check.Same(Reach.NoAddress, await Probe.TargetAsync(new Target("no-such-host.invalid"), 0, TimeSpan.FromSeconds(3), CancellationToken.None));
        }

        [Test("cancelling works at once")]
        public static async Task Cancel()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using (var cancel = new CancellationTokenSource(200))
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                await Check.Throws<OperationCanceledException>(() => Probe.TargetAsync(new Target("x"), 0, TimeSpan.FromSeconds(20), cancel.Token, IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port));
                Check.That(watch.ElapsedMilliseconds < 2000, "waited " + watch.ElapsedMilliseconds);
            }
            listener.Stop();
        }

        [Test("a site is open only if all its addresses are open")]
        public static void Worst()
        {
            Check.Same(Reach.Stalled, new[] { Reach.Open, Reach.Stalled, Reach.NoAddress }.Max());
            Check.That(new SiteReport { YouTube = Reach.Open, Addresses = 3 }.Score > new SiteReport { Addresses = 5 }.Score, "a whole site matters more than separate addresses");
        }
    }

    /// <summary>A fake GitHub.</summary>
    sealed class FakeGitHub : IDisposable
    {
        readonly HttpListener listener = new HttpListener();
        readonly string root;
        public string Archive, Tag = "2.0.1", Digest, Name = "zapret-discord-youtube-2.0.1.zip";
        public bool Prerelease, Cut, Down, Missing, NoDigest;
        public int Size = -1;
        public string Api => root + "latest";

        public FakeGitHub(string archive)
        {
            Archive = archive;
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            root = "http://localhost:" + port + "/";
            listener.Prefixes.Add(root);
            listener.Start();
            Task.Run(Serve);
        }

        async Task Serve()
        {
            while (true)
            {
                HttpListenerContext context;
                try { context = await listener.GetContextAsync(); } catch (Exception) { return; }
                try
                {
                    if (Missing) { context.Response.StatusCode = 404; context.Response.Close(); continue; }
                    if (Down) { context.Response.StatusCode = 503; context.Response.Close(); continue; }
                    byte[] data;
                    if (context.Request.Url.AbsolutePath == "/latest")
                        data = Encoding.UTF8.GetBytes("{\"tag_name\":\"" + Tag + "\",\"prerelease\":" + (Prerelease ? "true" : "false") + ",\"assets\":[{\"name\":\"readme.txt\",\"size\":1,\"browser_download_url\":\"" + root + "no\"},{\"name\":\"" + Name + "\",\"size\":" + (Size >= 0 ? Size : new FileInfo(Archive).Length) + "," + (NoDigest ? "" : "\"digest\":\"sha256:" + (Digest ?? Core.Updater.Sha256(Archive)) + "\",") + "\"browser_download_url\":\"" + root + "zip\"}]}");
                    else data = File.ReadAllBytes(Archive);
                    context.Response.ContentLength64 = data.Length;
                    context.Response.OutputStream.Write(data, 0, Cut && context.Request.Url.AbsolutePath == "/zip" ? data.Length / 2 : data.Length);
                    if (Cut && context.Request.Url.AbsolutePath == "/zip") context.Response.Abort(); else context.Response.Close();
                }
                catch (Exception) { }
            }
        }

        public Updater Updater(string root) => new Updater(Path.Combine(root, "core"), Path.Combine(root, "temp"), Api);
        public void Dispose() => listener.Close();
    }

    static class UpdaterTests
    {
        [Test("version numbers are compared as numbers, test releases are not offered")]
        public static void Versions()
        {
            Check.That(Updater.IsNewer("2.0.10", "2.0.9"), "2.0.10 > 2.0.9");
            Check.That(Updater.IsNewer("v2.1", "2.0.9"), "v2.1 > 2.0.9");
            Check.That(!Updater.IsNewer("2.0.0", "2.0.0"), "the same version");
            Check.That(!Updater.IsNewer("1.10.4", null), "the old line");
            Check.That(!Updater.IsNewer("2.1.0-rc3", "2.0.0") && !Updater.IsNewer("2.1.0rc", "2.0.0"), "rc");
        }

        [Test("a release is downloaded, checked and put in its own folder, settings move over")]
        public static async Task Install()
        {
            var root = Temp.Folder();
            var old = FakeCore.Make(Path.Combine(root, "core", "2.0.0"));
            old.Domains = new[] { "example.com" };
            old.Game = GameFilter.Udp;
            old.YoutubeMode = "ws-fake";
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            {
                var updater = hub.Updater(root);
                var last = 0.0;
                var core = await updater.InstallAsync(await updater.LatestAsync(CancellationToken.None), old, new Progress<double>(p => last = p), CancellationToken.None);
                Check.Same("2.0.1", core.Version);
                Check.Same(Path.Combine(root, "core", "2.0.1"), core.Path);
                Check.List(core.Domains, "example.com");
                Check.Same(GameFilter.Udp, core.Game);
                Check.Same("ws-fake", core.YoutubeMode);
                Check.List(Directory.GetDirectories(Path.Combine(root, "core")).Select(Path.GetFileName), "2.0.0", "2.0.1");
                Check.Same(0, Directory.GetFiles(Path.Combine(root, "temp")).Length, "temporary files");
                updater.Clean("2.0.1", null);
                Check.List(Directory.GetDirectories(Path.Combine(root, "core")).Select(Path.GetFileName), "2.0.1");
            }
        }

        static async Task Refused(Action<FakeGitHub> spoil, string why, string archive = null)
        {
            var root = Temp.Folder();
            using (var hub = new FakeGitHub(archive ?? FakeCore.Zip("2.0.1")))
            {
                spoil(hub);
                var updater = hub.Updater(root);
                var error = await Check.Throws<CoreException>(async () => await updater.InstallAsync(await updater.LatestAsync(CancellationToken.None), null, null, CancellationToken.None));
                Check.That(error.Message.Contains(why), error.Message);
                Check.That(!Directory.Exists(Path.Combine(root, "core")) || Directory.GetDirectories(Path.Combine(root, "core")).Length == 0, "junk is left behind");
            }
        }

        [Test("a replaced archive is not installed")] public static Task Digest() => Refused(h => h.Digest = new string('0', 64), "сумма");
        [Test("a broken off download is not installed")] public static Task Cut() => Refused(h => h.Cut = true, "оборвалась");
        [Test("a wrong size is not installed")] public static Task Size() => Refused(h => h.Size = 10, "не полностью");
        [Test("GitHub does not answer")] public static Task Down() => Refused(h => h.Down = true, "не отвечает");
        [Test("the release has no archive")] public static Task NoZip() => Refused(h => h.Name = "a.rar", "нет файла .zip");
        [Test("the archive has another version")] public static Task Other() => Refused(h => h.Tag = "2.0.5", "другая версия");
        [Test("an archive of another build")] public static Task Alien() => Refused(h => { }, "нет файла", FakeCore.Zip("2.0.1", true, f => File.Delete(Path.Combine(f, @"bin\winws2.exe"))));
        [Test("a broken zip")]
        public static Task NotZip()
        {
            var file = Path.Combine(Temp.Folder(), "a.zip");
            File.WriteAllText(file, "this is not an archive");
            return Refused(h => { }, "повреждён", file);
        }

        [Test("an archive that writes outside the folder is rejected")]
        public static async Task Slip()
        {
            var root = Temp.Folder();
            var file = Path.Combine(root, "a.zip");
            using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry("../../evil.txt").Open())) writer.Write("x");
            await Check.Throws<CoreException>(() => Task.Run(() => new Updater(Path.Combine(root, "in", "core"), root).InstallArchive(file, null)));
            Check.That(!Directory.GetFiles(root, "evil.txt", SearchOption.AllDirectories).Any(), "the file was written");
        }

        [Test("a test release is skipped")]
        public static async Task Pre()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")) { Prerelease = true }) Check.Same(null, await hub.Updater(Temp.Folder()).LatestAsync(CancellationToken.None));
        }

        [Test("a manually downloaded archive is installed, an old 1.x build is not")]
        public static async Task Manual()
        {
            var updater = new Updater(Path.Combine(Temp.Folder(), "core"), Temp.Folder());
            Check.Same("2.4.0", updater.InstallArchive(FakeCore.Zip("2.4.0", false), null).Version);
            await Check.Throws<CoreException>(() => Task.Run(() => updater.InstallArchive(FakeCore.Zip("1.10.4"), null)));
        }
    }
}
