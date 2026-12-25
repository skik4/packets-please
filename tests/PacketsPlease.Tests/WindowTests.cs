using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PacketsPlease.Core;
using PacketsPlease.Scene;
using PacketsPlease.UI;

namespace PacketsPlease.Tests
{
    /// <summary>Окно без экрана: снимки каждого состояния и долгая жизнь сцены.</summary>
    [Alone]
    static class WindowTests
    {
        public static string Shots;

        sealed class Shell : IShell
        {
            public Controller Control { get; }
            public bool Autostart { get; private set; } = true;
            public readonly List<string> Asked = new List<string>();
            public Shell(string[] names = null)
            {
                var root = Temp.Folder("window");
                var real = names ?? new[] { "general", "general (ALT)", "general (ALT2)", "general (ALT3)", "general (ALT9)", "general (ALT11)", "general (FAKE TLS AUTO ALT2)" };
                FakeCore.Make(Path.Combine(root, @"core\2.0.0"), "2.0.0", real).Domains = new[] { "example.com", "forum.example.org" };
                var settings = Settings.Load(Path.Combine(root, "settings.json"));
                settings.CoreVersion = "2.0.0";
                settings.Strategy = "ALT11";
                settings.CoreChecked = DateTime.Today.AddHours(14).AddMinutes(10);
                var engine = new FakeEngine();
                Control = new Controller(engine, new FakeProbe(engine), new Updater(Path.Combine(root, "core"), root, "http://127.0.0.1:1/"), settings, Path.Combine(root, "core"), () => "дом");
            }
            public void SetAutostart(bool on) { Autostart = on; Asked.Add("autostart"); }
            public void TurnOn() => Asked.Add("on");
            public void Uninstall() => Asked.Add("uninstall");
            public void OpenLog() => Asked.Add("log");
            public void Leave() => Asked.Add("leave");
        }

        static Snapshot Now(Mode mode, bool yt = false, bool dc = false, Action<Snapshot> more = null)
        {
            var wait = mode == Mode.Checking || mode == Mode.Searching;
            var s = new Snapshot { Mode = mode, Strategy = "ALT11", Core = "2.0.0", CheckedAt = DateTime.Today.AddHours(14).AddMinutes(10), YouTube = wait ? SiteState.Waiting : yt ? SiteState.Open : SiteState.Closed, Discord = wait ? SiteState.Waiting : dc ? SiteState.Open : SiteState.Closed };
            more?.Invoke(s);
            return s;
        }

        static void Save(MainWindow window, string name)
        {
            if (Shots == null) return;
            using (var picture = window.Picture()) picture.Save(Path.Combine(Shots, name + ".png"), ImageFormat.Png);
        }

        static void Beats(MainWindow window, int count) { for (var i = 0; i < count; i++) window.Beat(); }

