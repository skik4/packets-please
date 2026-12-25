using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using PacketsPlease.Core;
using PacketsPlease.UI;

namespace PacketsPlease
{
    /// <summary>The whole program: tray icon, window and scheduled work.</summary>
    sealed class App : ApplicationContext, IShell
    {
        static readonly TimeSpan HealthEvery = TimeSpan.FromMinutes(10), UpdateEvery = TimeSpan.FromHours(3), FirstUpdate = TimeSpan.FromMinutes(1);

        readonly Installer installer;
        readonly string root;
        readonly IEngine engine;
        readonly MainWindow window;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer health = new System.Windows.Forms.Timer(), update = new System.Windows.Forms.Timer(), later = new System.Windows.Forms.Timer();
        readonly RegisteredWaitHandle showSignal, exitSignal;
        Mode? iconMode;
        bool leaving;

        // tests put their own version here
        internal Func<Conflicts.Found> Others;
        internal MainWindow Window => window;
        internal ContextMenuStrip Menu { get { FillMenu(); return tray.ContextMenuStrip; } }
        internal string TrayText => tray.Text;

        public Controller Control { get; }
        public bool Autostart { get; private set; }

        public App(string root, Installer installer, bool hidden, EventWaitHandle show, EventWaitHandle exit, IEngine engine = null, IProbe probe = null, Updater updater = null, AppUpdater self = null, Func<Conflicts.Found> others = null)
        {
            this.engine = engine = engine ?? new Engine();
            this.root = root;
            this.installer = installer;
            var core = Path.Combine(root, "core");
            Control = new Controller(engine, probe ?? new Probe(), updater ?? new Updater(core, Path.Combine(root, "data", "temp")), Settings.Load(Path.Combine(root, "data", "settings.json")), core, NetworkId.Current);
            var temp = Path.Combine(root, "data", "temp");
            Control.Self = self ?? (installer.OwnsSystem ? new AppUpdater(temp) : null);
            Control.Launch = LaunchAsync;
            Others = others ?? (() => Conflicts.Look((this.engine as Engine)?.ProcessId));
            window = new MainWindow(this);
            _ = window.Handle; // without showing the window: it brings events to the main thread

            Control.Changed += () => { var now = Control.State; Post(() => Apply(now)); };
            Control.PaperLaid += (s, n, total) => Post(() => window.PaperLaid(s.Name, n, total));
            Control.PaperJudged += fits => Post(() => window.PaperJudged(fits));
            Control.Noticed += (kind, text) => Post(() => Notice(kind, text));

            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
            tray.BalloonTipClicked += (s, e) => ShowWindow();
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += (s, e) => { FillMenu(); e.Cancel = false; };
            Apply(Control.State);
            tray.Visible = true;

            showSignal = ThreadPool.RegisterWaitForSingleObject(show, (s, t) => Post(ShowWindow), null, -1, false);
            exitSignal = ThreadPool.RegisterWaitForSingleObject(exit, (s, t) => Post(Leave), null, -1, true);

            health.Interval = (int)HealthEvery.TotalMilliseconds;
            health.Tick += (s, e) => Control.CheckHealth();
            health.Start();
            update.Interval = (int)FirstUpdate.TotalMilliseconds;
            update.Tick += (s, e) => { update.Interval = (int)UpdateEvery.TotalMilliseconds; if (Control.State.Download == null) AppUpdater.Clean(temp); _ = Control.LookForUpdate(); };
            update.Start();
            // the network takes a moment to settle after a switch
            later.Interval = 5000;
            later.Tick += (s, e) => { later.Stop(); Control.CheckHealth(); };
            NetworkChange.NetworkAddressChanged += OnNetwork;
            SystemEvents.PowerModeChanged += OnPower;

            Task.Run(installer.AutostartAsync).ContinueWith(t => Post(() => { Autostart = t.Status == TaskStatus.RanToCompletion && t.Result; }));
            if (!hidden) ShowWindow();
            if (Control.Settings.WasOn) TurnOn(!hidden);
        }

        void Post(Action act)
        {
            if (window.IsHandleCreated && !window.IsDisposed) window.BeginInvoke(act);
        }

