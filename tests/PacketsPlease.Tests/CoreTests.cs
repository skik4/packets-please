using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    static class BatchTests
    {
        [Test("arguments are assembled from wrapped and empty lines")]
        public static void Lines()
        {
            var batch = BatchFile.Parse(FakeCore.Bat(), @"C:\Моя папка\core\");
            var args = batch.Arguments(new System.Collections.Generic.Dictionary<string, string> { ["GameFilterTCP"] = "12", ["GameFilterUDP"] = "13", ["YoutubeWSOptions"] = "--lua-init=@\"..\\lua\\x.lua\"" });
            Check.Same("--wf-tcp=80,443,12 --wf-udp=443,13 --lua-init=@\"..\\lua\\x.lua\" --filter-tcp=443 --hostlist=\"C:\\Моя папка\\core\\lists\\list-general.txt\" --payload=tls_client_hello  --new --filter-udp=443 --out-range=\"-n^3\" --blob=a&b", args);
        }

        [Test("only the variable loaders are taken from the file")]
        public static void Loaders() => Check.List(BatchFile.Parse(FakeCore.Bat(), @"C:\c\").Loaders, "load_game_filter", "load_youtube_ws");

        [Test("missing variables are visible")]
        public static void Needs() => Check.List(BatchFile.Parse(FakeCore.Bat(), @"C:\c\").Needs, "GameFilterTCP", "GameFilterUDP", "YoutubeWSOptions", "YoutubeWSProfile");

        [Test("the NOT RECOMMENDED mark is noticed, a mention in the text is not")]
        public static void Remark()
        {
            Check.That(BatchFile.Parse(FakeCore.Bat("", ":: NOT RECOMMENDED"), "").NotRecommended, "the mark was missed");
            Check.That(!BatchFile.Parse(FakeCore.Bat("--comment=NOT_RECOMMENDED "), "").NotRecommended, "a false mark");
        }

        [Test("a file that does not start winws2 and a cut off file are rejected")]
        public static async Task Broken()
        {
            await Check.Throws<CoreException>(() => Task.Run(() => BatchFile.Parse("@echo off\r\necho hi", "")));
            await Check.Throws<CoreException>(() => Task.Run(() => BatchFile.Parse("start \"a\" /min \"%BIN%winws2.exe\" --a ^\r\n--b ^\r\n", "")));
        }

        [Test("files with Unix line ends are read the same way")]
        public static void Unix()
        {
            var empty = new System.Collections.Generic.Dictionary<string, string>();
            Check.Same(BatchFile.Parse(FakeCore.Bat(), "C:\\c\\").Arguments(empty), BatchFile.Parse(FakeCore.Bat().Replace("\r\n", "\n"), "C:\\c\\").Arguments(empty));
        }
    }

    static class FolderTests
    {
        [Test("strategies go in order: general, ALT, ALT2, ALT10")]
        public static void Order() => Check.List(FakeCore.Make(Temp.Folder()).Strategies.Select(s => s.Name), "general", "ALT", "ALT2", "ALT10");

        [Test("a broken bat is skipped, the rest stay")]
        public static void Skip()
        {
            var folder = Temp.Folder();
            FakeCore.Make(folder);
            File.WriteAllText(Path.Combine(folder, "notes.bat"), "echo hi");
            Check.Same(4, new CoreFolder(folder).Strategies.Count);
        }

        [Test("the version is read from service.bat")]
        public static void Version() => Check.Same("2.3.4", FakeCore.Make(Temp.Folder(), "2.3.4").Version);

        [Test("an incomplete core is rejected with a clear reason")]
        public static async Task Incomplete()
        {
            var core = FakeCore.Make(Temp.Folder());
            File.Delete(Path.Combine(core.Path, @"bin\WinDivert64.sys"));
            var error = await Check.Throws<CoreException>(() => Task.Run(() => core.Validate()));
            Check.That(error.Message.Contains("WinDivert64.sys"), error.Message);
        }

        [Test("service.bat computes the variables, a folder with Cyrillic and spaces is fine")]
        public static async Task Variables()
        {
            var core = FakeCore.Make(Path.Combine(Temp.Folder(), "Моя папка (1) & другая"));
            var args = await core.ArgumentsAsync(core.Find("ALT2"), CancellationToken.None);
            Check.That(args.Contains("--wf-tcp=80,443,12 "), args);
            Check.That(args.Contains("--lua-init=@\"..\\lua\\wssize.lua\""), args);
            core.Game = GameFilter.All;
            args = await core.ArgumentsAsync(core.Find("ALT2"), CancellationToken.None);
            Check.That(args.Contains("--wf-tcp=80,443,1024-65535 "), args);
        }

        [Test("service.bat did not work: an error, not a start with empty arguments")]
        public static async Task Silent()
        {
            var core = FakeCore.Make(Temp.Folder());
            File.WriteAllText(Path.Combine(core.Path, "service.bat"), "@exit /b\r\n");
            await Check.Throws<CoreException>(() => core.ArgumentsAsync(core.Strategies[0], CancellationToken.None));
        }

        [Test("a hung service.bat can be cancelled")]
        public static async Task Hang()
        {
            var core = FakeCore.Make(Temp.Folder());
            File.WriteAllText(Path.Combine(core.Path, "service.bat"), "@echo off\r\n:a\r\ngoto a\r\n");
            using (var cancel = new CancellationTokenSource(400))
                await Check.Throws<OperationCanceledException>(() => core.ArgumentsAsync(core.Strategies[0], cancel.Token));
        }

        [Test("game filter: modes, the old format and custom port ranges")]
        public static void Game()
        {
            var core = FakeCore.Make(Temp.Folder());
            var file = Path.Combine(core.Path, @"utils\game_filter.enabled");
            Check.Same(GameFilter.Off, core.Game);
            File.WriteAllText(file, "udp\r\n");
            Check.Same(GameFilter.Udp, core.Game);
            File.WriteAllText(file, "mode=tcp\r\ntcp=5000-6000\r\nudp=7000\r\n");
            Check.Same(GameFilter.Tcp, core.Game);
            core.Game = GameFilter.All;
            Check.Same("mode=all\r\ntcp=5000-6000\r\nudp=7000\r\n", File.ReadAllText(file));
            core.Game = GameFilter.Off;
            Check.Same(GameFilter.Off, core.Game);
        }

        [Test("YouTube modes come from service.bat, 'off' goes last")]
        public static void Youtube()
        {
            var core = FakeCore.Make(Temp.Folder());
            Check.List(core.YoutubeModes, "ws-fake", "ws-disorder", "disabled");
            Check.Same("ws-disorder", core.YoutubeMode);
            core.YoutubeMode = "ws-fake";
            Check.Same("ws-fake", core.YoutubeMode);
        }

        [Test("own domains: the placeholder is hidden, an empty list does not become an empty file")]
        public static void Domains()
        {
            var core = FakeCore.Make(Temp.Folder());
            Check.List(core.Domains);
            core.Domains = new[] { "example.com", "site.org" };
            Check.List(new CoreFolder(core.Path).Domains, "example.com", "site.org");
            core.Domains = new string[0];
            Check.List(core.Domains);
            Check.That(File.ReadAllText(Path.Combine(core.Path, @"lists\list-general-user.txt")).Contains("domain.example.abc"), "no placeholder");
        }

        [Test("a domain is recognised in an address, with Cyrillic and an asterisk, junk is rejected")]
        public static void Normalize()
        {
            foreach (var pair in new[] { "https://www.Example.com/watch?v=1|www.example.com", "*.site.org|site.org", "пример.рф|xn--e1afmkfd.xn--p1ai", " a.b.co:8080 |a.b.co", "http://user@host.net/x|host.net", "^exact.com|^exact.com", "example.com.|example.com" })
                Check.Same(pair.Split('|')[1], CoreFolder.NormalizeDomain(pair.Split('|')[0]), pair);
            foreach (var bad in new[] { "", "просто слова", "localhost", "a b.com", "-", "http://", "..", "x..y.com" })
                Check.Same(null, CoreFolder.NormalizeDomain(bad), "'" + bad + "'");
        }
    }

    [Alone]
    static class EngineTests
    {
        static CoreFolder Core(string extra)
        {
            var core = FakeCore.Make(Temp.Folder("Ядро "));
            File.WriteAllText(Path.Combine(core.Path, "general.bat"), FakeCore.Bat(extra));
            return new CoreFolder(core.Path);
        }

        [Test("winws2 starts hidden, with the right arguments and in the bin folder")]
        public static async Task Start()
        {
            var core = Core("");
            using (var engine = new Engine())
            {
                await engine.StartAsync(core, core.Strategies[0], CancellationToken.None);
                Check.That(engine.Running, "not running");
                var args = File.ReadAllLines(Path.Combine(core.Bin, "last-args.txt"), Encoding.UTF8);
                Check.That(args.Contains("--hostlist=" + core.Path + @"\lists\list-general.txt"), string.Join(" | ", args));
                Check.Same(core.Bin, File.ReadAllText(Path.Combine(core.Bin, "last-dir.txt")));
                using (var process = Process.GetProcessById(engine.ProcessId.Value)) Check.Same(IntPtr.Zero, process.MainWindowHandle);
                var id = engine.ProcessId.Value;
                await engine.StopAsync();
                Check.That(!engine.Running && !Process.GetProcesses().Any(p => p.Id == id), "the process is still there");
            }
        }

        [Test("changing the strategy leaves no second process")]
        public static async Task Switch()
        {
            var core = Core("");
            using (var engine = new Engine())
            {
                for (var i = 0; i < 3; i++) await engine.StartAsync(core, core.Strategies[i], CancellationToken.None);
                Check.Same(1, Mine(core), "processes");
            }
            Check.Same(0, Mine(core), "after closing");
        }

        [Test("an instant refusal is explained in the words of winws2")]
        public static async Task Fail()
        {
            var core = Core("--fake-fail=driver ");
            using (var engine = new Engine())
            {
                var error = await Check.Throws<CoreException>(() => engine.StartAsync(core, core.Strategies[0], CancellationToken.None));
                Check.That(error.Message.Contains("error opening filter: driver"), error.Message);
                Check.That(!engine.Running, "counts as running");
            }
        }

        [Test("a sudden exit is reported once, our own stop never")]
        public static async Task Died()
        {
            var core = Core("--fake-die=700 ");
            using (var engine = new Engine())
            {
                var count = 0;
                engine.Died += r => Interlocked.Increment(ref count);
                await engine.StartAsync(core, core.Strategies[0], CancellationToken.None);
                await Check.Until(() => count > 0, "the exit message");
                await Task.Delay(150);
                Check.Same(1, count, "messages");
                await engine.StartAsync(core, core.Find("ALT"), CancellationToken.None);
                await engine.StopAsync();
                await Task.Delay(150);
                Check.Same(1, count, "after a stop");
            }
        }

        [Test("a foreign winws2 is seen as foreign, our own is not")]
        public static async Task Foreign()
        {
            var core = Core("");
            using (var engine = new Engine())
            {
                await engine.StartAsync(core, core.Strategies[0], CancellationToken.None);
                var id = engine.ProcessId;
                Check.That(Conflicts.Look(id).Processes.All(p => p.Id != id), "our own was taken for a foreign one");
                Check.That(Conflicts.Look(null).Processes.Any(p => p.Id == id), "the foreign one was not found");
            }
        }

        [Test("if the program is killed, winws2 closes with it")]
        public static async Task Orphan()
        {
            var core = Core("");
            var start = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "hold \"" + core.Path + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var host = Process.Start(start))
            {
                Check.Same("held", await host.StandardOutput.ReadLineAsync());
                Check.Same(1, Mine(core), "winws2 started");
                host.Kill();
                await Check.Until(() => Mine(core) == 0, "winws2 to close");
            }
        }

        /// <summary>How many winws2 run from this folder. Others do not count: other test groups or a real bypass may be running nearby.</summary>
        static int Mine(CoreFolder core) => Process.GetProcessesByName("winws2").Count(p =>
        {
            try { return string.Equals(p.MainModule.FileName, core.Winws, StringComparison.OrdinalIgnoreCase); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { return false; }
        });
    }

    static class SettingsTests
    {
        [Test("settings are saved and read")]
        public static void Roundtrip()
        {
            var file = Path.Combine(Temp.Folder(), @"data\settings.json");
            var settings = Settings.Load(file);
            settings.Strategy = "FAKE TLS AUTO";
            settings.AutoFix = false;
            Check.Same(true, settings.CloseToTray, "closing to the tray by default");
            settings.CloseToTray = false;
            settings.Remember("home", "ALT");
            settings.Remember("home", "ALT2");
            settings.Remember("home", "ALT");
            settings.Save();
            settings.Save();
            var again = Settings.Load(file);
            Check.Same("FAKE TLS AUTO", again.Strategy);
            Check.Same(false, again.AutoFix);
            Check.Same(false, again.CloseToTray);
            File.WriteAllText(file, "{\"Strategy\":\"ALT\"}");
            Check.Same(true, Settings.Load(file).CloseToTray, "a file from an older version");
            Check.List(again.Known("home"), "ALT", "ALT2");
            Check.List(again.Known("work"));
        }

        [Test("a damaged file does not prevent the start and is kept nearby")]
        public static void Damaged()
        {
            var file = Path.Combine(Temp.Folder(), "settings.json");
            File.WriteAllText(file, "{ \"Strategy\": ");
            Check.Same(null, Settings.Load(file).Strategy);
            Check.That(File.Exists(file + ".bad"), "no copy");
        }

        [Test("the list of networks does not grow forever")]
        public static void Networks()
        {
            var settings = Settings.Load(Path.Combine(Temp.Folder(), "s.json"));
            for (var i = 0; i < 100; i++) settings.Remember("network " + i, "ALT");
            for (var i = 0; i < 20; i++) settings.Remember("network 99", "ALT" + i);
            Check.Same(40, settings.Networks.Count);
            Check.Same(5, settings.Known("network 99").Count);
            Check.Same("ALT19", settings.Known("network 99")[0]);
        }

        [Test("the autostart task: valid XML and an escaped path")]
        public static void Task()
        {
            var xml = new System.Xml.XmlDocument();
            xml.LoadXml(Installer.TaskXml(@"C:\A & B\PacketsPlease.exe", "S-1-5-21"));
            Check.Same(@"C:\A & B\PacketsPlease.exe", xml.GetElementsByTagName("Command")[0].InnerText);
            Check.Same("HighestAvailable", xml.GetElementsByTagName("RunLevel")[0].InnerText);
        }
    }
}