        [Test("снимки всех состояний и листов")]
        public static void States()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                window.Rescale(1);
                void Pose(string name, Snapshot s) { window.Apply(s); window.Stage.Jump(s.Mode); window.Beat(); Save(window, name); }
                Pose("off", Now(Mode.Off));
                Pose("checking", Now(Mode.Checking));
                Pose("on", Now(Mode.On, true, true));
                Pose("problem", Now(Mode.Problem, false, true));
                window.Turn(Page.Settings);
                Save(window, "settings");
                window.Turn(Page.Domains);
                Save(window, "domains");
                window.Ask(new MainWindow.Question { Title = "Уже работает другой обход", Text = "Два обхода сразу мешают друг другу.\nC:\\Games\\zapret-discord-youtube\\bin\\winws2.exe", Yes = "Остановить его", No = "Не трогать", Third = "Открыть страницу загрузки" });
                Save(window, "question");
                window.Turn(Page.Main);
                Pose("update", Now(Mode.On, true, true, s => { s.Strategy = "FAKE TLS AUTO ALT2"; s.Update = new Release { Version = "2.0.1" }; }));
                Pose("update-app", Now(Mode.On, true, true, s => { s.Strategy = "ALT11"; s.NewApp = new Release { Version = "0.2.0" }; s.Update = new Release { Version = "2.0.1" }; }));
                window.Turn(Page.Settings);
                Save(window, "settings-app");
                window.Turn(Page.Main);
                window.Tell("Сайты открываются и без обхода. Возможно, включён VPN.");
                Save(window, "telegram");
                window.Tell("Стратегия FAKE TLS AUTO ALT4 перестала работать, теперь FAKE TLS AUTO ALT2, но YouTube не открывается.");
                Save(window, "telegram-long");
                window.Tell(null);
                Pose("download", Now(Mode.Checking, false, false, s => { s.Strategy = null; s.Download = 0.45; }));
            }
        }

        [Test("время проверки ядра после перезапуска показано по местным часам")]
        public static void LocalTime()
        {
            var file = Path.Combine(Temp.Folder(), "settings.json");
            var now = DateTime.Now;
            var settings = Settings.Load(file);
            settings.CoreChecked = now;
            settings.Save();
            Check.Same(now.ToString("dd HH:mm:ss"), Settings.Load(file).CoreChecked.Value.ToString("dd HH:mm:ss"));
        }

        [Test("снимки при 125, 150 и 200 процентах")]
        public static void Scales()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
                foreach (var scale in new[] { 1.25f, 1.5f, 2f })
                {
                    window.Rescale(scale);
                    window.Apply(Now(Mode.On, true, true));
                    window.Stage.Jump(Mode.On);
                    window.Beat();
                    Check.Same((int)Math.Round(680 * scale), window.ClientSize.Width, "ширина");
                    Save(window, "scale" + (int)(scale * 100));
                }
        }

        [Test("включение: посетитель, страницы, штамп и только потом «проход открыт»")]
        public static void Enabling()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                window.Rescale(1);
                var s = window.Stage;
                window.Apply(Now(Mode.Off));
                Check.Same(Art.Closed, s.Pass.Spread, "до включения паспорт закрыт;");
                window.Apply(Now(Mode.Checking));
                var pages = new HashSet<int>();
                for (var i = 0; i < 400; i++) { window.Beat(); pages.Add(s.Pass.Spread); if (i % 20 == 0 && i < 200) Save(window, "enable" + i.ToString("000")); }
                Check.That(pages.Contains(0) && pages.Contains(1) && pages.Contains(2) && !pages.Contains(Art.Visa), "страницы: " + string.Join(",", pages));
                Check.Same(Mode.Checking, s.View);
                window.Apply(Now(Mode.On, true, true));
                var beats = 0;
                while (s.View != Mode.On && beats++ < 200) window.Beat();
                Check.Same("ПРОПУЩЕНО", s.Pass.Ink);
                Check.Same(Art.Visa, s.Pass.Spread, "разворот");
                Check.That(beats < 50, "штамп ждали тактов: " + beats);
                Save(window, "stamped");
            }
        }

        [Test("подбор: на стол ложатся те бумаги, которые проверяет программа")]
        public static void Searching()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                window.Rescale(1);
                var s = window.Stage;
                window.Apply(Now(Mode.Off));
                window.Apply(Now(Mode.Searching));
                Beats(window, 90);
                var names = new[] { "general", "ALT", "FAKE TLS AUTO ALT2", "ALT11" };
                for (var i = 0; i < names.Length; i++)
                {
                    var n = i;
                    window.PaperLaid(names[i], i + 1, 24);
                    window.Apply(Now(Mode.Searching, more: x => { x.Trying = names[n]; x.Step = n + 1; x.Total = 24; }));
                    Beats(window, 30);
                    Check.Same(names[i].ToUpperInvariant(), s.Sheet?.Name, "бумага");
                    Save(window, "search" + i + "a");
                    window.PaperJudged(i == names.Length - 1);
                    Beats(window, 24);
                    Check.Same(i == names.Length - 1 ? "" : "ОТКАЗ", s.Sheet.Ink, names[i]);
                    Save(window, "search" + i + "b");
                }
                window.Apply(Now(Mode.On, true, true));
                Beats(window, 90);
                Check.Same(Mode.On, s.View);
                Check.That(s.Sheet == null && s.Pile.Count == 0, "бумаги остались на столе");
                Check.Same("ПРОПУЩЕНО", s.Pass.Ink);
            }
        }

        [Test("подбор быстрее анимации: сцена догоняет и не застревает")]
        public static void Hurry()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                var s = window.Stage;
                window.Apply(Now(Mode.Off));
                window.Apply(Now(Mode.Searching));
                for (var i = 0; i < 24; i++) { window.PaperLaid("ALT" + i, i + 1, 24); window.Beat(); window.PaperJudged(i == 23); }
                window.Apply(Now(Mode.On, true, true));
                Beats(window, 260);
                Check.Same(Mode.On, s.View);
                Check.That(s.Sheet == null, "бумага осталась");
            }
        }

        [Test("смена: очередь идёт, на столе паспорт того, кто у окна, никто ни с кем не пересекается")]
        public static void Shift()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                var s = window.Stage;
                window.Apply(Now(Mode.On, true, true));
                s.Jump(Mode.On);
                var seen = new HashSet<int>();
                var passed = 0;
                for (var i = 0; i < 6000; i++)
                {
                    window.Beat();
                    if (s.Guest != null) seen.Add(s.Guest.I);
                    if (s.Green == Stage.Drop) { passed++; Check.Same(s.Guest?.I ?? -1, s.Pass.I, "штамп в чужой паспорт;"); }
                    if (s.Guest != null && s.Exit != null) Check.That(s.Exit.X - s.Guest.X > 60, "у окна двое: " + s.Guest.X + " и " + s.Exit.X);
                    for (var j = 1; j < s.Line.Count; j++) Check.That(s.Line[j].T - s.Line[j - 1].T > 5, "в очереди наступают на ноги");
                    if (Shots != null && i < 260 && i % 10 == 0) Save(window, "shift" + i.ToString("000"));
                }
                Check.That(seen.Count >= 18, "за пять минут прошло " + seen.Count);
                Check.That(s.Line.Count < 60, "очередь растёт: " + s.Line.Count);
            }
        }

        [Test("тысяча случайных переключений: сцена всегда приходит к настоящему состоянию")]
        public static void Mash()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                var random = new Random(3);
                var modes = new[] { Mode.Off, Mode.Checking, Mode.Searching, Mode.On, Mode.Problem };
                for (var round = 0; round < 1000; round++)
                {
                    var mode = modes[random.Next(5)];
                    window.Apply(Now(mode, mode == Mode.On, mode == Mode.On));
                    if (random.Next(3) == 0) window.PaperLaid("ALT" + round % 14, round % 24 + 1, 24);
                    if (random.Next(3) == 0) window.PaperJudged(random.Next(2) == 0);
                    for (var i = random.Next(30); i > 0; i--) window.Stage.Tick();
                    if (round % 50 != 49) continue;
                    for (var i = 0; i < 700 && window.Stage.View != mode; i++) window.Stage.Tick();
                    Check.Same(mode, window.Stage.View, "проход " + round + ":");
                    window.Beat();
                }
            }
        }

        [Test("у каждой точки каждого слоя есть краска")]
        public static void Colours()
        {
            var layers = new List<(string, char[][], int[])> { ("стол", Art.Desk().Grid, Palette.Desk), ("кабинка", Art.Booth().Grid, Palette.Booth), ("коридор", Art.Corridor().Grid, Palette.Corridor), ("штора", Art.Shutter(1).Grid, Palette.Shutter), ("улица", Art.Street(true, true, 'k').Grid, Palette.Street) };
            for (var k = 0; k < 8; k++)
            {
                layers.Add(("человек " + k, Art.Person(k), Palette.Person(k)));
                layers.Add(("обложка " + k, Art.CoverArt(k), Palette.PassportOf(k)));
                layers.Add(("виза " + k, Art.PageArt(Art.Visa, 0, k, "ПРОПУЩЕНО"), Palette.PassportOf(k)));
                layers.Add(("бумага " + k, Art.PaperArt(k, k, 3, "ALT2", "ОТКАЗ", 24), Palette.Papers));
            }
            foreach (var (name, grid, colors) in layers)
            {
                var missing = grid.SelectMany(r => r).Where(c => c != '.' && colors[c] == 0).Distinct().ToArray();
                Check.That(missing.Length == 0, name + ": нет красок " + new string(missing));
            }
        }

        [Test("такт с перерисовкой укладывается в малую долю времени")]
        public static void Speed()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
                foreach (var scale in new[] { 1f, 1.5f, 2f })
                {
                    window.Rescale(scale);
                    window.Apply(Now(Mode.On, true, true));
                    window.Stage.Jump(Mode.On);
                    Beats(window, 300);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Beats(window, 600);
                    var each = watch.Elapsed.TotalMilliseconds / 600;
                    Suite.Line("         масштаб " + scale * 100 + " %: " + each.ToString("0.00") + " мс на такт из 50");
                    Check.That(each < 12, "слишком долго");
                }
        }
    }
}
