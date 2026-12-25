using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Tests
{
    /// <summary>Насколько умён блокировщик.</summary>
    enum Strictness
    {
        /// <summary>Читает имя сайта только внутри одного пакета: обманывается любым разрезом.</summary>
        Packet,
        /// <summary>Собирает начало соединения по номерам байтов: разрез не помогает, нужны поддельные пакеты.</summary>
        Flow
    }

    /// <summary>Решение блокировщика по пакетам одного компьютера. Чистая логика, без драйвера.</summary>
    sealed class Censor
    {
        static readonly string[] Closed = { "youtube.com", "ytimg.com", "googlevideo.com", "discord.com", "discord.gg", "discordapp.com" };

        sealed class Stream { public uint? Start; public byte[] Bytes = new byte[8192]; public bool[] Have = new bool[8192]; public bool Passed, Blocked; }

        readonly Dictionary<int, Stream> streams = new Dictionary<int, Stream>();
        public Strictness Level;
        public int Blocks;

        /// <summary>true: пакет не пропускать, соединение оборвать.</summary>
        public bool Stops(int port, uint seq, bool syn, byte[] data)
        {
            if (syn) { streams[port] = new Stream { Start = unchecked(seq + 1) }; return false; }
            if (data.Length == 0 || !streams.TryGetValue(port, out var s)) return false;
            if (s.Blocked) return true;
            if (s.Passed) return false;

            string name;
            if (Level == Strictness.Packet)
            {
                name = SiteName(data, data.Length);
                s.Passed = name != null || data[0] != 0x16;
            }
            else
            {
                var at = unchecked(seq - s.Start.Value);
                if (at >= s.Bytes.Length) return false;
                // кто первым занял место, тот и остаётся: на этом и ловят поддельные пакеты
                for (var i = 0; i < data.Length && at + i < s.Bytes.Length; i++)
                    if (!s.Have[at + i]) { s.Have[at + i] = true; s.Bytes[at + i] = data[i]; }
                var ready = Array.IndexOf(s.Have, false);
                name = SiteName(s.Bytes, ready < 0 ? s.Have.Length : ready);
                s.Passed = name != null || s.Have[0] && s.Bytes[0] != 0x16;
            }
            if (name == null || !Closed.Any(c => name == c || name.EndsWith("." + c, StringComparison.Ordinal))) return false;
            Blocks++;
            return s.Blocked = true;
        }

        /// <summary>Имя сайта из начала TLS. null: имени ещё не видно, пустая строка: имени нет.</summary>
        public static string SiteName(byte[] b, int length)
        {
            int Two(int i) => b[i] << 8 | b[i + 1];
            if (length < 44 || b[0] != 0x16 || b[5] != 1) return null;
            var at = 43;
            at += 1 + b[at];
            if (at + 2 > length) return null;
            at += 2 + Two(at);
            if (at + 1 > length) return null;
            at += 1 + b[at];
            if (at + 2 > length) return null;
            var end = at + 2 + Two(at);
            at += 2;
            while (at + 4 <= end)
            {
                if (at + 4 > length) return null;
                int kind = Two(at), size = Two(at + 2);
                at += 4;
                if (kind == 0) return at + size > length ? null : Encoding.ASCII.GetString(b, at + 5, size - 5).ToLowerInvariant();
                at += size;
            }
            return "";
        }
    }

    /// <summary>
    /// Поддельная блокировка на этом компьютере: встаёт после winws2 и рвёт соединения с YouTube и Discord.
    /// Видит только порты, с которых соединяется сама проверка, поэтому чужих соединений не касается.
    /// </summary>
    sealed class Blocker : IDisposable
    {
        const int FirstPort = 47100, LastPort = 47999;
        static int next;
        readonly IntPtr handle;
        readonly Thread thread;
        public readonly Censor Censor = new Censor();

        public Blocker(string bin, Strictness level)
        {
            Censor.Level = level;
            if (LoadLibrary(Path.Combine(bin, "WinDivert.dll")) == IntPtr.Zero) throw new Win32Exception();
            // приоритет ниже, чем у winws2: сюда приходит то, что winws2 уже изменил
            handle = WinDivertOpen("outbound and ip and tcp.DstPort == 443 and tcp.SrcPort >= " + FirstPort + " and tcp.SrcPort <= " + LastPort, 0, -1000, 0);
            if (handle == (IntPtr)(-1)) throw new Win32Exception();
            Core.Probe.Prepare = Bind;
            thread = new Thread(Watch) { IsBackground = true };
            thread.Start();
        }

        static void Bind(Socket socket)
        {
            for (var i = 0; ; i++)
                try
                {
                    socket.Bind(new IPEndPoint(IPAddress.Any, FirstPort + (Interlocked.Increment(ref next) & int.MaxValue) % (LastPort - FirstPort + 1)));
                    return;
                }
                catch (SocketException) when (i < 50) { }
        }

        void Watch()
        {
            var packet = new byte[65535];
            var address = new byte[80];
            while (WinDivertRecv(handle, packet, packet.Length, out var length, address))
            {
                int ip = (packet[0] & 15) * 4, tcp = ip + (packet[ip + 12] >> 4) * 4;
                var data = new byte[Math.Max(0, length - tcp)];
                Buffer.BlockCopy(packet, tcp, data, 0, data.Length);
                uint Four(int i) => (uint)(packet[i] << 24 | packet[i + 1] << 16 | packet[i + 2] << 8 | packet[i + 3]);
                if (Censor.Stops(packet[ip] << 8 | packet[ip + 1], Four(ip + 4), (packet[ip + 13] & 2) != 0, data)) Reset(packet, ip, Four(ip + 4) + (uint)data.Length, address);
                else WinDivertSend(handle, packet, length, out _, address);
            }
        }

        // ответ «соединение сброшено» от имени сайта
        void Reset(byte[] was, int ip, uint seen, byte[] address)
        {
            var p = new byte[40];
            p[0] = 0x45;
            p[3] = 40;
            p[8] = 64;
            p[9] = 6;
            Buffer.BlockCopy(was, 16, p, 12, 4);
            Buffer.BlockCopy(was, 12, p, 16, 4);
            Buffer.BlockCopy(was, ip + 2, p, 20, 2);
            Buffer.BlockCopy(was, ip, p, 22, 2);
            Buffer.BlockCopy(was, ip + 8, p, 24, 4);
            for (var i = 0; i < 4; i++) p[28 + i] = (byte)(seen >> 24 - i * 8);
            p[32] = 0x50;
            p[33] = 0x14;
            var back = (byte[])address.Clone();
            back[10] &= 0xFD; // пакет входящий
            WinDivertHelperCalcChecksums(p, p.Length, back, 0);
            WinDivertSend(handle, p, p.Length, out _, back);
        }

        public void Dispose()
        {
            Core.Probe.Prepare = null;
            WinDivertShutdown(handle, 3);
            thread.Join(3000);
            WinDivertClose(handle);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string file);
        [DllImport("WinDivert.dll", CharSet = CharSet.Ansi, SetLastError = true)] static extern IntPtr WinDivertOpen(string filter, int layer, short priority, ulong flags);
        [DllImport("WinDivert.dll", SetLastError = true)] static extern bool WinDivertRecv(IntPtr handle, byte[] packet, int size, out int length, byte[] address);
        [DllImport("WinDivert.dll", SetLastError = true)] static extern bool WinDivertSend(IntPtr handle, byte[] packet, int size, out int length, byte[] address);
        [DllImport("WinDivert.dll")] static extern bool WinDivertHelperCalcChecksums(byte[] packet, int size, byte[] address, ulong flags);
        [DllImport("WinDivert.dll")] static extern bool WinDivertShutdown(IntPtr handle, int how);
        [DllImport("WinDivert.dll")] static extern bool WinDivertClose(IntPtr handle);
    }

    /// <summary>Блокировщик сам должен быть честным: проверяем его на настоящем начале TLS от Windows.</summary>
    static class CensorTests
    {
        sealed class Tap : MemoryStream { public override int Read(byte[] buffer, int offset, int count) => 0; }

        static byte[] Hello(string site)
        {
            var tap = new Tap();
            try { new SslStream(tap).AuthenticateAsClient(site); } catch (IOException) { } catch (System.Security.Authentication.AuthenticationException) { }
            return tap.ToArray();
        }

        static byte[] Part(byte[] b, int from, int count) => b.Skip(from).Take(count).ToArray();

        static bool Blocked(Strictness level, params (int At, byte[] Data)[] packets)
        {
            var censor = new Censor { Level = level };
            censor.Stops(1, 999, true, new byte[0]);
            return packets.Select(p => censor.Stops(1, (uint)(1000 + p.At), false, p.Data)).ToList().Any(x => x);
        }

        [Test("видит имя сайта в настоящем начале TLS, чужие сайты не трогает")]
        public static void Names()
        {
            Check.Same("www.youtube.com", Censor.SiteName(Hello("www.youtube.com"), Hello("www.youtube.com").Length));
            foreach (Strictness level in Enum.GetValues(typeof(Strictness)))
            {
                Check.That(Blocked(level, (0, Hello("discord.com"))), level + ": пропустил закрытый сайт");
                Check.That(!Blocked(level, (0, Hello("www.microsoft.com"))), level + ": закрыл чужой сайт");
                Check.That(!Blocked(level, (0, Hello("notdiscord.com"))), level + ": закрыл похожий сайт");
            }
        }

        [Test("простой обманывается разрезом, строгий только поддельным пакетом")]
        public static void Levels()
        {
            var hello = Hello("www.youtube.com");
            var fake = Hello("www.google.com");
            var cut = new[] { (0, Part(hello, 0, 1)), (1, Part(hello, 1, hello.Length - 1)) };
            var disorder = new[] { (60, Part(hello, 60, hello.Length - 60)), (0, Part(hello, 0, 60)) };
            Check.That(!Blocked(Strictness.Packet, cut) && !Blocked(Strictness.Packet, disorder), "простой собрал разрез");
            Check.That(Blocked(Strictness.Flow, cut) && Blocked(Strictness.Flow, disorder), "строгий не собрал разрез");
            Check.That(!Blocked(Strictness.Flow, (0, fake), (0, hello)), "строгий не поверил подделке на том же месте");
            Check.That(Blocked(Strictness.Flow, (-10000, fake), (0, hello)), "строгий поверил подделке не на своём месте");
        }
    }

    /// <summary>
    /// Весь путь под блокировкой: сайты, winws2 и стратегии настоящие, блокировка поддельная.
    /// Работает и при включённом VPN. Нужны права администратора.
    /// </summary>
    [Real]
    static class RealBlockedTests
    {
        static volatile string said;

        static async Task With(Strictness level, Func<Blocker, Core.Controller, List<string>, Task> story)
        {
            RealEngineTests.NeedAdmin();
            said = null;
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var root = Path.GetDirectoryName(folder.Path);
            var settings = Core.Settings.Load(Path.Combine(Temp.Folder(), "settings.json"));
            settings.CoreVersion = Path.GetFileName(folder.Path);
            using (var blocker = new Blocker(folder.Bin, level))
            using (var engine = new Core.Engine())
            using (var control = new Core.Controller(engine, new Core.Probe(), new Core.Updater(root, Temp.Folder()), settings, root, Core.NetworkId.Current) { Retry = TimeSpan.FromSeconds(1) })
            {
                var papers = new List<string>();
                control.PaperLaid += (s, n, t) => papers.Add(s.Name);
                control.Noticed += (k, t) => { said = t; Suite.Line("         сказали: " + t); };
                var bare = await new Core.Probe().CheckAsync(true, CancellationToken.None).ConfigureAwait(false);
                Suite.Line("         блокировка без обхода: " + bare);
                Check.That(bare.None, "блокировщик не закрыл сайты");
                Check.That(await new Core.Probe().InternetAsync(CancellationToken.None).ConfigureAwait(false), "блокировщик задел остальной интернет");
                await story(blocker, control, papers).ConfigureAwait(false);
                await control.TurnOff().ConfigureAwait(false);
                Check.That(RealEngineTests.Winws().Length == 0, "winws2 остался");
            }
        }

        static void Say(string what, Core.Controller control, List<string> papers, System.Diagnostics.Stopwatch clock) =>
            Suite.Line("         " + what + ": " + control.State.Mode + ", " + control.State.Strategy + ", YouTube " + control.State.YouTube + ", Discord " + control.State.Discord + ", стратегий проверено " + papers.Count + ", " + clock.Elapsed.TotalSeconds.ToString("0.0") + " с");

        [Test("простая блокировка: подбор находит стратегию, второй раз она включается сразу; закрылась часть сайтов: сообщаем, но сами не меняем")]
        public static Task Story() => With(Strictness.Packet, async (blocker, control, papers) =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await control.TurnOn().ConfigureAwait(false);
            Say("подбор", control, papers, clock);
            Check.Same(Core.Mode.On, control.State.Mode, "после подбора");

            await control.TurnOff().ConfigureAwait(false);
            papers.Clear();
            clock.Restart();
            await control.TurnOn().ConfigureAwait(false);
            Say("второй раз", control, papers, clock);
            Check.That(control.State.Mode == Core.Mode.On && papers.Count == 0, "стратегия не запомнилась");

            var before = control.State.Strategy;
            blocker.Censor.Level = Strictness.Flow;
            clock.Restart();
            await control.CheckHealth().ConfigureAwait(false);
            Say("блокировка стала строже", control, papers, clock);
            Check.That(control.State.Mode == Core.Mode.Problem && papers.Count == 0 && control.State.Strategy == before, "ждали сообщение о частичной поломке без самовольной смены стратегии");
        });

        [Test("закрылось всё: автопочинка сама перебирает стратегии и оставляет лучшую")]
        public static Task Repair() => With(Strictness.Packet, async (blocker, control, papers) =>
        {
            // эта стратегия против строгой блокировки не открывает ничего, а некоторые другие открывают Discord
            await control.Pick("ALT4").ConfigureAwait(false);
            Check.Same(Core.Mode.On, control.State.Mode, "ALT4 при простой блокировке");
            blocker.Censor.Level = Strictness.Flow;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await control.CheckHealth().ConfigureAwait(false);
            Say("после починки", control, papers, clock);
            Check.That(papers.Count > 1 && control.State.Strategy != "ALT4", "починка не искала");
            Check.That(control.State.Mode != Core.Mode.Off && control.State.Discord == Core.SiteState.Open, "лучшая стратегия не оставлена");
            Check.That(control.State.Mode == Core.Mode.On || said != null && said.Contains(control.State.Strategy), "о частичной починке не сказали");
        });

        [Test("каждая стратегия против обеих блокировок")]
        public static async Task Table()
        {
            RealEngineTests.NeedAdmin();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var works = new Dictionary<Strictness, int>();
            using (var engine = new Core.Engine())
                foreach (var strategy in folder.Strategies)
                {
                    await engine.StartAsync(folder, strategy, CancellationToken.None).ConfigureAwait(false);
                    var line = "         " + strategy.Name.PadRight(20);
                    foreach (Strictness level in Enum.GetValues(typeof(Strictness)))
                        using (new Blocker(folder.Bin, level))
                        {
                            var report = await new Core.Probe().CheckAsync(true, CancellationToken.None).ConfigureAwait(false);
                            line += (level == Strictness.Packet ? " простая: " : "   строгая: ") + (report.All ? "открыто" : "YouTube " + (report.YouTubeOpen ? "да" : "нет") + ", Discord " + (report.DiscordOpen ? "да" : "нет"));
                            works.TryGetValue(level, out var n);
                            works[level] = n + (report.All ? 1 : 0);
                        }
                    Suite.Line(line);
                    await engine.StopAsync().ConfigureAwait(false);
                }
            Suite.Line("         открывают всё: простая " + works[Strictness.Packet] + ", строгая " + works[Strictness.Flow] + " из " + folder.Strategies.Count);
            Check.That(works[Strictness.Packet] > 0, "ни одна стратегия не прошла даже простую блокировку");
        }
    }
}
