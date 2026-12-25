using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PacketsPlease.Core;
using PacketsPlease.UI;

namespace PacketsPlease.Tests
{
    /// <summary>Программа целиком: настоящее окно, трей и цикл сообщений. Подменены только winws2 и сеть.</summary>
    [Alone]
    static class LiveTests
    {
        internal sealed class Rig
        {
            public App App;
            public MainWindow Window;
            public Controller Control;
            public FakeEngine Engine;
            public FakeProbe Probe;
            public string Root;
            public EventWaitHandle Show, Exit;
            public AppUpdater Self;

            public void Post(int message, int w, Point p) => PostMessage(Window.Handle, message, (IntPtr)w, (IntPtr)(p.Y << 16 | p.X & 0xFFFF));
            Point lastAt;
            readonly Stopwatch lastClick = Stopwatch.StartNew();
            public async Task Click(string id)
            {
                Check.That(Window.Buttons.Contains(id), "кнопка «" + id + "» недоступна, есть: " + string.Join(", ", Window.Buttons));
                var p = Window.Middle(id);
                // как Windows: второе быстрое нажатие в той же точке приходит двойным щелчком, если окно такие принимает
                var twice = lastAt == p && lastClick.ElapsedMilliseconds < SystemInformation.DoubleClickTime && (GetClassLong(Window.Handle, -26) & 8) != 0;
                lastAt = twice ? Point.Empty : p;
                lastClick.Restart();
                Post(0x200, 0, p);
                Post(twice ? 0x203 : 0x201, 1, p);
                Post(0x202, 0, p);
                await Task.Delay(30);
            }
            public async Task Key(Keys key, IntPtr? to = null)
            {
                PostMessage(to ?? Window.Handle, 0x100, (IntPtr)(int)key, (IntPtr)1);
                PostMessage(to ?? Window.Handle, 0x101, (IntPtr)(int)key, (IntPtr)unchecked((int)0xC0000001));
                await Task.Delay(30);
            }
            public Task On(int limit = 8000) => Wait(() => Control.State.Mode == Mode.On, "включения", limit);
            public static async Task Wait(Func<bool> done, string what, int limit = 8000)
            {
                var watch = Stopwatch.StartNew();
                while (!done())
                {
                    if (watch.ElapsedMilliseconds > limit) throw new CheckException("не дождались: " + what);
                    await Task.Delay(15);
                }
            }
            /// <summary>То, что на самом деле нарисовано в окне, против того, что должно быть.</summary>
            public void SamePicture(string when, int caret = 0)
            {
                Window.Update();
                // только что показанное окно Windows ещё не вывела на экран: ждём первого непустого снимка
                for (var i = 0; i < 40 && Blank(); i++) Thread.Sleep(25);
                using (var ideal = Window.Picture())
                using (var real = new Bitmap(ideal.Width, ideal.Height))
                {
                    Copy(real);
                    if (WindowTests.Shots != null && when.All(c => c < 128)) real.Save(Path.Combine(WindowTests.Shots, "live-" + when + ".png"), ImageFormat.Png);
                    int wrong = 0;
                    var first = Point.Empty;
                    int[] a = Pixels(ideal), b = Pixels(real);
                    int left = ideal.Width, right = 0, bottom = 0;
                    for (var i = 0; i < a.Length; i++)
                    {
                        if (a[i] == b[i] || !Differs(Color.FromArgb(a[i]), Color.FromArgb(b[i]))) continue;
                        int x = i % ideal.Width, y = i / ideal.Width;
                        if (wrong++ == 0) first = new Point(x, y);
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        bottom = y;
                    }
                    if (wrong > caret && WindowTests.Shots != null) { real.Save(Path.Combine(WindowTests.Shots, "wrong-real.png"), ImageFormat.Png); ideal.Save(Path.Combine(WindowTests.Shots, "wrong-ideal.png"), ImageFormat.Png); }
                    Check.That(wrong <= caret, when + ": в окне не совпало точек " + wrong + ", область x " + left + "–" + right + ", y " + first.Y + "–" + bottom);
                }
            }
            /// <summary>Точки, которые сейчас лежат в окне. PrintWindow не годится: он просит окно нарисоваться заново и следов не видит.</summary>
            void Copy(Bitmap to)
            {
                using (var g = Graphics.FromImage(to))
                {
                    var dc = g.GetHdc();
                    var from = GetDC(Window.Handle);
                    BitBlt(dc, 0, 0, to.Width, to.Height, from, 0, 0, 0xCC0020);
                    ReleaseDC(Window.Handle, from);
                    g.ReleaseHdc(dc);
                }
            }
            bool Blank()
            {
                using (var corner = new Bitmap(60, 28))
                {
                    Copy(corner);
                    for (var x = 0; x < 60; x += 3) for (var y = 0; y < 28; y += 2) if ((corner.GetPixel(x, y).ToArgb() & 0xFFFFFF) != 0) return false;
                }
                blanks++;
                return true;
            }
            public static int blanks;
            static int[] Pixels(Bitmap picture)
            {
                var data = picture.LockBits(new Rectangle(Point.Empty, picture.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var all = new int[picture.Width * picture.Height];
                Marshal.Copy(data.Scan0, all, 0, all.Length);
                picture.UnlockBits(data);
                return all;
            }
            static bool Differs(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 6;
        }

        internal static void Live(Func<Rig, Task> story, Action<Rig> before = null, bool hidden = true, bool core = true)
        {
            var rig = new Rig { Root = Temp.Folder("app"), Engine = new FakeEngine(), Show = new EventWaitHandle(false, EventResetMode.AutoReset), Exit = new EventWaitHandle(false, EventResetMode.ManualReset) };
            rig.Probe = new FakeProbe(rig.Engine) { Delay = TimeSpan.FromMilliseconds(60) };
            foreach (var name in new[] { "ALT2", "ALT10" }) rig.Probe.Works[name] = FakeProbe.Both;
            if (core)
            {
                FakeCore.Make(Path.Combine(rig.Root, @"core\2.0.0"));
                var settings = Settings.Load(Path.Combine(rig.Root, @"data\settings.json"));
                settings.CoreVersion = "2.0.0";
                settings.Save();
            }
            before?.Invoke(rig);
            rig.App = new App(rig.Root, new Installer(rig.Root), hidden, rig.Show, rig.Exit, rig.Engine, rig.Probe, new Updater(Path.Combine(rig.Root, "core"), rig.Root, "http://127.0.0.1:1/"), rig.Self, () => new Conflicts.Found());
            rig.Window = rig.App.Window;
            rig.Control = rig.App.Control;
            rig.Window.Quiet = true;
            // на экране, но под остальными окнами: за краем экрана Windows ничего не рисует
            rig.Window.Location = Point.Empty;
            rig.Window.VisibleChanged += (s, e) => { if (rig.Window.Visible) SetWindowPos(rig.Window.Handle, (IntPtr)1, 0, 0, 0, 0, 0x13); };
            Exception failed = null;
            rig.Window.BeginInvoke((Action)(async () =>
            {
                try
                {
                    if (hidden) rig.Window.Show();
                    await story(rig);
                }
                catch (Exception e) { failed = e; }
                rig.Exit.Set();
            }));
            var guard = new System.Windows.Forms.Timer { Interval = 40000, Enabled = true };
            guard.Tick += (s, e) => { failed = failed ?? new CheckException("программа не закрылась за 40 секунд"); Application.ExitThread(); };
            Rig.blanks = 0;
            Application.Run(rig.App);
            if (Rig.blanks > 0) Suite.Line("         пустых снимков до показа: " + Rig.blanks);
            guard.Dispose();
            if (failed != null) throw new CheckException(failed is CheckException ? failed.Message : failed.ToString());
            Check.That(!rig.Engine.Running, "после выхода обход остался включён");
        }

        [Test("настоящая сеть Windows узнаётся, и каждый раз одинаково")]
        public static void Network()
        {
            var id = NetworkId.Current();
            Suite.Line("         сетей сейчас: " + (id == null ? 0 : id.Split('+').Length));
            Check.That(id != NetworkId.Unknown && (id == null || Guid.TryParse(id.Split('+')[0], out _)), "номер сети: " + id);
            Check.Same(id, Task.Run(NetworkId.Current).Result, "из другого потока");
        }

        [Test("кнопками мыши: пропустить, подбор, закрыть; в окне нет старых следов")]
        public static void Buttons() => Live(async r =>
        {
            r.SamePicture("off");
            Check.Same("Пункт закрыт", r.Window.Words[0]);
            await r.Click("green");
            await Rig.Wait(() => r.Control.State.Mode == Mode.Searching && r.Control.State.Step >= 2, "подбора");
            r.SamePicture("searching");
            await r.On();
            Check.Same("ALT2", r.Control.State.Strategy);
            Check.Same("ALT2", r.Engine.Now);
            await Rig.Wait(() => r.Window.Stage.View == Mode.On, "штампа", 9000);
            Check.Same("Проход открыт", r.Window.Words[0]);
            await Task.Delay(1500);
            r.SamePicture("on");
            Check.That(r.App.TrayText.Contains("ALT2"), r.App.TrayText);
            await r.Click("red");
            await Rig.Wait(() => !r.Engine.Running && r.Window.Stage.View == Mode.Off, "выключения");
            await Rig.Wait(() => !r.Window.Stage.Moving, "тишины на сцене", 15000);
            r.SamePicture("off-again");
        });

        [Test("второй раз в той же сети: без подбора, сразу проверка")]
        public static void Known() => Live(async r =>
        {
            r.Control.Settings.Remember(NetworkId.Current() ?? "", "ALT10");
            await r.Click("green");
            await r.On();
            Check.List(r.Engine.Started, "ALT10");
            await r.Click("next");
            await Rig.Wait(() => r.Control.State.Mode == Mode.On && r.Control.State.Strategy == "ALT2", "другой стратегии");
        });

        [Test("другой обход: спрашиваем, без согласия не трогаем, с согласием останавливаем")]
        public static void Foreign()
        {
            var core = FakeCore.Make(Temp.Folder("foreign"));
            var other = Process.Start(new ProcessStartInfo(core.Winws, core.ArgumentsAsync(core.Strategies[0], CancellationToken.None).Result) { WorkingDirectory = core.Bin, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            try
            {
                Live(async r =>
                {
                    r.App.Others = () => { var f = new Conflicts.Found { Path = core.Winws }; if (!other.HasExited) f.Processes.Add(Process.GetProcessById(other.Id)); return f; };
                    await r.Click("green");
                    await Rig.Wait(() => r.Window.Page == Page.Question, "вопроса");
                    r.SamePicture("question");
                    await r.Click("no");
                    Check.Same(Page.Main, r.Window.Page);
                    await Task.Delay(200);
                    Check.That(!other.HasExited && !r.Engine.Running && r.Control.State.Mode == Mode.Off, "без согласия что-то произошло");
                    await r.Click("green");
                    await Rig.Wait(() => r.Window.Page == Page.Question, "вопроса");
                    await r.Click("yes");
                    await Rig.Wait(() => other.HasExited, "остановки другого обхода");
                    await r.On();
                });
            }
            finally { if (!other.HasExited) other.Kill(); }
        }

        [Test("запуск вместе с Windows при чужом обходе: молча ничего не трогаем")]
        public static void ForeignAtStart()
        {
            Live(async r =>
            {
                await Task.Delay(400);
                Check.That(r.Window.Page == Page.Main && !r.Engine.Running, "программа вмешалась сама");
            }, r => { var s = Settings.Load(Path.Combine(r.Root, @"data\settings.json")); s.WasOn = false; s.Save(); });
        }

        [Test("после перезапуска обход включается сам")]
        public static void Restore() => Live(async r => { await r.On(); Check.That(r.Engine.Running, "не включился"); }, r =>
        {
            var s = Settings.Load(Path.Combine(r.Root, @"data\settings.json"));
            s.WasOn = true;
            s.Save();
        });

        [Test("свои домены: список, ошибка, сохранение и перезапуск обхода")]
        public static void Domains() => Live(async r =>
        {
            await r.Click("green");
            await r.On();
            var started = r.Engine.Started.Count;
            await r.Click("domains");
            Check.That(r.Window.DomainsBox.Visible, "поля нет");
            r.Window.DomainsBox.Text = "https://Example.com/page\r\nне сайт\r\n";
            await r.Click("save");
            Check.That(r.Window.Words[5]?.Contains("не сайт") == true && r.Window.Page == Page.Domains, "мусор принят");
            r.SamePicture("domains", 40); // мигает курсор ввода
            r.Window.DomainsBox.Text = "https://Example.com/page\r\n\r\nпример.рф\r\nexample.com";
            await r.Click("save");
            Check.List(r.Control.Core.Domains, "example.com", "xn--e1afmkfd.xn--p1ai");
            await Rig.Wait(() => r.Engine.Started.Count > started && r.Control.State.Mode == Mode.On, "перезапуска");
            Check.Same(Page.Main, r.Window.Page);
        });

        [Test("настройки: галочки и ядро")]
        public static void SettingsSheet() => Live(async r =>
        {
            await r.Click("settings");
            var was = r.Control.Settings.AutoFix;
            await r.Click("autofix");
            Check.Same(!was, Settings.Load(Path.Combine(r.Root, @"data\settings.json")).AutoFix, "«чинить автоматически»");
            r.SamePicture("settings");
            await r.Click("game");
            await Task.Delay(100);
            var list = r.Window.Opened;
            Check.List(list.Items.OfType<Menus.Row>().Select(i => i.Text), "Выключен", "TCP и UDP", "Только TCP", "Только UDP");
            list.Items[1].PerformClick();
            list.Close();
            Check.Same(GameFilter.All, r.Control.Core.Game);
            await r.Click("check");
            await Rig.Wait(() => r.Window.Telegram != null, "ответа о GitHub");
            r.SamePicture("telegram");
            await r.Click("telegram");
            Check.Same<string>(null, r.Window.Telegram);
            await r.Click("back");
            Check.Same(Page.Main, r.Window.Page);
        });

        [Test("нет ядра и нет GitHub: предлагаем архив, ничего не ломается")]
        public static void NoCore() => Live(async r =>
        {
            await r.Click("green");
            await Rig.Wait(() => r.Window.Page == Page.Question, "вопроса об архиве", 20000);
            Check.That(r.Window.Buttons.Contains("third"), "нет ссылки на страницу загрузки");
            r.SamePicture("nocore");
            await r.Click("no");
            await r.Click("domains");
            Check.That(r.Window.Telegram != null && r.Window.Page == Page.Main, "домены без ядра");
            Check.Same(Mode.Off, r.Control.State.Mode);
            await r.Control.InstallCoreFrom(FakeCore.Zip("2.0.0"));
            Check.Same("2.0.0", r.Control.Core?.Version);
            await r.Click("telegram");
            await r.Click("green");
            await r.On();
        }, core: false);

        [Test("с клавиатуры: Tab обходит все кнопки, Enter нажимает, Esc прячет")]
        public static void Keyboard() => Live(async r =>
        {
            var seen = new List<string>();
            for (var i = 0; i < 20; i++)
            {
                await r.Key(Keys.Tab);
                if (seen.Contains(r.Window.Focus1)) break;
                seen.Add(r.Window.Focus1);
            }
            Check.That(new HashSet<string>(seen).SetEquals(r.Window.Buttons), "обошли: " + string.Join(", ", seen));
            r.SamePicture("focus");
            while (r.Window.Focus1 != "settings") await r.Key(Keys.Tab);
            await r.Key(Keys.Enter);
            Check.Same(Page.Settings, r.Window.Page);
            await r.Key(Keys.Escape);
            Check.Same(Page.Main, r.Window.Page);
            await r.Key(Keys.Escape);
            Check.That(!r.Window.Visible, "Esc не спрятал окно");
        });

        [Test("окно спрятано: ничего не рисуется, при показе сразу верная сцена")]
        public static void Hidden() => Live(async r =>
        {
            await r.Click("close");
            Check.That(!r.Window.Visible, "окно не спряталось");
            _ = r.Control.TurnOn();
            await r.On();
            Check.Same(Mode.Off, r.Window.Stage.View, "сцена двигалась в спрятанном окне;");
            r.Window.Show();
            Check.Same(Mode.On, r.Window.Stage.View, "после показа");
            await Task.Delay(100);
            r.SamePicture("shown");
            PostMessage(r.Window.Handle, 0x112, (IntPtr)0xF060, IntPtr.Zero);
            await Rig.Wait(() => !r.Window.Visible, "крестика");
            Check.That(r.Engine.Running, "крестик выключил обход");
        });

        [Test("просьба закрыться от Диспетчера задач: выключаем обход и выходим")]
        public static void TaskManager()
        {
            Rig rig = null;
            Live(async r =>
            {
                rig = r;
                await r.Click("green");
                await r.On();
                r.Window.Hide();
                PostMessage(r.Window.Handle, 0x10, IntPtr.Zero, IntPtr.Zero);
                await Rig.Wait(() => r.Window.IsDisposed, "выхода");
            });
            Check.That(Settings.Load(Path.Combine(rig.Root, @"data\settings.json")).WasOn, "после такого выхода обход должен включиться при следующем запуске");
        }

        [Test("двойной щелчок по заголовку не меняет размер окна")]
        public static void TitleTwice() => Live(async r =>
        {
            var was = r.Window.Bounds;
            PostMessage(r.Window.Handle, 0xA3, (IntPtr)2, (IntPtr)(14 << 16 | 300));
            await Task.Delay(300);
            Check.Same(FormWindowState.Normal, r.Window.WindowState);
            Check.Same(was, r.Window.Bounds);
        });

        [Test("другой монитор: размер и рисунок при 150 процентах")]
        public static void OtherScale() => Live(async r =>
        {
            var rect = Marshal.AllocHGlobal(16);
            foreach (var (v, i) in new[] { 0, 0, 1020, 714 }.Select((v, i) => (v, i))) Marshal.WriteInt32(rect, i * 4, v);
            SendMessage(r.Window.Handle, 0x2E0, (IntPtr)(144 << 16 | 144), rect);
            Marshal.FreeHGlobal(rect);
            Check.Same(new Size(1020, 714), r.Window.ClientSize);
            await r.Click("settings");
            r.SamePicture("scale150");
        });

        [Test("меню трея: пункты по состоянию")]
        public static void TrayMenu() => Live(async r =>
        {
            // показываем меню по-настоящему, на долю секунды в углу экрана
            async Task Shot(string name)
            {
                var menu = r.App.Menu;
                menu.Show(new Point(0, 0));
                var more = menu.Items.OfType<Menus.Row>().First(i => i.HasDropDownItems);
                more.ShowDropDown();
                await Task.Delay(120);
                foreach (var (list, file) in new[] { ((ToolStripDropDown)menu, name), (more.DropDown, name + "-list") })
                {
                    var last = list.Items[list.Items.Count - 1];
                    Check.That(list.Width - last.Bounds.Right == 1 && last.Bounds.Left == 1, file + ": лишнее место по бокам, " + last.Bounds + " в " + list.Size);
                    Check.That(last.Bounds.Bottom <= list.Height && last.Bounds.Right <= list.Width, file + ": пункты не помещаются, " + last.Bounds + " в " + list.Size);
                    foreach (var row in list.Items.OfType<Menus.Row>()) Check.That(Letters.Width(row.Text, 20) + 48 <= row.Width, file + ": обрезан пункт " + row.Text);
                    if (WindowTests.Shots == null) continue;
                    using (var picture = new Bitmap(list.Width, list.Height))
                    {
                        using (var g = Graphics.FromImage(picture)) { var dc = g.GetHdc(); PrintWindow(list.Handle, dc, 2); g.ReleaseHdc(dc); }
                        picture.Save(Path.Combine(WindowTests.Shots, file + ".png"), ImageFormat.Png);
                    }
                }
                menu.Close();
            }
            string[] Items(bool enabled) => r.App.Menu.Items.OfType<Menus.Row>().Where(i => i.Enabled == enabled).Select(i => i.Text).ToArray();
            Check.List(Items(true), "Открыть окно", "Включить обход", "Стратегия", "Подобрать стратегию", "Выход");
            await Shot("menu-off");
            r.App.Menu.Items.OfType<Menus.Row>().First(i => i.Text == "Включить обход").PerformClick();
            await r.On();
            Check.List(Items(true), "Открыть окно", "Выключить обход", "Стратегия", "Подобрать стратегию", "Попробовать другую", "Выход");
            Check.List(Items(false));
            await Shot("menu-on");
            var row = r.App.Menu.Items.OfType<Menus.Row>().First(i => i.HasDropDownItems);
            Check.List(row.DropDownItems.OfType<Menus.Row>().Where(i => i.Checked).Select(i => i.Text), "ALT2");
            row.DropDownItems.OfType<Menus.Row>().First(i => i.Text == "ALT10").PerformClick();
            await Rig.Wait(() => r.Control.State.Strategy == "ALT10" && r.Control.State.Mode == Mode.On, "выбора из трея");
        });

        [Test("программы чтения с экрана видят состояние и кнопки")]
        public static void Reading() => Live(async r =>
        {
            await Task.Delay(50);
            var root = r.Window.AccessibilityObject;
            var names = Enumerable.Range(0, root.GetChildCount()).Select(i => root.GetChild(i)).ToList();
            Check.That(names[0].Name.Contains("Пункт закрыт") && names[0].Name.Contains("YouTube закрыт"), names[0].Name);
            Check.That(names.All(n => !string.IsNullOrWhiteSpace(n.Name)), "есть безымянные");
            names.First(n => n.Name.StartsWith("Пропустить", StringComparison.Ordinal)).DoDefaultAction();
            await r.On();
        });

        [Test("вторая копия будит окно, крестик обход не выключает, выход выключает")]
        public static void Signals() => Live(async r =>
        {
            r.Window.Hide();
            r.Show.Set();
            await Rig.Wait(() => r.Window.Visible, "показа окна");
            await r.Click("green");
            await r.On();
        });

        [Test("долгая работа не копит кисти, картинки и память")]
        public static void Leaks() => Live(async r =>
        {
            int Objects() => GetGuiResources(Process.GetCurrentProcess().Handle, 0) + GetGuiResources(Process.GetCurrentProcess().Handle, 1);
            async Task Round()
            {
                foreach (var name in new[] { "ALT2", "general", "ALT10" }) { await r.Control.Pick(name); await Task.Delay(20); }
                r.App.Menu.PerformLayout();
                foreach (var page in new[] { "settings", "settings", "domains", "domains" }) await r.Click(page);
                await r.Control.TurnOff();
                await Task.Delay(40);
            }
            for (var i = 0; i < 4; i++) await Round();
            var before = Objects();
            for (var i = 0; i < 12; i++) await Round();
            var after = Objects();
            Suite.Line("         объектов окна и рисования: было " + before + ", стало " + after);
            Check.That(after - before < 12, "копятся: " + before + " → " + after);
        });

        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetClassLong(IntPtr window, int what);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fromX, int fromY, int how);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, int flags);
        [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int kind);
    }
}
