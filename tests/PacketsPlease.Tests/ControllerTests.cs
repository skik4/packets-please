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
        /// <summary>Программа целиком, только без настоящих winws2, сети и GitHub.</summary>
        sealed class World : IDisposable
        {
            public readonly FakeEngine Engine = new FakeEngine();
            public readonly FakeProbe Probe;
            public readonly Controller App;
            public readonly ConcurrentQueue<Notice> Notices = new ConcurrentQueue<Notice>();
            public readonly ConcurrentQueue<Mode> Modes = new ConcurrentQueue<Mode>();
            public readonly ConcurrentQueue<string> Papers = new ConcurrentQueue<string>();
            public readonly string Root = Temp.Folder("app");
            public string Network = "дом", Said;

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
                App.PaperJudged += fits => Papers.Enqueue(fits ? "да" : "нет");
            }

            public Snapshot State => App.State;
            public void Dispose() => App.Dispose();
        }

        [Test("первое включение: подбор до первой подошедшей стратегии")]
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
                Check.List(w.Papers, "general 1/4", "нет", "ALT 2/4", "нет", "ALT2 3/4", "да");
                Check.List(w.App.Settings.Known("дом"), "ALT2");
                Check.That(w.App.Settings.WasOn, "не запомнено, что включено");
                Check.List(w.Modes.Select(m => m.ToString()), "Checking", "Searching", "On");
            }
        }

        [Test("второе включение: сразу известная стратегия, без подбора")]
        public static async Task Known()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT10")))
            {
                w.Probe.Works["ALT10"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.List(w.Engine.Started, "ALT10");
                Check.Same(Mode.On, w.State.Mode);
                await w.App.TurnOff();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.Engine.Now);
                Check.That(!w.App.Settings.WasOn, "осталось включённым");
            }
        }

        [Test("известная стратегия перестала работать: подбор начинается сам")]
        public static async Task KnownBroken()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT10")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.Same("ALT", w.State.Strategy);
                Check.Same(Mode.On, w.State.Mode);
            }
        }

        [Test("ответ есть, а скачивание обрывается: стратегия не засчитана")]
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

        [Test("ничего не подошло полностью: остаётся лучшая, состояние «проблема»")]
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

        [Test("не подошло ничего: выключено и сказано")]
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

        [Test("сайты открыты и так (VPN): подбор не мучает стратегии")]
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

        [Test("нет интернета: подбор не начинается, ничего не забыто")]
        public static async Task Offline()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
            {
                w.Probe.Internet = false;
                await w.App.Search();
                Check.Same(0, w.Engine.Started.Count);
                Check.List(w.Notices.Select(n => n.ToString()), "NoInternet");
                await w.App.TurnOn();
                Check.Same(Mode.On, w.State.Mode);
                Check.Same("нет интернета", w.State.Note);
                Check.List(w.App.Settings.Known("дом"), "ALT");
            }
        }

        [Test("«Попробовать другую»: следующая по списку, прежняя последней")]
        public static async Task Another()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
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

        [Test("нерекомендуемые стратегии пробуются последними")]
        public static void Order()
        {
            var all = new[] { new Strategy("a", "", false), new Strategy("bad", "", true), new Strategy("b", "", false), new Strategy("c", "", false) };
            Check.List(StrategySearch.Order(all, new[] { "c", "нет такой" }).Select(s => s.Name), "c", "a", "b", "bad");
            Check.List(StrategySearch.Order(all, new string[0], "b").Select(s => s.Name), "c", "bad", "a", "b");
        }

        [Test("стратегия не запускается: подбор идёт дальше")]
        public static async Task Crashing()
        {
            using (var w = new World())
            {
                w.Engine.Fails = n => n == "general" ? new CoreException("нет") : null;
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.Search();
                Check.Same("ALT", w.State.Strategy);
            }
        }

        [Test("выключение посреди подбора: всё остановлено, новых запусков нет")]
        public static async Task StopInside()
        {
            using (var w = new World())
            {
                w.Probe.Delay = TimeSpan.FromMilliseconds(60);
                var search = w.App.Search();
                await Check.Until(() => w.Engine.Started.Count >= 2, "второй запуск");
                await w.App.TurnOff();
                await search;
                var count = w.Engine.Started.Count;
                await Task.Delay(200);
                Check.Same(count, w.Engine.Started.Count, "запусков");
                Check.Same(null, w.Engine.Now);
                Check.Same(Mode.Off, w.State.Mode);
            }
        }

        [Test("сотня беспорядочных нажатий: побеждает последнее")]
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

        [Test("одна случайная неудача не считается поломкой")]
        public static async Task Blip()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                var from = w.Probe.Checks;
                w.Probe.Script = n => n <= from + 2 ? "" : null;
                await w.App.CheckHealth();
                Check.Same(Mode.On, w.State.Mode);
                Check.Same(0, w.Notices.Count, "уведомлений");
                Check.List(w.Engine.Started, "ALT");
            }
        }

        [Test("всё закрылось: другая стратегия находится сама")]
        public static async Task Fix()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Works["ALT"] = "";
                w.Probe.Works["ALT10"] = FakeProbe.Both;
                await w.App.CheckHealth();
                Check.Same("ALT10", w.State.Strategy);
                Check.List(w.Notices.Select(n => n.ToString()), "Fixed");
                Check.List(w.App.Settings.Known("дом"), "ALT10");
            }
        }

        [Test("программа сама сменила или перезапустила стратегию, а открыто не всё: говорит об этом один раз")]
        public static async Task PartlyFixed()
        {
            // автопочинка нашла только частично рабочую
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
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
            // сменилась сеть
            using (var w = new World(prepare: s => { s.Remember("дом", "ALT"); s.Remember("работа", "ALT2"); }))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                w.Probe.Works["ALT2"] = "y";
                await w.App.TurnOn();
                w.Network = "работа";
                await w.App.CheckHealth();
                await w.App.CheckHealth();
                Check.List(w.Notices.Select(n => n.ToString()), "Broke");
                Check.Same("Сеть сменилась, включена ALT2, но Discord не открывается.", w.Said);
            }
            // winws2 упал и поднялся
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Probe.Works["ALT"] = "y";
                w.Engine.Crash();
                await Check.Until(() => w.Notices.Count == 1, "сообщение после перезапуска");
                Check.Same("Обход перезапущен, но Discord не открывается.", w.Said);
            }
        }

        [Test("закрылся один сайт или починка запрещена: только сообщение, одно")]
        public static async Task Tell()
        {
            foreach (var fix in new[] { true, false })
                using (var w = new World(prepare: s => { s.Remember("дом", "ALT"); s.AutoFix = fix; }))
                {
                    w.Probe.Works["ALT"] = FakeProbe.Both;
                    await w.App.TurnOn();
                    w.Probe.Works["ALT"] = fix ? "y" : "";
                    await w.App.CheckHealth();
                    await w.App.CheckHealth();
                    Check.Same(Mode.Problem, w.State.Mode);
                    Check.List(w.Engine.Started, "ALT");
                    Check.List(w.Notices.Select(n => n.ToString()), "Broke");
                    w.Probe.Works["ALT"] = FakeProbe.Both;
                    await w.App.CheckHealth();
                    Check.Same(Mode.On, w.State.Mode);
                }
        }

        [Test("пропал интернет: стратегия не меняется")]
        public static async Task Lost()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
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

        [Test("другая сеть: включается стратегия, которая в ней работала")]
        public static async Task Move()
        {
            using (var w = new World(prepare: s => { s.Remember("дом", "ALT"); s.Remember("работа", "ALT2"); }))
            {
                w.Probe.Works["ALT"] = w.Probe.Works["ALT2"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Network = "работа";
                await w.App.CheckHealth();
                Check.Same("ALT2", w.State.Strategy);
                w.Network = "дом";
                await w.App.CheckHealth();
                Check.Same("ALT", w.State.Strategy);
            }
        }

        [Test("winws2 упал: перезапускается")]
        public static async Task Restart()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                w.Engine.Crash();
                await Check.Until(() => w.Engine.Started.Count == 2 && w.State.Mode == Mode.On, "перезапуск");
                Check.Same("ALT", w.Engine.Now);
            }
        }

        [Test("ядра ещё нет: скачивается при первом включении")]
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

        [Test("ядра нет и GitHub молчит: понятный отказ")]
        public static async Task NoHub()
        {
            using (var w = new World(false))
            {
                await w.App.TurnOn();
                Check.Same(Mode.Off, w.State.Mode);
                Check.Same(null, w.State.Download);
                Check.List(w.Notices.Select(n => n.ToString()), "CoreFailed");
                Check.That(!await w.App.LookForUpdate(), "обновление «проверено»");
            }
        }

        [Test("обновление ядра на ходу: та же стратегия, новая папка, старая хранится")]
        public static async Task Update()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            using (var w = new World(true, hub, s => s.Remember("дом", "ALT")))
            {
                w.Probe.Works["ALT"] = FakeProbe.Both;
                await w.App.TurnOn();
                Check.That(await w.App.LookForUpdate(), "не проверено");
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

        [Test("с новым ядром стало хуже: возвращается прежнее")]
        public static async Task Rollback()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")))
            using (var w = new World(true, hub, s => s.Remember("дом", "ALT")))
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

        [Test("загрузка обновления оборвалась: обход продолжает работать")]
        public static async Task UpdateCut()
        {
            using (var hub = new FakeGitHub(FakeCore.Zip("2.0.1")) { Cut = true })
            using (var w = new World(true, hub, s => s.Remember("дом", "ALT")))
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

        [Test("после смены доменов обход перезапускается, выключенный не трогается")]
        public static async Task Apply()
        {
            using (var w = new World(prepare: s => s.Remember("дом", "ALT")))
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