        void OnNetwork(object sender, EventArgs e) => Post(() => { later.Stop(); later.Start(); });
        void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) return;
            Post(() =>
            {
                later.Stop();
                later.Start();
                update.Stop();
                update.Interval = (int)FirstUpdate.TotalMilliseconds;
                update.Start();
            });
        }

        // ---------- window ----------

        void ShowWindow()
        {
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        void Toggle()
        {
            if (window.Visible && window.WindowState != FormWindowState.Minimized) window.Hide();
            else ShowWindow();
        }

        void Apply(Snapshot now)
        {
            window.Apply(now);
            if (iconMode != now.Mode)
            {
                iconMode = now.Mode;
                var old = tray.Icon;
                tray.Icon = StampIcon.Make(now.Mode, SystemInformation.SmallIconSize.Width);
                old?.Dispose();
            }
            var text = Installer.Title + ": " + HeadOf(now).ToLowerInvariant() + (now.Mode == Mode.On || now.Mode == Mode.Problem ? ", " + now.Strategy : "");
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        static string HeadOf(Snapshot s) => s.Mode == Mode.On ? "Проход открыт" : s.Mode == Mode.Checking ? "Проверяем" : s.Mode == Mode.Searching ? "Подбираем" : s.Mode == Mode.Problem ? "Открыто не всё" : "Пункт закрыт";

        static string NoteOf(Snapshot s)
        {
            if (s.Mode == Mode.Off) return "Обход выключен";
            if (s.Mode == Mode.Searching) return s.Total == 0 ? "Смотрим без обхода" : s.Trying + ", " + s.Step + " из " + s.Total;
            if (s.Mode == Mode.Checking) return s.Strategy ?? "Скачиваем ядро";
            var sites = s.YouTube == SiteState.Open && s.Discord == SiteState.Open ? "YouTube и Discord" : s.YouTube == SiteState.Open ? "только YouTube" : s.Discord == SiteState.Open ? "только Discord" : s.Note != "" ? s.Note : "всё закрыто";
            return s.Strategy + ", " + sites;
        }

        void Notice(Notice kind, string text)
        {
            // strategies break for everyone at once, and a new release is what usually fixes it
            if (kind == Core.Notice.Broke || kind == Core.Notice.Fixed || kind == Core.Notice.NothingFound) _ = Control.LookForUpdate();
            if (kind == Core.Notice.CoreFailed && Control.Core == null)
            {
                ShowWindow();
                window.Ask(new MainWindow.Question
                {
                    Title = "Ядро не скачалось",
                    Text = text + "\nМожно скачать zip-архив в браузере и указать его здесь.",
                    Yes = "Указать архив",
                    No = "Закрыть",
                    Third = "Открыть страницу загрузки",
                    OnYes = PickArchive,
                    OnThird = () => Browse(Updater.Repository + "/releases/latest")
                });
                return;
            }
            if (window.Visible && window.WindowState != FormWindowState.Minimized) window.Tell(text);
            else if (!Core.Screen.Busy) tray.ShowBalloonTip(8000, Installer.Title, text, ToolTipIcon.None);
        }

        /// <summary>Tell the user in the window, or by the clock when the window is hidden.</summary>
        public void Say(string text) => Post(() => Notice(Core.Notice.Updated, text));

        /// <summary>Starts the downloaded version: it will ask us to close and take our place.</summary>
        async Task LaunchAsync(string file, CancellationToken cancel)
        {
            using (var next = Process.Start(new ProcessStartInfo(file, "--update" + (window.Visible ? "" : " --tray") + Program.FolderOf(installer)) { UseShellExecute = false }))
                while (!next.HasExited) await Task.Delay(100, cancel).ConfigureAwait(false);
        }

        void PickArchive()
        {
            using (var dialog = new OpenFileDialog { Title = "Архив zapret-discord-youtube", Filter = "Архив zip|*.zip" })
                if (dialog.ShowDialog(window) == DialogResult.OK) Control.InstallCoreFrom(dialog.FileName);
        }

        // Explorer opens the address or file with normal rights, not with ours
        static void Visit(string what) => Process.Start(new ProcessStartInfo("explorer.exe", "\"" + what + "\"") { UseShellExecute = false })?.Dispose();

        /// <summary>Tests: where the links lead, without a browser.</summary>
        internal Action<string> Browser = Visit;
        public void Browse(string url) => Browser(url);

        public void OpenLog()
        {
            if (Log.File != null && File.Exists(Log.File)) Visit(Log.File);
        }

        // ---------- turning on ----------

        public void TurnOn() => TurnOn(true);

        async void TurnOn(bool ask)
        {
            var found = await Task.Run(Others);
            if (!found.Any)
            {
                _ = Control.TurnOn();
                return;
            }
            Log.Write("Найден другой обход: " + (found.Path ?? string.Join(", ", found.Services)));
            if (!ask)
            {
                tray.ShowBalloonTip(8000, Installer.Title, "Уже работает другой обход, поэтому этот не включён.", ToolTipIcon.None);
                return;
            }
            ShowWindow();
            window.Ask(new MainWindow.Question
            {
                Title = "Уже работает другой обход",
                Text = "Два обхода сразу мешают друг другу." + (found.Path != null ? "\n" + Shorten(found.Path) : "") + (found.Services.Count > 0 ? "\nСлужба " + string.Join(", ", found.Services) + " будет удалена, иначе она включится снова." : ""),
                Yes = "Остановить его",
                No = "Не трогать",
                OnYes = async () =>
                {
                    await Task.Run(() => Conflicts.StopAsync(found));
                    _ = Control.TurnOn();
                }
            });
        }

        static string Shorten(string path) => path.Length <= 60 ? path : path.Substring(0, 3) + "…" + path.Substring(path.Length - 54);

        // ---------- autostart and removal ----------

        public async void SetAutostart(bool on)
        {
            Autostart = on;
            window.Apply(Control.State);
            try { await Task.Run(() => installer.SetAutostartAsync(on)); }
            catch (Exception e) when (e is CoreException || e is IOException)
            {
                Autostart = !on;
                window.Tell(e.Message);
            }
        }

        public void Uninstall() => window.Ask(new MainWindow.Question
        {
            Title = "Удалить программу?",
            Text = "Обход выключится. С компьютера исчезнут программа, ядро, настройки, ваши домены и автозапуск.",
            Yes = "Удалить",
            No = "Оставить",
            Danger = true,
            OnYes = async () =>
            {
                window.Hide();
                tray.Visible = false;
                await Control.TurnOff();
                await Task.Run(() => installer.UninstallAsync());
                installer.RemoveSelfAfterExit();
                Leave();
            }
        });

        // ---------- tray ----------

        void FillMenu()
        {
            var menu = tray.ContextMenuStrip;
            var now = Control.State;
            var scale = SystemInformation.SmallIconSize.Width / 16f;
            foreach (var item in menu.Items.Cast<ToolStripItem>().ToList()) item.Dispose();
            menu.Items.Clear();
            menu.Items.Add(new Menus.Card(HeadOf(now), NoteOf(now)));
            menu.Items.Add(new Menus.Row("Открыть окно", ShowWindow));
            if (now.Mode == Mode.Off) menu.Items.Add(new Menus.Row("Включить обход", TurnOn));
            else menu.Items.Add(new Menus.Row(now.Mode == Mode.On || now.Mode == Mode.Problem ? "Выключить обход" : "Прервать", () => Control.TurnOff()));
            menu.Items.Add(new ToolStripSeparator());
            var choose = new Menus.Row("Стратегия", null, Control.Core != null);
            if (Control.Core != null)
            {
                foreach (var s in Control.Core.Strategies)
                    choose.DropDownItems.Add(new Menus.Row(s.Name + (s.NotRecommended ? " (не советуют)" : ""), () => { if (Control.State.Mode == Mode.Off) Control.Prefer(s.Name); else Control.Pick(s.Name); }) { Checked = s.Name == now.Strategy });
                choose.DropDown.Tag = "список";
            }
            menu.Items.Add(choose);
            menu.Items.Add(new Menus.Row("Подобрать стратегию", () => Control.Search(), now.Mode != Mode.Searching));
            menu.Items.Add(new Menus.Row("Попробовать другую", () => Control.TryAnother(), now.Mode == Mode.On || now.Mode == Mode.Problem));
            menu.Items.Add(new ToolStripSeparator());
            if (now.Offer != null) menu.Items.Add(new Menus.Row((now.OfferIsApp ? "Обновить до " : "Обновить ядро до ") + now.Offer.Version, () => Control.TakeOffer()));
            menu.Items.Add(new Menus.Row("Выход", Leave));
            Menus.Measure(menu, scale, 254);
        }

        // ---------- exit ----------

        public async void Leave()
        {
            if (leaving) return;
            leaving = true;
            tray.Visible = false;
            window.Hide();
            NetworkChange.NetworkAddressChanged -= OnNetwork;
            SystemEvents.PowerModeChanged -= OnPower;
            showSignal.Unregister(null);
            exitSignal.Unregister(null);
            foreach (var timer in new[] { health, update, later }) timer.Dispose();
            await Task.Run(() =>
            {
                Control.Dispose();
                (engine as IDisposable)?.Dispose();
                Conflicts.UnloadOwnDriverAsync(root).Wait(10000);
            });
            tray.Dispose();
            window.Dispose();
            ExitThread();
        }
    }
}
