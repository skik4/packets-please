using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    enum Mode { Off, Checking, Searching, On, Problem }
    enum SiteState { Closed, Waiting, Open }

    /// <summary>The whole state as one immutable snapshot: the window and the tray read nothing else.</summary>
    sealed class Snapshot
    {
        public Mode Mode;
        public string Strategy, Trying;
        public SiteState YouTube, Discord;
        public int Step, Total;
        public DateTime? CheckedAt;
        /// <summary>A short reason for the journal on the desk: "no internet", "winws2 closed".</summary>
        public string Note = "";
        public Release Update;
        /// <summary>A release of the program itself that is newer than this one.</summary>
        public Release NewApp;
        public string Core;
        public double? Download;
        /// <summary>The program itself is being downloaded, not the core.</summary>
        public bool LoadingApp;
        /// <summary>What to offer. The program goes first, because a new core may need it. Nothing is offered during a check: an update would interrupt it.</summary>
        public Release Offer => Download != null || Mode == Mode.Checking || Mode == Mode.Searching ? null : NewApp ?? Update;
        public bool OfferIsApp => Offer != null && Offer == NewApp;
        public Snapshot With(Action<Snapshot> change) { var copy = (Snapshot)MemberwiseClone(); change(copy); return copy; }
    }

    enum Notice { CoreFailed, NothingFound, NotNeeded, NoInternet, Broke, Fixed, Updated, RolledBack, AppFailed }

    /// <summary>
    /// The brain of the program: turns on, checks, searches, repairs and updates.
    /// One job runs at a time; a new one cancels the previous one and waits until it has cleaned up.
    /// </summary>
    sealed class Controller : ISearchWatcher, IDisposable
    {
        readonly IEngine engine;
        readonly IProbe probe;
        readonly Updater updater;
        readonly Func<string> network;
        readonly SemaphoreSlim turn = new SemaphoreSlim(1, 1);
        readonly object gate = new object();
        readonly string coreRoot;
        CancellationTokenSource current;
        Snapshot state = new Snapshot();
        string checkedNetwork;

        /// <summary>Pause between repeated checks before a strategy is considered broken.</summary>
        public TimeSpan Retry = TimeSpan.FromSeconds(12);

        public Settings Settings { get; }
        public CoreFolder Core { get; private set; }
        public Snapshot State { get { lock (gate) return state; } }

        public event Action Changed;
        public event Action<Strategy, int, int> PaperLaid;
        public event Action<bool> PaperJudged;
        public event Action<Notice, string> Noticed;

        /// <summary>Updates of the program itself. A copy started from another folder has none.</summary>
        public AppUpdater Self;
        /// <summary>Starts the downloaded version. If it gets to work, this program closes before the task ends.</summary>
        public Func<string, CancellationToken, Task> Launch;

        public Controller(IEngine engine, IProbe probe, Updater updater, Settings settings, string coreRoot, Func<string> network)
        {
            this.engine = engine;
            this.probe = probe;
            this.updater = updater;
            this.coreRoot = coreRoot;
            this.network = network;
            Settings = settings;
            engine.Died += OnDied;
            if (settings.CoreVersion != null && Directory.Exists(Path.Combine(coreRoot, settings.CoreVersion)))
                try { UseCore(new CoreFolder(Path.Combine(coreRoot, settings.CoreVersion))); }
                catch (CoreException e) { Log.Write("Ядро не читается: " + e.Message); }
        }

        void UseCore(CoreFolder core)
        {
            core.Validate();
            Core = core;
            if (Core.Find(Settings.Strategy) == null) Settings.Strategy = Core.Strategies[0].Name;
            Set(s => { s.Core = core.Version; s.Strategy = Settings.Strategy; });
        }

        void Set(Action<Snapshot> change)
        {
            lock (gate) state = state.With(change);
            Changed?.Invoke();
        }

        // ---------- job queue ----------

        Task Run(string what, Func<CancellationToken, Task> work)
        {
            var mine = new CancellationTokenSource();
            CancellationTokenSource old;
            lock (gate) { old = current; current = mine; }
            old?.Cancel();
            return Task.Run(async () =>
            {
                await turn.WaitAsync().ConfigureAwait(false);
                try
                {
                    mine.Token.ThrowIfCancellationRequested();
                    await work(mine.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { Log.Write(what + ": отменено"); }
                catch (Exception e)
                {
                    // any failure of a job ends up here: the program must return to a clear state
                    Log.Write(what + ": " + (e is CoreException ? e.Message : e.ToString()));
                    await engine.StopAsync().ConfigureAwait(false);
                    Set(s => { s.Mode = Mode.Off; s.Download = null; s.YouTube = s.Discord = SiteState.Closed; s.Note = ""; });
                    Noticed?.Invoke(Notice.CoreFailed, e.Message);
                }
                finally
                {
                    lock (gate) if (current == mine) current = null;
                    turn.Release();
                }
            });
        }

        // ---------- buttons ----------

        /// <summary>"Let through": turns on what already worked in this network, otherwise starts a search.</summary>
        public Task TurnOn() => Run("Включение", async cancel =>
        {
            Waiting(Mode.Checking);
            await NeedCoreAsync(cancel).ConfigureAwait(false);
            var known = Settings.Known(network() ?? "").Select(Core.Find).FirstOrDefault(s => s != null);
            if (known == null) await SearchAsync(null, cancel).ConfigureAwait(false);
            else await StartAsync(known, true, cancel).ConfigureAwait(false);
        });

        public Task Pick(string name) => Run("Выбор стратегии", async cancel =>
        {
            Waiting(Mode.Checking);
            await NeedCoreAsync(cancel).ConfigureAwait(false);
            await StartAsync(Core.Find(name) ?? throw new CoreException("Нет стратегии " + name), false, cancel).ConfigureAwait(false);
        });

        /// <summary>A choice from the list while the bypass is off: only remember it.</summary>
        public void Prefer(string name)
        {
            Settings.Strategy = name;
            Settings.Remember(network() ?? "", name);
            Settings.Save();
            Set(s => s.Strategy = name);
        }

        public Task Search() => Run("Подбор", async cancel =>
        {
            Waiting(Mode.Searching);
            await NeedCoreAsync(cancel).ConfigureAwait(false);
            await SearchAsync(null, cancel).ConfigureAwait(false);
        });

        /// <summary>"Try another": the check is happy, the person is not.</summary>
        public Task TryAnother() => Run("Другая стратегия", async cancel =>
        {
            Waiting(Mode.Searching);
            await NeedCoreAsync(cancel).ConfigureAwait(false);
            var now = State.Strategy;
            Settings.Forget(network() ?? "", now);
            await SearchAsync(now, cancel).ConfigureAwait(false);
        });

        public Task TurnOff() => Run("Выключение", async cancel =>
        {
            Settings.WasOn = false;
            Settings.Save();
            Set(s => { s.Mode = Mode.Off; s.YouTube = s.Discord = SiteState.Closed; s.Note = ""; s.Download = null; });
            await engine.StopAsync().ConfigureAwait(false);
            await Conflicts.UnloadOwnDriverAsync(coreRoot).ConfigureAwait(false);
        });

        /// <summary>Restart after a change of domains, YouTube mode or game filter.</summary>
        public Task Restart()
        {
            var now = State;
            return now.Mode == Mode.On || now.Mode == Mode.Problem ? Pick(now.Strategy) : Task.CompletedTask;
        }

        void Waiting(Mode mode) => Set(s => { s.Mode = mode; s.YouTube = s.Discord = SiteState.Waiting; s.Note = ""; s.Step = s.Total = 0; s.Trying = null; });

        async Task StartAsync(Strategy strategy, bool searchIfFails, CancellationToken cancel)
        {
            Settings.Strategy = strategy.Name;
            Set(s => { s.Mode = Mode.Checking; s.Strategy = strategy.Name; });
            await engine.StartAsync(Core, strategy, cancel).ConfigureAwait(false);
            var report = await probe.CheckAsync(Look.Patient, cancel).ConfigureAwait(false);
            Log.Write("Проверка " + strategy.Name + ": " + report);
            if (report.None && searchIfFails && await probe.InternetAsync(cancel).ConfigureAwait(false))
            {
                await SearchAsync(null, cancel).ConfigureAwait(false);
                return;
            }
            await AcceptAsync(strategy, report, cancel).ConfigureAwait(false);
        }

        async Task SearchAsync(string after, CancellationToken cancel)
        {
            Waiting(Mode.Searching);
            var order = StrategySearch.Order(Core.Strategies, Settings.Known(network() ?? ""), after);
            var result = await new StrategySearch(engine, probe, this).RunAsync(Core, order, cancel).ConfigureAwait(false);
            switch (result.End)
            {
                case SearchEnd.Found:
                case SearchEnd.Partly:
                    await AcceptAsync(result.Strategy, result.Report, cancel).ConfigureAwait(false);
                    break;
                case SearchEnd.NotNeeded:
                    Closed(result.Report, "открыто и так");
                    Noticed?.Invoke(Notice.NotNeeded, "Сайты открываются и без обхода. Возможно, включён VPN.");
                    break;
                case SearchEnd.NoInternet:
                    Closed(result.Report, "нет интернета");
                    Noticed?.Invoke(Notice.NoInternet, "Похоже, нет интернета. Подбирать пока нечего.");
                    break;
                default:
                    Closed(result.Report, "ничего не подошло");
                    Noticed?.Invoke(Notice.NothingFound, "Ни одна стратегия не подошла. Попробуйте позже или обновите ядро.");
                    break;
            }
        }

        void Closed(SiteReport report, string note)
        {
            Settings.WasOn = false;
            Settings.Save();
            Set(s => { s.Mode = Mode.Off; s.Note = note; s.CheckedAt = DateTime.Now; s.YouTube = Site(report.YouTubeOpen); s.Discord = Site(report.DiscordOpen); });
        }

        async Task AcceptAsync(Strategy strategy, SiteReport report, CancellationToken cancel)
        {
            var place = network();
            var online = !report.None || await probe.InternetAsync(cancel).ConfigureAwait(false);
            checkedNetwork = place;
            Settings.Strategy = strategy.Name;
            Settings.WasOn = true;
            if (report.All) Settings.Remember(place ?? "", strategy.Name);
            Settings.Save();
            Set(s =>
            {
                s.Mode = report.All || !online ? Mode.On : Mode.Problem;
                s.Strategy = strategy.Name;
                s.CheckedAt = DateTime.Now;
                s.Note = online ? "" : "нет интернета";
                Show(s, report);
            });
        }

        static SiteState Site(bool open) => open ? SiteState.Open : SiteState.Closed;
        static void Show(Snapshot s, SiteReport report) { s.YouTube = Site(report.YouTubeOpen); s.Discord = Site(report.DiscordOpen); }

        void ISearchWatcher.Trying(Strategy strategy, int number, int total)
        {
            Set(s => { s.Trying = strategy.Name; s.Step = number; s.Total = total; s.YouTube = s.Discord = SiteState.Waiting; });
            PaperLaid?.Invoke(strategy, number, total);
        }

        void ISearchWatcher.Tried(Strategy strategy, SiteReport report, bool fits)
        {
            Set(s => Show(s, report));
            PaperJudged?.Invoke(fits);
        }

        // ---------- watching over a running bypass ----------

        /// <summary>A check after turning on, a network change, sleep, and every ten minutes.</summary>
        public Task CheckHealth()
        {
            lock (gate) if (current != null || state.Mode != Mode.On && state.Mode != Mode.Problem) return Task.CompletedTask;
            return Run("Проверка", async cancel =>
            {
                var place = network();
                if (place != null && place != checkedNetwork)
                {
                    var better = Settings.Known(place).Select(Core.Find).FirstOrDefault(s => s != null);
                    checkedNetwork = place;
                    if (better != null && better.Name != State.Strategy)
                    {
                        Log.Write("Другая сеть, включаем стратегию, которая в ней работала");
                        var was = State.Mode;
                        await StartAsync(better, Settings.AutoFix, cancel).ConfigureAwait(false);
                        if (was == Mode.On) TellIfShut("Сеть сменилась, включена " + State.Strategy + ", но ");
                        return;
                    }
                }

                // a strategy counts as broken only after three failures in a row
                SiteReport report = null;
                for (var i = 0; i < 3; i++)
                {
                    if (i > 0) await Task.Delay(Retry, cancel).ConfigureAwait(false);
                    report = await probe.CheckAsync(Look.Patient, cancel).ConfigureAwait(false);
                    Log.Write("Плановая проверка " + State.Strategy + ": " + report);
                    if (report.All) break;
                }
                if (report.None && !await probe.InternetAsync(cancel).ConfigureAwait(false))
                {
                    Set(s => s.Note = "нет интернета");
                    return;
                }

                var before = State.Mode;
                if (report.None && Settings.AutoFix && !Screen.Busy)
                {
                    Log.Write("Всё закрылось, ищем новую стратегию");
                    var old = State.Strategy;
                    Settings.Forget(place ?? "", old);
                    await SearchAsync(old, cancel).ConfigureAwait(false);
                    if (State.Mode == Mode.On) Noticed?.Invoke(Notice.Fixed, "Стратегия " + old + " перестала работать, теперь " + State.Strategy + ".");
                    else TellIfShut("Стратегия " + old + " перестала работать, теперь " + State.Strategy + ", но ");
                    return;
                }
                Set(s => { s.Mode = report.All ? Mode.On : Mode.Problem; s.CheckedAt = DateTime.Now; s.Note = ""; Show(s, report); });
                // no check sees exactly what the browser sees, so this is a report, not an order to change the strategy
                if (before == Mode.On && !report.All) Noticed?.Invoke(Notice.Broke, "Проверка не может открыть " + (report.None ? "YouTube и Discord" : report.YouTubeOpen ? "Discord" : "YouTube") + ". Если у вас всё работает, ничего не меняйте, иначе подберите другую стратегию.");
            });
        }

        /// <summary>The program changed or checked something by itself and not everything is open: the person would not know otherwise.</summary>
        void TellIfShut(string before)
        {
            var now = State;
            if (now.Mode != Mode.Problem) return;
            var shut = now.YouTube != SiteState.Open && now.Discord != SiteState.Open ? "YouTube и Discord не открываются" : now.YouTube == SiteState.Open ? "Discord не открывается" : "YouTube не открывается";
            Noticed?.Invoke(Notice.Broke, before + shut + ".");
        }

        void OnDied(string reason)
        {
            if (State.Mode != Mode.On && State.Mode != Mode.Problem) return;
            Run("Перезапуск winws2", async cancel =>
            {
                var was = State.Mode;
                Waiting(Mode.Checking);
                await Task.Delay(500, cancel).ConfigureAwait(false);
                await StartAsync(Core.Find(State.Strategy) ?? Core.Strategies[0], Settings.AutoFix, cancel).ConfigureAwait(false);
                if (was == Mode.On) TellIfShut("Обход перезапущен, но ");
            });
        }

        // ---------- core ----------

        async Task NeedCoreAsync(CancellationToken cancel)
        {
            if (Core != null) return;
            Set(s => s.Download = 0);
            var release = await updater.LatestAsync(cancel).ConfigureAwait(false) ?? throw new CoreException("На GitHub пока нет готового выпуска");
            await InstallAsync(release, cancel).ConfigureAwait(false);
        }

        async Task InstallAsync(Release release, CancellationToken cancel)
        {
            var progress = new Direct(p => Set(s => s.Download = p));
            var fresh = await updater.InstallAsync(release, Core, progress, cancel).ConfigureAwait(false);
            var previous = Settings.CoreVersion;
            UseCore(fresh);
            Settings.PreviousCore = previous == fresh.Version ? null : previous;
            Settings.CoreVersion = Path.GetFileName(fresh.Path);
            Settings.CoreChecked = DateTime.Now;
            Settings.Save();
            Set(s => { s.Download = null; s.Update = null; });
        }

        /// <summary>Asks GitHub about a new release. Returns false if it could not ask.</summary>
        public async Task<bool> LookForUpdate(CancellationToken cancel = default(CancellationToken))
        {
            var known = true;
            if (Self != null)
                try
                {
                    var app = await Task.Run(() => Self.LatestAsync(cancel)).ConfigureAwait(false);
                    Set(s => s.NewApp = app);
                }
                catch (Exception e) when (e is CoreException || e is OperationCanceledException)
                {
                    Log.Write("Новая версия программы не проверена: " + e.Message);
                    known = false;
                }
            try
            {
                var release = await Task.Run(() => updater.LatestAsync(cancel)).ConfigureAwait(false);
                Settings.CoreChecked = DateTime.Now;
                Settings.Save();
                var has = release != null && Core != null && Updater.IsNewer(release.Version, Core.Version);
                Set(s => s.Update = has ? release : null);
                return known;
            }
            catch (Exception e) when (e is CoreException || e is OperationCanceledException)
            {
                Log.Write("Обновления не проверены: " + e.Message);
                return false;
            }
        }

        /// <summary>Installs what is offered.</summary>
        public Task TakeOffer()
        {
            var now = State;
            return now.Offer == null ? Task.CompletedTask : now.OfferIsApp ? UpdateApp() : UpdateCore();
        }

        Task UpdateApp() => Run("Обновление программы", async cancel =>
        {
            var release = State.NewApp;
            if (release == null) return;
            Set(s => { s.Download = 0; s.LoadingApp = true; });
            string why = null;
            try
            {
                var file = await Self.DownloadAsync(release, new Direct(p => Set(s => s.Download = p)), cancel).ConfigureAwait(false);
                Log.Write("Скачана версия " + release.Version + ", запускаем");
                await Launch(file, cancel).ConfigureAwait(false);
                why = "новая версия не запустилась.";
            }
            catch (Exception e) when (e is CoreException || e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { why = e.Message; }
            finally { Set(s => { s.Download = null; s.LoadingApp = false; }); }
            Log.Write("Программа не обновилась: " + why);
            Noticed?.Invoke(Notice.AppFailed, "Программа не обновилась: " + why);
        });

        /// <summary>Installs a new core. If things get worse with it, brings the previous one back.</summary>
        public Task UpdateCore() => Run("Обновление ядра", async cancel =>
        {
            var before = State;
            var release = before.Update;
            if (release == null) return;
            var old = Core;
            var wasOn = before.Mode == Mode.On || before.Mode == Mode.Problem;
            Set(s => s.Download = 0);
            try { await InstallAsync(release, cancel).ConfigureAwait(false); }
            catch (Exception e) when (e is CoreException || e is IOException || e is OperationCanceledException)
            {
                Set(s => s.Download = null);
                if (e is OperationCanceledException) throw;
                Log.Write("Ядро не обновилось: " + e.Message);
                Noticed?.Invoke(Notice.CoreFailed, "Ядро не обновилось: " + e.Message);
                return;
            }

            if (wasOn)
            {
                Waiting(Mode.Checking);
                SiteReport report;
                var strategy = Core.Find(before.Strategy) ?? Core.Strategies[0];
                try
                {
                    await engine.StartAsync(Core, strategy, cancel).ConfigureAwait(false);
                    report = await probe.CheckAsync(Look.Patient, cancel).ConfigureAwait(false);
                }
                catch (CoreException e) { Log.Write("Новое ядро не запустилось: " + e.Message); report = new SiteReport(); }

                var had = (before.YouTube == SiteState.Open ? 1 : 0) + (before.Discord == SiteState.Open ? 1 : 0);
                if (report.Sites < had && await probe.InternetAsync(cancel).ConfigureAwait(false))
                {
                    Log.Write("С новым ядром стало хуже, возвращаем прежнее");
                    UseCore(old);
                    Settings.CoreVersion = Path.GetFileName(old.Path);
                    Settings.PreviousCore = null;
                    Settings.Save();
                    await StartAsync(Core.Find(before.Strategy) ?? Core.Strategies[0], false, cancel).ConfigureAwait(false);
                    Noticed?.Invoke(Notice.RolledBack, "С ядром " + release.Version + " стало хуже, вернули прежнее.");
                    return;
                }
                await AcceptAsync(strategy, report, cancel).ConfigureAwait(false);
            }
            updater.Clean(Settings.CoreVersion, Settings.PreviousCore);
            Noticed?.Invoke(Notice.Updated, "Ядро обновлено до " + release.Version + ".");
        });

        public Task InstallCoreFrom(string archive) => Run("Ядро из файла", async cancel =>
        {
            await engine.StopAsync().ConfigureAwait(false);
            var fresh = updater.InstallArchive(archive, Core);
            UseCore(fresh);
            Settings.CoreVersion = Path.GetFileName(fresh.Path);
            Settings.Save();
            Set(s => { s.Mode = Mode.Off; s.Update = null; s.YouTube = s.Discord = SiteState.Closed; });
        });

        public void Dispose()
        {
            CancellationTokenSource old;
            lock (gate) old = current;
            old?.Cancel();
            turn.Wait(5000);
            engine.StopAsync().Wait(4000);
        }

        sealed class Direct : IProgress<double>
        {
            readonly Action<double> action;
            public Direct(Action<double> action) => this.action = action;
            public void Report(double value) => action(value);
        }
    }

    /// <summary>Whether a game or a presentation is on the screen: then the program does not disturb.</summary>
    static class Screen
    {
        public static Func<bool> Override;
        public static bool Busy
        {
            get
            {
                if (Override != null) return Override();
                return SHQueryUserNotificationState(out var state) == 0 && (state == 2 || state == 3 || state == 4);
            }
        }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    }
}
