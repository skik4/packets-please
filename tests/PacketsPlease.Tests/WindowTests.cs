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
    /// <summary>The window without a screen: shots of every state and the long life of the scene.</summary>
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
                Control = new Controller(engine, new FakeProbe(engine), new Updater(Path.Combine(root, "core"), root, "http://127.0.0.1:1/"), settings, Path.Combine(root, "core"), () => "home");
            }
            public void SetAutostart(bool on) { Autostart = on; Asked.Add("autostart"); }
            public void TurnOn() => Asked.Add("on");
            public void Uninstall() => Asked.Add("uninstall");
            public void OpenLog() => Asked.Add("log");
            public void Browse(string url) => Asked.Add(url);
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

        [Test("shots of all states and sheets")]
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
                window.Turn(Page.About);
                Save(window, "about");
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
                window.Tell("Проверка не может открыть YouTube и Discord. Если у вас всё работает, ничего не меняйте, иначе подберите другую стратегию.");
                Save(window, "telegram-doubt");
                window.Tell(null);
                Pose("download", Now(Mode.Checking, false, false, s => { s.Strategy = null; s.Download = 0.45; }));
            }
        }

        [Test("the time of the core check is shown in local time after a restart")]
        public static void LocalTime()
        {
            var file = Path.Combine(Temp.Folder(), "settings.json");
            var now = DateTime.Now;
            var settings = Settings.Load(file);
            settings.CoreChecked = now;
            settings.Save();
            Check.Same(now.ToString("dd HH:mm:ss"), Settings.Load(file).CoreChecked.Value.ToString("dd HH:mm:ss"));
        }

        [Test("shots at 125, 150 and 200 percent")]
        public static void Scales()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
                foreach (var scale in new[] { 1.25f, 1.5f, 2f })
                {
                    window.Rescale(scale);
                    window.Apply(Now(Mode.On, true, true));
                    window.Stage.Jump(Mode.On);
                    window.Beat();
                    Check.Same((int)Math.Round(680 * scale), window.ClientSize.Width, "width");
                    Save(window, "scale" + (int)(scale * 100));
                }
        }

        [Test("turning on: a visitor, pages, a stamp and only then 'the way is open'")]
        public static void Enabling()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                window.Rescale(1);
                var s = window.Stage;
                window.Apply(Now(Mode.Off));
                Check.That(s.Pass == null, "the desk is empty before turning on");
                window.Apply(Now(Mode.Checking));
                var pages = new HashSet<int>();
                for (var i = 0; i < 400; i++) { window.Beat(); if (s.Pass != null) pages.Add(s.Pass.Spread); if (i % 20 == 0 && i < 200) Save(window, "enable" + i.ToString("000")); }
                Check.That(pages.Contains(0) && pages.Contains(1) && pages.Contains(2) && !pages.Contains(Art.Visa), "pages: " + string.Join(",", pages));
                Check.Same(Mode.Checking, s.View);
                window.Apply(Now(Mode.On, true, true));
                var beats = 0;
                while (s.View != Mode.On && beats++ < 200) window.Beat();
                Check.Same(Stage.Yes, s.Pass.Ink);
                Check.Same(Art.Visa, s.Pass.Spread, "spread");
                Check.That(beats < 50, "ticks spent waiting for the stamp: " + beats);
                Save(window, "stamped");
            }
        }

        [Test("search: the papers put on the desk are the ones the program is checking")]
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
                    Check.Same(names[i].ToUpperInvariant(), s.Sheet?.Name, "paper");
                    Save(window, "search" + i + "a");
                    window.PaperJudged(i == names.Length - 1);
                    Beats(window, 24);
                    Check.Same(i == names.Length - 1 ? "" : Stage.No, s.Sheet.Ink, names[i]);
                    Save(window, "search" + i + "b");
                }
                window.Apply(Now(Mode.On, true, true));
                Beats(window, 90);
                Check.Same(Mode.On, s.View);
                Check.That(s.Sheet == null && s.Pile.Count == 0, "papers were left on the desk");
                Check.Same(Stage.Yes, s.Pass.Ink);
            }
        }

        [Test("the search is faster than the animation: the scene catches up and does not get stuck")]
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
                Check.That(s.Sheet == null, "a paper was left");
            }
        }

        [Test("the shift: the queue moves, the passport on the desk belongs to whoever is at the window, nobody runs into anybody")]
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
                    if (s.Green == Stage.Drop) { passed++; Check.Same(s.Guest?.I ?? -1, s.Pass.I, "a stamp in someone else's passport;"); }
                    if (s.Guest != null && s.Exit != null) Check.That(s.Exit.X - s.Guest.X > 60, "two people at the window: " + s.Guest.X + " and " + s.Exit.X);
                    for (var j = 1; j < s.Line.Count; j++) Check.That(s.Line[j].T - s.Line[j - 1].T > 5, "people step on each other's feet in the queue");
                    if (Shots != null && i < 260 && i % 10 == 0) Save(window, "shift" + i.ToString("000"));
                }
                Check.That(seen.Count >= 18, "passed in five minutes: " + seen.Count);
                Check.That(s.Line.Count < 60, "the queue is growing: " + s.Line.Count);
            }
        }

        [Test("turning off during a check is a break: no stamp, the papers go back, the shutter comes down")]
        public static void Break()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
                foreach (var mode in new[] { Mode.Checking, Mode.Searching })
                {
                    window.Rescale(1);
                    var s = window.Stage;
                    window.Apply(Now(mode));
                    s.Jump(mode);
                    if (mode == Mode.Searching) { window.PaperLaid("ALT", 1, 24); Beats(window, 20); window.PaperJudged(false); Beats(window, 40); window.PaperLaid("ALT2", 2, 24); }
                    Beats(window, 25);
                    var who = s.Guest.I;
                    window.Apply(Now(Mode.Off));
                    var beats = 0;
                    for (; !(s.Shutter == 1 && s.Settled) && beats < 200; beats++)
                    {
                        window.Beat();
                        Check.That(s.Red < Stage.Drop && s.Bad == "" && (s.Pass == null || s.Pass.Ink == ""), mode + ": a stamp during a break");
                        if (s.Shutter == 0) Check.Same("Перерыв.", s.Say);
                        else Check.That(s.Pass == null && s.Sheet == null && s.Pile.Count == 0, mode + ": the shutter is coming down on the papers");
                        if (beats % 6 == 0) Save(window, "break-" + mode + beats.ToString("00"));
                    }
                    Check.Same(who, s.Guest.I, "the visitor waits behind the shutter;");
                    Check.That(beats < 70, mode + ": ticks until the shutter is down: " + beats);
                }
        }

        [Test("turning off a working bypass: a red stamp, the papers go back, the visitor leaves and the next one comes")]
        public static void Refusal()
        {
            using (var window = new MainWindow(new Shell()) { Rehearsal = true })
            {
                window.Rescale(1);
                var s = window.Stage;
                window.Apply(Now(Mode.On, true, true));
                s.Jump(Mode.On);
                var who = s.Guest.I;
                window.Apply(Now(Mode.Off));
                int beats = 0, stamp = -1, gone = -1;
                bool left = false;
                for (; !(s.Settled && s.Guest != null) && beats < 400; beats++)
                {
                    window.Beat();
                    if (s.Bad == Stage.No && stamp < 0) stamp = beats;
                    if (s.Pass == null && gone < 0) gone = beats;
                    left |= s.Gone.Any(q => q.I == who);
                    if (beats % 5 == 0 && beats < 100) Save(window, "refusal" + beats.ToString("00"));
                }
                Check.That(stamp >= 0 && gone > stamp, "no refusal in the passport");
                Check.That(gone - stamp < 45, "ticks from the stamp to the empty desk: " + (gone - stamp));
                Check.That(left, "the one refused did not go home");
                Check.That(s.Guest.I > who, "the same person is at the window again");
                Check.Same(1.0, s.Shutter, "shutter");
            }
        }

        [Test("the shift gives the papers back soon after the stamp, the visitor blinks and looks around")]
        public static void Alive()
        {
            var s = new Stage();
            s.Jump(Mode.On);
            int stamp = -1, longest = 0, blinks = 0, looks = 0, breaths = 0;
            string eyes = "";
            var inhale = false;
            for (var i = 0; i < 6000; i++)
            {
                s.Tick();
                if (s.Green == Stage.Drop) stamp = i;
                if (s.Pass == null && stamp >= 0) { longest = Math.Max(longest, i - stamp); stamp = -1; }
                if (s.Eyes != eyes) { if (s.Eyes == "shut") blinks++; else if (s.Eyes != "") looks++; eyes = s.Eyes; }
                if (s.Inhale != inhale) { breaths++; inhale = s.Inhale; }
            }
            Check.That(longest > 0 && longest <= 55, "ticks from the stamp to the empty desk: " + longest);
            Check.That(blinks > 60 && looks > 25 && breaths > 150, "in five minutes: blinks " + blinks + ", looks aside " + looks + ", breaths " + breaths);
            // the seam between the head and the shoulders leaves no holes
            for (var k = 0; k < Art.Folk.Length; k++)
                foreach (var turn in new[] { -1, 0, 1 })
                {
                    var art = Art.Alive(Art.Person(k), k, turn, true);
                    var top = Array.FindIndex(art, r => r[Art.Hx * 2] != '.');
                    Check.That(top < 60, "person " + k + ": no head");
                    for (var y = Math.Max(40, top); y < art.Length; y++) Check.That(art[y][Art.Hx * 2] != '.', "person " + k + ": a hole at " + y);
                }
        }

        [Test("the street: people are bored in different ways, some give up, the guards relieve each other and no post is ever empty")]
        public static void Street()
        {
            foreach (var mode in new[] { Mode.Off, Mode.On })
            {
                var s = new Stage();
                s.Jump(mode);
                var poses = new HashSet<Pose>();
                var faces = new HashSet<int>();
                var before = s.Line.ToList();
                int gone = 0, most = 0;
                for (var i = 0; i < 12000; i++)
                {
                    s.Tick();
                    foreach (var q in s.Line) poses.Add(q.Pose);
                    foreach (var g in s.Guards) { poses.Add(g.Pose); faces.Add(g.K); }
                    foreach (var q in before.Except(s.Line).Where(q => q.T > 0))
                    {
                        gone++;
                        Check.That(q.T > 114, "someone near the booth gave up at " + q.T);
                    }
                    before = s.Line.ToList();
                    most = Math.Max(most, s.Line.Count(q => q.Pose != Pose.None));
                    Check.Same(48, s.Line.Count, "people in the queue");
                    for (var j = 1; j < s.Line.Count; j++) Check.That(s.Line[j].T - s.Line[j - 1].T > 5, "people step on each other's feet in the queue");
                    foreach (var post in new[] { 169, 215 }) Check.That(s.Guards.Any(g => Math.Abs(g.X - post) < 12 && Math.Abs(g.Y - 30) < 12), "nobody is on guard at " + post);
                }
                Check.Same(Enum.GetValues(typeof(Pose)).Length, poses.Count, mode + ": poses");
                Check.That(gone > 5 && gone < 60, mode + ": gave up in ten minutes: " + gone);
                Check.That(most < 30, mode + ": the whole crowd fidgets: " + most);
                Check.Same(Art.Guards.Length, faces.Count, mode + ": guards");
            }
        }

        [Test("nobody is looking: everyone finishes what they were doing and stands still, a look wakes them up")]
        public static void Rest()
        {
            foreach (var mode in new[] { Mode.Off, Mode.On, Mode.Problem })
            {
                var s = new Stage();
                s.Jump(mode);
                for (var i = 0; i < 2500; i++) s.Tick();
                Check.That(s.Moving, mode + ": asleep while someone is looking");
                s.Resting = true;
                var beats = 0;
                while (s.Moving && beats++ < 1500) s.Tick();
                Check.That(!s.Moving, mode + ": does not fall asleep");
                Check.That(s.Gone.Count == 0 && s.Guards.Count == 2 && s.Line.All(q => !q.Go && q.Pose == Pose.None), mode + ": fell asleep in the middle of something");
                s.Resting = false;
                Check.That(s.Moving, mode + ": does not wake up");
            }
            var calm = new Stage { Calm = true };
            calm.Jump(Mode.On);
            calm.Resting = false;
            Check.That(!calm.Moving, "moves although animations are turned off in Windows");
        }

        [Test("a thousand random switches: the scene always arrives at the real state")]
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
                    Check.Same(mode, window.Stage.View, "the way " + round + ":");
                    window.Beat();
                }
            }
        }

        [Test("the clock shows the real time and day, the year stays 1982, it goes on while the scene stands still")]
        public static void Clock()
        {
            string Look(DateTime now) => string.Join("\n", Art.Clock(now).Grid.Select(r => new string(r)));
            var evening = new DateTime(2026, 12, 25, 19, 40, 0);
            // 25 December is a working day in 2028 too
            Check.Same(Look(evening), Look(evening.AddYears(2)), "the year has changed;");
            Check.That(Look(evening) != Look(evening.AddDays(1)), "the calendar shows the same day");
            Check.Same(1440, Enumerable.Range(0, 1440).Select(i => Look(evening.Date.AddMinutes(i))).Distinct().Count(), "different pictures in a day;");

            using (var window = new MainWindow(new Shell()) { Time = () => evening })
            {
                window.Stage.Calm = true;
                window.Apply(Now(Mode.Off, false, false));
                window.Strike();
                using (var before = window.Picture())
                {
                    evening = evening.AddMinutes(7);
                    window.Strike();
                    using (var after = window.Picture())
                    {
                        var changed = new List<Point>();
                        for (var y = 0; y < before.Height; y++)
                            for (var x = 0; x < before.Width; x++)
                                if (before.GetPixel(x, y) != after.GetPixel(x, y)) changed.Add(new Point(x, y));
                        Check.That(changed.Count > 5, "the clock stands still");
                        Check.That(changed.All(q => q.X > before.Width * 50 / 680 && q.X < before.Width * 88 / 680 && q.Y > before.Height * 290 / 476 && q.Y < before.Height * 308 / 476), "not only the flaps have changed");
                    }
                }
            }
        }

        [Test("every visitor has a passport, a paper and something to say, and does not come again too soon")]
        public static void Visitors()
        {
            var all = Art.Folk.Length;
            Check.Same(24, all, "visitors:");
            foreach (var (name, count) in new[] { ("Lat", Art.Lat.Length), ("Home", Art.Home.Length), ("Brings", Art.Brings.Length), ("Goals", Art.Goals.Length), ("Thanks", Stage.Thanks.Length), ("Regrets", Stage.Regrets.Length) })
                Check.Same(all, count, name + ":");
            Check.Same(all, Art.Folk.Select(f => f.Name).Distinct().Count(), "different names:");
            for (var k = 0; k < all; k++)
            {
                var name = Art.Folk[k].Name;
                Check.That(int.Parse(Art.Folk[k].Year) < Art.Year - 10, name + " is too young");
                Check.That(Art.Lat[k].Length <= 14, name + ": the surname does not fit the passport");
                Check.That(name.All(c => c == ' ' || Draw.Font.ContainsKey(c)), name + ": no letter in the font");
                foreach (var line in new[] { Stage.Thanks[k], Stage.Regrets[k] })
                    Check.That(Letters.Width(line, 18) + 18 <= 216, name + ": the bubble leaves the window: " + line);
            }
            var cast = Art.Cast;
            for (var k = 0; k < all; k++) Check.Same(cast.Length / all, cast.Count(c => c == k), Art.Folk[k].Name + " in the queue:");
            for (var i = 0; i < cast.Length; i++)
                for (var j = 1; j < 10; j++) Check.That(cast[i] != cast[(i + j) % cast.Length], Art.Folk[cast[i]].Name + " comes again after " + j);
        }

        [Test("the visitor in dark glasses leaves a red pill in the tray until he takes his papers back, and never smiles")]
        public static void Pill()
        {
            var s = new Stage { Pass = null };
            Check.That(Art.Pill(s) == null, "a pill without papers");
            for (var i = 0; i < Art.Cast.Length; i++)
            {
                s.Pass = new Passport { I = i };
                Check.Same(Art.Who(i) == Art.Cipher, Art.Pill(s) != null, "visitor " + i + ": the pill in the tray");
            }
            string Face(int who, string mood) => string.Join("\n", Art.Person(who, mood).Select(r => new string(r)));
            Check.Same(Face(Art.Cipher, "flat"), Face(Art.Cipher, "good"), "he smiles;");
            Check.That(Face(0, "flat") != Face(0, "good"), "nobody smiles");

            // a whole shift: while his papers are here, the pill is here too
            s = new Stage();
            s.Jump(Mode.On);
            int came = 0, left = 0;
            bool lay = false;
            for (var i = 0; i < 40000 && left < 2; i++)
            {
                s.Tick();
                var lies = Art.Pill(s) != null;
                if (lies && !lay) came++;
                if (!lies && lay)
                {
                    left++;
                    Check.That(s.Pass == null, "the pill is gone before the papers");
                }
                lay = lies;
            }
            Check.That(came > 0 && left > 0, "he came " + came + " times and left " + left);
        }

        [Test("every dot of every layer has a colour")]
        public static void Colours()
        {
            var layers = new List<(string, char[][], int[])> { ("desk", Art.Desk().Grid, Palette.Desk), ("booth", Art.Booth().Grid, Palette.Booth), ("corridor", Art.Corridor().Grid, Palette.Corridor), ("shutter", Art.Shutter(1).Grid, Palette.Shutter), ("street", Art.Street(true, true, 'k').Grid, Palette.Street) };
            for (var k = 0; k < Art.Folk.Length; k++) layers.Add(("person " + k, Art.Person(k), Palette.Person(k)));
            for (var day = new DateTime(2028, 1, 1); day.Year == 2028; day = day.AddDays(1)) layers.Add(("calendar " + day.ToString("MM-dd"), Art.Clock(day).Grid, Palette.Booth));
            for (var k = 0; k < Art.Folk.Length; k++)
            {
                layers.Add(("cover " + k, Art.CoverArt(k), Palette.PassportOf(k)));
                layers.Add(("visa " + k, Art.PageArt(Art.Visa, 0, k, Stage.Yes), Palette.PassportOf(k)));
                layers.Add(("paper " + k, Art.PaperArt(k % 8, k, 3, "ALT2", Stage.No, 24), Palette.Papers));
                layers.Add(("brought " + k, Art.PaperArt(Art.Brings[k], k), Palette.Papers));
                layers.Add(("photo " + k, Art.PageArt(Art.Visa, 1, k), Palette.PassportOf(k)));
            }
            var cipher = Array.IndexOf(Art.Cast, Art.Cipher);
            layers.Add(("pill", Art.Pill(new Stage { Pass = new Passport { I = cipher } }).Grid, Palette.Booth));
            foreach (var (name, grid, colors) in layers)
            {
                var missing = grid.SelectMany(r => r).Where(c => c != '.' && colors[c] == 0).Distinct().ToArray();
                Check.That(missing.Length == 0, name + ": no colours for " + new string(missing));
            }
        }

        [Test("a tick with repainting takes a small part of its time")]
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
                    Suite.Line("         scale " + scale * 100 + " %: " + each.ToString("0.00") + " ms per tick out of 50");
                    Check.That(each < 12, "too long");
                }
        }
    }
}
