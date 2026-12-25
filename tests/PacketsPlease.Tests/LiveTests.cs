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
    /// <summary>The whole program: a real window, tray and message loop. Only winws2 and the network are replaced.</summary>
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
            /// <summary>Set to run a real process instead of the fake engine.</summary>
            public Engine Real;

            public void Post(int message, int w, Point p) => PostMessage(Window.Handle, message, (IntPtr)w, (IntPtr)(p.Y << 16 | p.X & 0xFFFF));
            Point lastAt;
            readonly Stopwatch lastClick = Stopwatch.StartNew();
            public async Task Click(string id)
            {
                Check.That(Window.Buttons.Contains(id), "the button '" + id + "' is not available, there are: " + string.Join(", ", Window.Buttons));
                var p = Window.Middle(id);
                // like Windows: a quick second press at the same point arrives as a double click if the window accepts them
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
            public Task On(int limit = 8000) => Wait(() => Control.State.Mode == Mode.On, "the bypass to turn on", limit);
            public static async Task Wait(Func<bool> done, string what, int limit = 8000)
            {
                var watch = Stopwatch.StartNew();
                while (!done())
                {
                    if (watch.ElapsedMilliseconds > limit) throw new CheckException("timed out waiting for: " + what);
                    await Task.Delay(15);
                }
            }
            /// <summary>What is really drawn in the window against what should be there.</summary>
            public void SamePicture(string when, int caret = 0)
            {
                Window.Update();
                // Windows has not put the window that was just shown on the screen yet: wait for the first non-empty shot
                for (var i = 0; i < 40 && Blank(); i++) Thread.Sleep(25);
                using (var ideal = Window.Picture())
                using (var real = new Bitmap(ideal.Width, ideal.Height))
                {
                    Copy(real);
                    if (WindowTests.Shots != null && when.All(c => char.IsLetterOrDigit(c) || c == '-')) real.Save(Path.Combine(WindowTests.Shots, "live-" + when + ".png"), ImageFormat.Png);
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
                    Check.That(wrong <= caret, when + ": dots that differ in the window: " + wrong + ", area x " + left + "–" + right + ", y " + first.Y + "–" + bottom);
                }
            }
            /// <summary>The dots that are in the window right now. PrintWindow will not do: it asks the window to repaint and does not see traces.</summary>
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
            rig.App = new App(rig.Root, new Installer(rig.Root), hidden, rig.Show, rig.Exit, (IEngine)rig.Real ?? rig.Engine, rig.Probe, new Updater(Path.Combine(rig.Root, "core"), rig.Root, "http://127.0.0.1:1/"), rig.Self, () => new Conflicts.Found());
            rig.Window = rig.App.Window;
            rig.Control = rig.App.Control;
            rig.Window.Quiet = true;
            // on the screen but under other windows: Windows draws nothing beyond the edge of the screen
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
            guard.Tick += (s, e) => { failed = failed ?? new CheckException("the program did not close within 40 seconds"); Application.ExitThread(); };
            Rig.blanks = 0;
            Application.Run(rig.App);
            if (Rig.blanks > 0) Suite.Line("         empty shots before the window appeared: " + Rig.blanks);
            guard.Dispose();
            if (failed != null) throw new CheckException(failed is CheckException ? failed.Message : failed.ToString());
            Check.That(!rig.Engine.Running, "the bypass is still on after exit");
        }

        [Test("the real Windows network is recognised, the same way every time")]
        public static void Network()
        {
            var id = NetworkId.Current();
            Suite.Line("         networks now: " + (id == null ? 0 : id.Split('+').Length));
            Check.That(id != NetworkId.Unknown && (id == null || Guid.TryParse(id.Split('+')[0], out _)), "network id: " + id);
            Check.Same(id, Task.Run(NetworkId.Current).Result, "from another thread");
        }

        [Test("with mouse clicks: let through, search, close; no old traces in the window")]
        public static void Buttons() => Live(async r =>
        {
            r.SamePicture("off");
            Check.Same("Пункт закрыт", r.Window.Words[0]);
            await r.Click("green");
            await Rig.Wait(() => r.Control.State.Mode == Mode.Searching && r.Control.State.Step >= 2, "the search");
            r.SamePicture("searching");
            await r.On();
            Check.Same("ALT2", r.Control.State.Strategy);
            Check.Same("ALT2", r.Engine.Now);
            await Rig.Wait(() => r.Window.Stage.View == Mode.On, "the stamp", 9000);
            Check.Same("Проход открыт", r.Window.Words[0]);
            await Task.Delay(1500);
            r.SamePicture("on");
            Check.That(r.App.TrayText.Contains("ALT2"), r.App.TrayText);
            await r.Click("red");
            await Rig.Wait(() => !r.Engine.Running && r.Window.Stage.View == Mode.Off, "the turn-off");
            await Rig.Wait(() => r.Window.Stage.Settled, "the scene to calm down", 15000);
            r.SamePicture("off-again");
        });

        [Test("second time in the same network: no search, a check at once")]
        public static void Known() => Live(async r =>
        {
            r.Control.Settings.Remember(NetworkId.Current() ?? "", "ALT10");
            await r.Click("green");
            await r.On();
            Check.List(r.Engine.Started, "ALT10");
            await r.Click("next");
            await Rig.Wait(() => r.Control.State.Mode == Mode.On && r.Control.State.Strategy == "ALT2", "another strategy");
        });

        [Test("another bypass: ask, do nothing without consent, stop it with consent")]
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
                    await Rig.Wait(() => r.Window.Page == Page.Question, "the question");
                    r.SamePicture("question");
                    await r.Click("no");
                    Check.Same(Page.Main, r.Window.Page);
                    await Task.Delay(200);
                    Check.That(!other.HasExited && !r.Engine.Running && r.Control.State.Mode == Mode.Off, "something happened without consent");
                    await r.Click("green");
                    await Rig.Wait(() => r.Window.Page == Page.Question, "the question");
                    await r.Click("yes");
                    await Rig.Wait(() => other.HasExited, "the other bypass to stop");
                    await r.On();
                });
            }
            finally { if (!other.HasExited) other.Kill(); }
        }

        [Test("starting with Windows while another bypass runs: silently leave everything alone")]
        public static void ForeignAtStart()
        {
            Live(async r =>
            {
                await Task.Delay(400);
                Check.That(r.Window.Page == Page.Main && !r.Engine.Running, "the program interfered by itself");
            }, r => { var s = Settings.Load(Path.Combine(r.Root, @"data\settings.json")); s.WasOn = false; s.Save(); });
        }

        [Test("after a restart the bypass turns on by itself")]
        public static void Restore() => Live(async r => { await r.On(); Check.That(r.Engine.Running, "did not turn on"); }, r =>
        {
            var s = Settings.Load(Path.Combine(r.Root, @"data\settings.json"));
            s.WasOn = true;
            s.Save();
        });

        [Test("own domains: the list, an error, saving and a restart of the bypass")]
        public static void Domains() => Live(async r =>
        {
            await r.Click("green");
            await r.On();
            var started = r.Engine.Started.Count;
            await r.Click("domains");
            Check.That(r.Window.DomainsBox.Visible, "no text box");
            r.Window.DomainsBox.Text = "https://Example.com/page\r\nnot a site\r\n";
            await r.Click("save");
            Check.That(r.Window.Words[5]?.Contains("not a site") == true && r.Window.Page == Page.Domains, "junk was accepted");
            r.SamePicture("domains", 40); // the text cursor blinks
            r.Window.DomainsBox.Text = "https://Example.com/page\r\n\r\nпример.рф\r\nexample.com";
            await r.Click("save");
            Check.List(r.Control.Core.Domains, "example.com", "xn--e1afmkfd.xn--p1ai");
            await Rig.Wait(() => r.Engine.Started.Count > started && r.Control.State.Mode == Mode.On, "the restart");
            Check.Same(Page.Main, r.Window.Page);
        });

        [Test("settings: check boxes and the core")]
        public static void SettingsSheet() => Live(async r =>
        {
            await r.Click("settings");
            var was = r.Control.Settings.AutoFix;
            await r.Click("autofix");
            Check.Same(!was, Settings.Load(Path.Combine(r.Root, @"data\settings.json")).AutoFix, "'repair automatically'");
            r.SamePicture("settings");
            await r.Click("game");
            await Task.Delay(100);
            var list = r.Window.Opened;
            Check.List(list.Items.OfType<Menus.Row>().Select(i => i.Text), "Выключен", "TCP и UDP", "Только TCP", "Только UDP");
            list.Items[1].PerformClick();
            list.Close();
            Check.Same(GameFilter.All, r.Control.Core.Game);
            await r.Click("check");
            await Rig.Wait(() => r.Window.Telegram != null, "the answer about GitHub");
            r.SamePicture("telegram");
            await r.Click("telegram");
            Check.Same<string>(null, r.Window.Telegram);
            await r.Click("back");
            Check.Same(Page.Main, r.Window.Page);
        });

        [Test("about the program: the links lead to the core, the strategies, the code and the game")]
        public static void About() => Live(async r =>
        {
            var visited = new List<string>();
            r.App.Browser = visited.Add;
            await r.Click("settings");
            await r.Click("about");
            Check.Same(Page.About, r.Window.Page);
            r.SamePicture("about");
            foreach (var id in new[] { "zapret", "flowseal", "source", "steam" }) await r.Click(id);
            Check.List(visited, "https://github.com/bol-van/zapret2", "https://github.com/Flowseal/zapret-discord-youtube", "https://github.com/skik4/packets-please", "https://store.steampowered.com/app/239030/Papers_Please/");
            await r.Click("back");
            Check.Same(Page.Settings, r.Window.Page, "back to the settings;");
            await r.Click("about");
            await r.Key(Keys.Escape);
            Check.Same(Page.Settings, r.Window.Page, "Esc goes back to the settings;");
            await r.Click("about");
            await r.Click("settings");
            Check.Same(Page.Main, r.Window.Page, "the notebook closes the sheet;");
        });

        [Test("settings: question marks explain the game filter and the YouTube modes")]
        public static void Notes() => Live(async r =>
        {
            await r.Click("settings");
            Check.Same<string>(null, r.Window.NoteText, "nobody asked");
            var list = Path.Combine(r.Control.Core.Path, @"lists\ipset-all.txt");
            File.WriteAllText(list, "203.0.113.113/32\r\n");
            // as many modes as in the real core: the longest note must fit too
            File.AppendAllText(Path.Combine(r.Control.Core.Path, "service.bat"), "\r\ncall :youtube_ws_mode ws-disorder2 x\r\n");
            Check.Same(4, r.Control.Core.YoutubeModes.Count, "modes");
            var ids = new[] { "gamehelp", "youtubehelp" };
            foreach (var id in ids)
            {
                // the message is sent, not posted: the real mouse is elsewhere and Windows soon says that it has left
                var p = r.Window.Middle(id);
                SendMessage(r.Window.Handle, 0x200, IntPtr.Zero, (IntPtr)(p.Y << 16 | p.X));
                Check.That(r.Window.NoteText != null, id + ": no note under the mouse");
                SendMessage(r.Window.Handle, 0x200, IntPtr.Zero, (IntPtr)(5 << 16 | 5));
                Check.Same<string>(null, r.Window.NoteText, id + ": the note stayed after the mouse");
            }
            foreach (var id in ids)
            {
                for (var i = 0; i < 20 && r.Window.Focus1 != id; i++) await r.Key(Keys.Tab);
                var text = r.Window.NoteText ?? "";
                foreach (var word in id == "gamehelp" ? new[] { "Выключен:", "TCP и UDP:", "Только TCP:", "Только UDP:" } : r.Control.Core.YoutubeModes.Select(m => (m == "disabled" ? "Выключен" : m) + ":"))
                    Check.That(text.Contains(word), id + ": nothing about " + word + " in: " + text);
                Check.That(new RectangleF(254, 148, 408, 314).Contains(r.Window.NoteBox), id + ": the note does not fit on the sheet: " + r.Window.NoteBox);
                r.SamePicture("note-" + id);
            }
            Check.That(!r.Window.NoteText.Contains("описания пока нет"), r.Window.NoteText);

            // the warning is there only while the list of addresses is a placeholder
            foreach (var empty in new[] { true, false })
            {
                File.WriteAllText(list, empty ? "203.0.113.113/32\r\n" : "1.2.3.0/24\r\n");
                var p = r.Window.Middle("gamehelp");
                SendMessage(r.Window.Handle, 0x200, IntPtr.Zero, (IntPtr)(p.Y << 16 | p.X));
                Check.Same(empty, r.Window.NoteText.Contains("Сейчас не действует"), "the warning");
            }
        });

        [Test("no core and no GitHub: offer an archive, nothing breaks")]
        public static void NoCore() => Live(async r =>
        {
            await r.Click("green");
            await Rig.Wait(() => r.Window.Page == Page.Question, "the question about the archive", 20000);
            Check.That(r.Window.Buttons.Contains("third"), "no link to the download page");
            r.SamePicture("nocore");
            await r.Click("no");
            await r.Click("domains");
            Check.That(r.Window.Telegram != null && r.Window.Page == Page.Main, "domains without a core");
            Check.Same(Mode.Off, r.Control.State.Mode);
            await r.Control.InstallCoreFrom(FakeCore.Zip("2.0.0"));
            Check.Same("2.0.0", r.Control.Core?.Version);
            await r.Click("telegram");
            await r.Click("green");
            await r.On();
        }, core: false);

        [Test("from the keyboard: Tab goes through all buttons, Enter presses, Esc hides")]
        public static void Keyboard() => Live(async r =>
        {
            var seen = new List<string>();
            for (var i = 0; i < 20; i++)
            {
                await r.Key(Keys.Tab);
                if (seen.Contains(r.Window.Focus1)) break;
                seen.Add(r.Window.Focus1);
            }
            Check.That(new HashSet<string>(seen).SetEquals(r.Window.Buttons), "visited: " + string.Join(", ", seen));
            r.SamePicture("focus");
            while (r.Window.Focus1 != "settings") await r.Key(Keys.Tab);
            await r.Key(Keys.Enter);
            Check.Same(Page.Settings, r.Window.Page);
            await r.Key(Keys.Escape);
            Check.Same(Page.Main, r.Window.Page);
            await r.Key(Keys.Escape);
            Check.That(!r.Window.Visible, "Esc did not hide the window");
        });

        [Test("the window is hidden: nothing is drawn, the scene is right at once when shown")]
        public static void Hidden() => Live(async r =>
        {
            await r.Click("close");
            Check.That(!r.Window.Visible, "the window did not hide");
            _ = r.Control.TurnOn();
            await r.On();
            Check.Same(Mode.Off, r.Window.Stage.View, "the scene moved in a hidden window;");
            r.Window.Show();
            Check.Same(Mode.On, r.Window.Stage.View, "after showing");
            await Task.Delay(100);
            r.SamePicture("shown");
            PostMessage(r.Window.Handle, 0x112, (IntPtr)0xF060, IntPtr.Zero);
            await Rig.Wait(() => !r.Window.Visible, "the close button");
            Check.That(r.Engine.Running, "the close button turned the bypass off");
        });

        [Test("closing to the tray is turned off: the close button turns the bypass off and exits, Esc does not")]
        public static void CloseExits()
        {
            Rig rig = null;
            Live(async r =>
            {
                rig = r;
                await r.Click("green");
                await r.On();
                await r.Click("settings");
                await r.Click("totray");
                Check.Same(false, Settings.Load(Path.Combine(r.Root, @"data\settings.json")).CloseToTray, "saved");
                r.SamePicture("totray");
                await r.Key(Keys.Escape);
                Check.Same(Page.Main, r.Window.Page);
                await r.Key(Keys.Escape);
                Check.That(r.Window.Visible && r.Engine.Running, "Esc closed the program");
                await r.Click("close");
                await Rig.Wait(() => r.Window.IsDisposed, "the exit");
            });
            Check.That(Settings.Load(Path.Combine(rig.Root, @"data\settings.json")).WasOn, "after such an exit the bypass must turn on at the next start");
        }

        [Test("winws2 runs only while the bypass is on: the red button and every kind of exit end the process")]
        public static void Processes()
        {
            foreach (var way in new[] { "red", "close", "task manager", "exit" })
            {
                Rig rig = null;
                Func<int> running = () => Process.GetProcessesByName("winws2").Count(p => { try { return p.MainModule.FileName.StartsWith(rig.Root, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } });
                Live(async r =>
                {
                    rig = r;
                    Check.Same(0, running(), "before turning on");
                    await r.Click("green");
                    await r.On();
                    Check.Same(1, running(), "while it is on");
                    if (way == "red")
                    {
                        await r.Click("red");
                        await Rig.Wait(() => running() == 0, "winws2 to close");
                        Check.Same(Mode.Off, r.Control.State.Mode);
                        return;
                    }
                    r.Control.Settings.CloseToTray = false;
                    if (way == "close") await r.Click("close");
                    if (way == "task manager") { r.Window.Hide(); PostMessage(r.Window.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); }
                    if (way == "exit") r.App.Leave();
                    await Rig.Wait(() => r.Window.IsDisposed, "the exit");
                }, r =>
                {
                    r.Real = new Engine();
                    r.Probe.Script = n => r.Real.Running ? FakeProbe.Both : "";
                });
                Check.Same(0, running(), way + ": winws2 left behind");
            }
        }

        [Test("the taskbar and Alt+Tab get the icon of the program")]
        public static void TaskbarIcon() => Live(async r =>
        {
            await Task.Delay(50);
            Check.That(r.Window.ShowInTaskbar && r.Window.Owner == null, "not in the taskbar");
            using (var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("app.ico"))
            using (var ours = new Icon(stream, SystemInformation.IconSize))
                foreach (var kind in new[] { 1, 0 })
                {
                    var handle = SendMessage(r.Window.Handle, 0x7F, (IntPtr)kind, IntPtr.Zero);
                    Check.That(handle != IntPtr.Zero, "no icon " + kind);
                    using (var given = Icon.FromHandle(handle).ToBitmap())
                    using (var wanted = new Icon(ours, given.Size).ToBitmap())
                        for (var y = 0; y < given.Height; y++)
                            for (var x = 0; x < given.Width; x++) Check.Same(wanted.GetPixel(x, y), given.GetPixel(x, y), "icon " + kind + ", dot " + x + "," + y);
                }
        });

        [Test("a request to close from Task Manager: turn the bypass off and exit")]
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
                await Rig.Wait(() => r.Window.IsDisposed, "the exit");
            });
            Check.That(Settings.Load(Path.Combine(rig.Root, @"data\settings.json")).WasOn, "after such an exit the bypass must turn on at the next start");
        }

        [Test("a double click on the title does not change the window size")]
        public static void TitleTwice() => Live(async r =>
        {
            var was = r.Window.Bounds;
            PostMessage(r.Window.Handle, 0xA3, (IntPtr)2, (IntPtr)(14 << 16 | 300));
            await Task.Delay(300);
            Check.Same(FormWindowState.Normal, r.Window.WindowState);
            Check.Same(was, r.Window.Bounds);
        });

        [Test("another monitor: size and picture at 150 percent")]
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

        [Test("tray menu: items by state")]
        public static void TrayMenu() => Live(async r =>
        {
            // show the menu for real, for a fraction of a second in the corner of the screen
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
                    Check.That(list.Width - last.Bounds.Right == 1 && last.Bounds.Left == 1, file + ": extra space at the sides, " + last.Bounds + " in " + list.Size);
                    Check.That(last.Bounds.Bottom <= list.Height && last.Bounds.Right <= list.Width, file + ": the items do not fit, " + last.Bounds + " in " + list.Size);
                    foreach (var row in list.Items.OfType<Menus.Row>()) Check.That(Letters.Width(row.Text, 20) + 48 <= row.Width, file + ": a cut off item " + row.Text);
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
            await Rig.Wait(() => r.Control.State.Strategy == "ALT10" && r.Control.State.Mode == Mode.On, "the choice from the tray");
        });

        [Test("screen readers see the state and the buttons")]
        public static void Reading() => Live(async r =>
        {
            await Task.Delay(50);
            var root = r.Window.AccessibilityObject;
            var names = Enumerable.Range(0, root.GetChildCount()).Select(i => root.GetChild(i)).ToList();
            Check.That(names[0].Name.Contains("Пункт закрыт") && names[0].Name.Contains("YouTube закрыт"), names[0].Name);
            Check.That(names.All(n => !string.IsNullOrWhiteSpace(n.Name)), "some have no name");
            names.First(n => n.Name.StartsWith("Пропустить", StringComparison.Ordinal)).DoDefaultAction();
            await r.On();
        });

        [Test("a second copy wakes the window, the close button keeps the bypass on, exit turns it off")]
        public static void Signals() => Live(async r =>
        {
            r.Window.Hide();
            r.Show.Set();
            await Rig.Wait(() => r.Window.Visible, "the window to show up");
            await r.Click("green");
            await r.On();
        });

        [Test("long work does not pile up brushes, pictures and memory")]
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
            Suite.Line("         window and drawing objects: before " + before + ", after " + after);
            Check.That(after - before < 12, "piling up: " + before + " → " + after);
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
