using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    static class ControllerTests
    {
        /// <summary>The whole program, only without the real winws2, network and GitHub.</summary>
        sealed class World : IDisposable
        {
            public readonly FakeEngine Engine = new FakeEngine();
            public readonly FakeProbe Probe;
            public readonly Controller App;
            public readonly ConcurrentQueue<Notice> Notices = new ConcurrentQueue<Notice>();
            public readonly ConcurrentQueue<Mode> Modes = new ConcurrentQueue<Mode>();
            public readonly ConcurrentQueue<string> Papers = new ConcurrentQueue<string>();
            public readonly string Root = Temp.Folder("app");
            public string Network = "home", Said;

            static World() => Screen.Override = () => false;

            public World(bool core = true, FakeGitHub hub = null, Action<Settings> prepare = null)
            {
                Probe = new FakeProbe(Engine);
                var settings = Settings.Load(Path.Combine(Root, @"data\settings.json"));
                if (core) { FakeCore.Make(Path.Combine(Root, @"core\2.0.0")); settings.CoreVersion = "2.0.0"; }
                prepare?.Invoke(settings);
                App = new Controller(Engine, Probe, hub?.Updater(Root) ?? new Updater(Path.Combine(Root, "core"), Root, "http://127.0.0.1:1/"), settings, Path.Combine(Root, "core"), () => Network) { Retry = TimeSpan.FromMilliseconds(20) };
                App.Noticed += (n, t) => { Said = t; Notices.Enqueue(n); };
                App.Changed += () => { var m = App.State.Mode; if (Modes.Count == 0 || Modes.Last() != m) Modes.Enqueue(m); };
                App.PaperLaid += (s, i, n) => Papers.Enqueue(s.Name + " " + i + "/" + n);
                App.PaperJudged += fits => Papers.Enqueue(fits ? "yes" : "no");
            }

            public Snapshot State => App.State;
            public void Dispose() => App.Dispose();
        }

        [Test("first turn-on: search until the first strategy that fits")]
        public static async Task First()
        {
            using (var w = new World())
            {
                w.Probe.Works["ALT"] = "y";
                w.Probe.Works["ALT2"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("ALT2", w.State.Strategy);
                Check.Same("ALT2", w.Engine.Now);
                Check.List(w.Papers, "general 1/4", "no", "ALT 2/4", "no", "ALT2 3/4", "yes");
                Check.That(!w.Probe.Looks.Contains(Look.Patient), "a strategy is chosen strictly");
                Check.List(w.App.Settings.Known("home"), "ALT2");
                Check.That(w.App.Settings.WasOn, "did not remember that it is on");
                Check.List(w.Modes.Select(m => m.ToString()), "Checking", "Searching", "On");
            }
        }

        [Test("second turn-on: the known strategy at once, no search")]
        public static async Task Known()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT10")))
            {
                w.Probe.Works["ALT10"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.List(w.Engine.Started, "ALT10");
                Check.Same(Mode.On, w.State.Mode);
                await w.App.TurnOff();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.Engine.Now);
                Check.That(!w.App.Settings.WasOn, "stayed turned on");
            }
        }

        [Test("a known strategy stopped working: the search starts by itself")]
        public static async Task KnownBroken()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT10")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.Same("ALT", w.State.Strategy);
                Check.Same(Mode.On, w.State.Mode);
            }
        }

        [Test("there is an answer but the download breaks off: the strategy does not count")]
        public static async Task Freeze()
        {
            using (var w = new World())
            {
                w.Probe.Works["general"] = "YD";
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.Search();
                Check.Same("ALT", w.State.Strategy);
            }
        }

        [Test("nothing fits fully: the best one stays, the state is 'problem'")]
        public static async Task Partly()
        {
            using (var w = new World())
            {
                w.Probe.Works["ALT"] = "d";
                await w.App.Search();
                Check.Same(Mode.Problem, w.State.Mode);
                Check.Same("ALT", w.Engine.Now);
                Check.Same(SiteState.Open, w.State.Discord);
                Check.Same(SiteState.Closed, w.State.YouTube);
            }
        }

        [Test("nothing fits at all: turned off and said so")]
        public static async Task Nothing()
        {
            using (var w = new World())
            {
                await w.App.Search();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.Engine.Now);
                Check.List(w.Notices.Select(n => n.ToString()), "NothingFound");
            }
        }

        [Test("the sites are open anyway (VPN): the search does not run through strategies")]
        public static async Task Vpn()
        {
            using (var w = new World())
            {
                w.Probe.Bare = FakeProbe.Both;
                await w.App.Search();
                Check.Same(0, w.Engine.Started.Count);
                Check.List(w.Notices.Select(n => n.ToString()), "NotNeeded");
                Check.Same(SiteState.Open, w.State.YouTube);
                Check.Same("открыто и так", w.State.Note);
            }
        }

        [Test("no internet: the search does not start, nothing is forgotten")]
        public static async Task Offline()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Internet = false;
                await w.App.Search();
                Check.Same(0, w.Engine.Started.Count);
                Check.List(w.Notices.Select(n => n.ToString()), "NoInternet");
                await w.App.TurnOn();
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("нет интернета", w.State.Note);
                Check.List(w.App.Settings.Known("home"), "ALT");
            }
        }

        [Test("'Try another': the next one in the list, the previous one last")]
        public static async Task Another()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                foreach (var n in new[] { "general", "ALT", "ALT2", "ALT10" }) w.Probe.Works[n] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.Same("ALT", w.State.Strategy);
                await w.App.TryAnother();
                Check.Same("ALT2", w.State.Strategy);
                await w.App.TryAnother();
                Check.Same("ALT10", w.State.Strategy);
                await w.App.TryAnother();
                Check.Same("general", w.State.Strategy);
            }
        }

        [Test("not recommended strategies are tried last")]
        public static void Order()
        {
            var all = new[] { new Strategy("a", "", false), new Strategy("bad", "", true), new Strategy("b", "", false), new Strategy("c", "", false) };
            Check.List(StrategySearch.Order(all, new[] { "c", "no such one" }).Select(s => s.Name), "c", "a", "b", "bad");
            Check.List(StrategySearch.Order(all, new string[0], "b").Select(s => s.Name), "c", "bad", "a", "b");
        }

        [Test("a strategy does not start: the search goes on")]
        public static async Task Crashing()
        {
            using (var w = new World())
            {
                w.Engine.Fails = n => n == "general" ? new CoreException("no") : null;
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.Search();
                Check.Same("ALT", w.State.Strategy);
            }
        }

        [Test("turning off in the middle of a search: everything stops, no new starts")]
        public static async Task StopInside()
        {
            using (var w = new World())
            {
                w.Probe.Delay = TimeSpan.FromMilliseconds(60);
                var search = w.App.Search();
                await Check.Until(() => w.Engine.Started.Count >= 2, "the second start");
                await w.App.TurnOff();
                await search;
                var count = w.Engine.Started.Count;
                await Task.Delay(200);
                Check.Same(count, w.Engine.Started.Count, "starts");
                Check.Same(null, w.Engine.Now);
                Check.Same(Mode.Off, w.State.Mode);
            }
        }

        [Test("a hundred random presses: the last one wins")]
        public static async Task Mash()
        {
            using (var w = new World())
            {
                var random = new Random(5);
                w.Engine.Delay = TimeSpan.FromMilliseconds(3);
                w.Probe.Delay = TimeSpan.FromMilliseconds(3);
                w.Probe.Works["ALT2"] = FakeProbe.Both;
                for (var i = 0; i < 100; i++)
                {
                    switch (random.Next(5))
                    {
                        case 0: _ = w.App.TurnOn(); break;
                        case 1: _ = w.App.TurnOff(); break;
                        case 2: _ = w.App.Search(); break;
                        case 3: _ = w.App.TryAnother(); break;
                        default: _ = w.App.Pick("ALT"); break;
                    }
                    await Task.Delay(random.Next(12));
                }
                await w.App.TurnOff();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.Engine.Now);
                await w.App.TurnOn();
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("ALT2", w.Engine.Now);
            }
        }

        [Test("one accidental failure does not count as broken")]
        public static async Task Blip()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                var from = w.Probe.Checks;
                w.Probe.Script = n => n <= from + 2 ? "" : null;
                await w.App.CheckHealth();
                Check.That(w.Probe.Looks.All(l => l == Look.Patient), "a chosen strategy is watched patiently");
                Check.Same(Mode.On, w.State.Mode);
                Check.Same(0, w.Notices.Count, "notices");
                Check.List(w.Engine.Started, "ALT");
            }
        }

        [Test("everything got blocked: another strategy is found automatically")]
        public static async Task Fix()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Works["ALT"] = "";
                w.Probe.Works["ALT10"] = FakeProbe.Both;
                await w.App.CheckHealth();
                Check.Same("ALT10", w.State.Strategy);
                Check.List(w.Notices.Select(n => n.ToString()), "Fixed");
                Check.List(w.App.Settings.Known("home"), "ALT10");
            }
        }

        [Test("the program changed or restarted a strategy by itself and not everything is open: it says so once")]
        public static async Task PartlyFixed()
        {
            // auto-repair found only a partly working one
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Works["ALT"] = "";
                w.Probe.Works["ALT2"] = "d";
                await w.App.CheckHealth();
                await w.App.CheckHealth();
                Check.Same(Mode.Problem, w.State.Mode);
                Check.List(w.Notices.Select(n => n.ToString()), "Broke");
                Check.Same("Стратегия ALT перестала работать, теперь ALT2, но YouTube не открывается.", w.Said);
            }
            // the network changed
            using (var w = new World(prepare: s => { s.Remember("home", "ALT"); s.Remember("work", "ALT2"); }))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                w.Probe.Works["ALT2"] = "y";
                await w.App.TurnOn();
                w.Network = "work";
                await w.App.CheckHealth();
                await w.App.CheckHealth();
                Check.List(w.Notices.Select(n => n.ToString()), "Broke");
                Check.Same("Сеть сменилась, включена ALT2, но Discord не открывается.", w.Said);
            }
            // winws2 crashed and came back
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Works["ALT"] = "y";
                w.Engine.Crash();
                await Check.Until(() => w.Notices.Count == 1, "the message after a restart");
                Check.Same("Обход перезапущен, но Discord не открывается.", w.Said);
            }
        }

        [Test("one site got blocked or repair is not allowed: only a message, one")]
        public static async Task Tell()
        {
            foreach (var fix in new[] { true, false })
                using (var w = new World(prepare: s => { s.Remember("home", "ALT"); s.AutoFix = fix; }))
                {
                    w.Probe.Works["ALT"] = FakeProbe.Both;
                    await w.App.TurnOn();
                    w.Probe.Works["ALT"] = fix ? "y" : "";
                    await w.App.CheckHealth();
                    await w.App.CheckHealth();
                    Check.Same(Mode.Problem, w.State.Mode);
                    Check.List(w.Engine.Started, "ALT");
                    Check.List(w.Notices.Select(n => n.ToString()), "Broke");
                    Check.Same("Проверка не может открыть " + (fix ? "Discord" : "YouTube и Discord") + ". Если у вас всё работает, ничего не меняйте, иначе подберите другую стратегию.", w.Said);
                    w.Probe.Works["ALT"] = FakeProbe.Both;
                    await w.App.CheckHealth();
                    Check.Same(Mode.On, w.State.Mode);
                }
        }

        [Test("the internet is gone: the strategy does not change")]
        public static async Task Lost()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Internet = false;
                await w.App.CheckHealth();
                Check.Same(Mode.On, w.State.Mode);
                Check.List(w.Engine.Started, "ALT");
                Check.Same("нет интернета", w.State.Note);
            }
        }

        [Test("another network: the strategy that worked there turns on")]
        public static async Task Move()
        {
            using (var w = new World(prepare: s => { s.Remember("home", "ALT"); s.Remember("work", "ALT2"); }))
            {
                w.Probe.Works["ALT"] = w.Probe.Works["ALT2"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Network = "work";
                await w.App.CheckHealth();
                Check.Same("ALT2", w.State.Strategy);
                w.Network = "home";
                await w.App.CheckHealth();
                Check.Same("ALT", w.State.Strategy);
            }
        }

        [Test("winws2 crashed: it is restarted")]
        public static async Task Restart()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Engine.Crash();
                await Check.Until(() => w.Engine.Started.Count == 2 && w.State.Mode == Mode.On, "the restart");
                Check.Same("ALT", w.Engine.Now);
            }
        }

        [Test("no core yet: it is downloaded at the first turn-on")]
        public static async Task Fresh()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            using (var w = new World(false, hub))
            {
                w.Probe.Works["general"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.Same("2.0.1", w.State.Core);
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("2.0.1", Settings.Load(Path.Combine(w.Root, @"data\settings.json")).CoreVersion);
            }
        }

        [Test("no core and GitHub is silent: a clear refusal")]
        public static async Task NoHub()
        {
            using (var w = new World(false))
            {
                await w.App.TurnOn();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.State.Download);
                Check.List(w.Notices.Select(n => n.ToString()), "CoreFailed");
                Check.That(!await w.App.LookForUpdate(), "the update counts as 'checked'");
            }
        }

        [Test("a core update on the go: the same strategy, a new folder, the old one is kept")]
        public static async Task Update()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            using (var w = new World(true, hub, s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.That(await w.App.LookForUpdate(), "not checked");
                Check.Same("2.0.1", w.State.Update?.Version);
                await w.App.UpdateCore();
                Check.Same("2.0.1", w.State.Core);
                Check.Same(null, w.State.Update);
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("2.0.1", w.Engine.LastCore.Version);
                Check.List(w.Notices.Select(n => n.ToString()), "Updated");
                Check.List(Directory.GetDirectories(Path.Combine(w.Root, "core")).Select(Path.GetFileName), "2.0.0", "2.0.1");
                await w.App.LookForUpdate();
                Check.Same(null, w.State.Update);
            }
        }

        [Test("things got worse with the new core: the previous one comes back")]
        public static async Task Rollback()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            using (var w = new World(true, hub, s => s.Remember("home", "ALT")))
            {
                w.Probe.Script = n => w.Engine.LastCore?.Version == "2.0.1" ? "" : FakeProbe.Both;
                await w.App.TurnOn();
                await w.App.LookForUpdate();
                await w.App.UpdateCore();
                Check.Same("2.0.0", w.State.Core);
                Check.Same("2.0.0", w.App.Settings.CoreVersion);
                Check.Same(Mode.On, w.State.Mode);
                Check.List(w.Notices.Select(n => n.ToString()), "RolledBack");
            }
        }

        [Test("the update download broke off: the bypass keeps working")]
        public static async Task UpdateCut()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")) { Cut = true })
            using (var w = new World(true, hub, s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                await w.App.LookForUpdate();
                await w.App.UpdateCore();
                Check.Same("ALT", w.Engine.Now);
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("2.0.0", w.State.Core);
                Check.Same(null, w.State.Download);
            }
        }

        [Test("the bypass restarts after a change of domains, a turned off one is left alone")]
        public static async Task Apply()
        {
            using (var w = new World(prepare: s => s.Remember("home", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.Restart();
                Check.Same(0, w.Engine.Started.Count);
                await w.App.TurnOn();
                await w.App.Restart();
                Check.List(w.Engine.Started, "ALT", "ALT");
            }
        }
    }
}
