using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    /// <summary>A real release from GitHub and real sites. Needs no administrator rights and does not change the system.</summary>
    [Real]
    static class RealCoreTests
    {
        static CoreFolder core;

        /// <summary>A fresh core downloaded by this very program. One for the whole run.</summary>
        public static async Task<CoreFolder> CoreAsync()
        {
            if (core != null) return core;
            var root = Temp.Folder("real");
            var updater = new Updater(Path.Combine(root, "core"), root);
            var release = await updater.LatestAsync(CancellationToken.None).ConfigureAwait(false);
            Check.That(release != null, "there is no finished release on GitHub");
            Suite.Line("         release " + release.Version + ", " + release.Size + " bytes, checksum " + (release.Sha256 == null ? "not given" : release.Sha256.Substring(0, 12) + "…"));
            double last = 0;
            core = await updater.InstallAsync(release, null, new Progress<double>(p => last = p), CancellationToken.None).ConfigureAwait(false);
            Check.Same(release.Version, core.Version, "core version");
            return core;
        }

        [Test("download the latest Flowseal release from GitHub, check the sum, unpack")]
        public static async Task Download() => (await CoreAsync().ConfigureAwait(false)).Validate();

        [Test("all strategies of the release are readable, all mentioned files are there")]
        public static async Task Strategies()
        {
            var folder = await CoreAsync().ConfigureAwait(false);
            Check.That(folder.Strategies.Count >= 20, "strategies " + folder.Strategies.Count);
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var strategy in folder.Strategies)
            {
                var line = await folder.ArgumentsAsync(strategy, CancellationToken.None).ConfigureAwait(false);
                Check.That(!line.Contains("%") && line.Contains("--wf-tcp") && line.Contains("--new"), strategy.Name + ": " + line.Substring(0, Math.Min(200, line.Length)));
                foreach (Match m in Regex.Matches(line, "\"([A-Za-z]:\\\\[^\"]+|\\.\\.\\\\[^\"]+)\""))
                    files.Add(Path.GetFullPath(Path.Combine(folder.Bin, m.Groups[1].Value)));
            }
            var missing = files.Where(f => !File.Exists(f)).ToArray();
            Check.That(missing.Length == 0, "missing files: " + string.Join(", ", missing));
            Check.That(folder.YoutubeModes.All(UI.MainWindow.Explained), "there are YouTube modes without a note in the settings: " + string.Join(", ", folder.YoutubeModes));
            Suite.Line("         strategies " + folder.Strategies.Count + ", mentioned files " + files.Count + ", YouTube modes: " + string.Join(", ", folder.YoutubeModes));
        }

        [Test("QUIC from Windows opens the real YouTube, and a patient check sees that the sites are open")]
        public static async Task Udp()
        {
            var watch = Stopwatch.StartNew();
            // only the site itself: Windows tries a single server, and those of i.ytimg.com are sometimes dead
            Check.That(await Quic.OpenAsync(Probe.YouTube[0], TimeSpan.FromSeconds(4)).ConfigureAwait(false), "QUIC did not open YouTube (Windows 10 cannot do it, and some networks drop UDP)");
            Check.That(!await Quic.OpenAsync(new Target("no-such-host.invalid"), TimeSpan.FromSeconds(2)).ConfigureAwait(false), "opened a site that does not exist");
            Suite.Line("         QUIC took " + watch.ElapsedMilliseconds + " ms");
            watch.Restart();
            var report = await new Probe().CheckAsync(Look.Patient, CancellationToken.None).ConfigureAwait(false);
            Suite.Line("         patient check: " + report + ", " + watch.ElapsedMilliseconds + " ms");
            Check.That(report.All, report.ToString());
        }

        [Test("real sites: the answer comes in time")]
        public static async Task Sites()
        {
            var probe = new Probe();
            var clock = Stopwatch.StartNew();
            var report = await probe.CheckAsync(Look.Full, CancellationToken.None).ConfigureAwait(false);
            Suite.Line("         without a bypass: " + report + ", " + clock.ElapsedMilliseconds + " ms, internet: " + await probe.InternetAsync(CancellationToken.None).ConfigureAwait(false));
            Check.That(clock.Elapsed.TotalSeconds < 30, "too long");
        }
    }

    /// <summary>A detailed look: which address, on which attempt and why it does not answer. Runs with only=RealTrace.</summary>
    [Real, Asked]
    static class RealTrace
    {
        static async Task<string> One(Target target, int bytes, TimeSpan limit)
        {
            var clock = Stopwatch.StartNew();
            var reach = await Probe.TargetAsync(target, bytes, limit, CancellationToken.None).ConfigureAwait(false);
            return target.Host.Split('.')[target.Host.StartsWith("www") ? 1 : 0] + "=" + reach + "/" + clock.ElapsedMilliseconds;
        }

        static async Task Rounds(string name, int rounds, bool deep)
        {
            for (var i = 1; i <= rounds; i++)
            {
                var all = await Task.WhenAll(Probe.YouTube.Concat(Probe.Discord).Select(t => One(t, deep ? t.Bytes : 0, TimeSpan.FromSeconds(deep ? 8 : 3.5)))).ConfigureAwait(false);
                Suite.Line("         " + name + (deep ? " full " : " quick ") + i + ": " + string.Join(" ", all));
            }
        }

        // an independent witness: curl from Windows, a new process each time
        static async Task Curl(string name, string options = "")
        {
            foreach (var url in new[] { "https://www.youtube.com/", "https://redirector.googlevideo.com/report_mapping", "https://discord.com/" })
                using (var p = Process.Start(new ProcessStartInfo("curl.exe", "-sS -m 6 -o NUL -w \"%{http_code} %{size_download} %{time_total}\" " + options + url) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
                {
                    var text = await p.StandardOutput.ReadToEndAsync().ConfigureAwait(false) + " " + await p.StandardError.ReadToEndAsync().ConfigureAwait(false);
                    Suite.Line("         " + name + " curl " + options + url.Substring(8) + ": " + text.Trim());
                }
        }

        [Test("without a bypass")]
        public static async Task Bare()
        {
            Probe.Trace = t => Suite.Line("           " + t);
            await Rounds("without a bypass", 4, false).ConfigureAwait(false);
            await Rounds("without a bypass", 2, true).ConfigureAwait(false);
            await Curl("without a bypass").ConfigureAwait(false);
        }

        [Test("with strategies")]
        public static async Task With()
        {
            RealEngineTests.NeedAdmin();
            Probe.Trace = t => Suite.Line("           " + t);
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            using (var engine = new Engine())
                foreach (var name in new[] { "general", "ALT11", "FAKE TLS AUTO", "SIMPLE FAKE", "ALT2" })
                {
                    await engine.StartAsync(folder, folder.Find(name), CancellationToken.None).ConfigureAwait(false);
                    await Rounds(name, 4, false).ConfigureAwait(false);
                    await Rounds(name, 2, true).ConfigureAwait(false);
                    await Curl(name).ConfigureAwait(false);
                    if (name == "general") await Curl(name, "--tls-max 1.2 ").ConfigureAwait(false);
                    await Rounds(name + " later", 2, false).ConfigureAwait(false);
                    await engine.StopAsync().ConfigureAwait(false);
                    await Rounds("after a stop", 1, false).ConfigureAwait(false);
                }
        }
    }

    /// <summary>The real winws2 with its driver. Needs administrator rights.</summary>
    [Real]
    static class RealEngineTests
    {
        public static void NeedAdmin()
        {
            using (var user = WindowsIdentity.GetCurrent()) Check.That(new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator), "administrator rights are needed");
        }

        public static int[] Winws() => Process.GetProcessesByName("winws2").Select(p => p.Id).ToArray();

        [Test("every strategy starts with the real winws2 and cleans up; a foreign driver stays in place")]
        public static async Task Launch()
        {
            NeedAdmin();
            Check.That(Winws().Length == 0, "someone else is already running winws2, staying out of the way");
            var driver = Conflicts.DriverPath();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var probe = new Probe();
            var failed = new List<string>();
            var bare = await probe.CheckAsync(Look.Full, CancellationToken.None).ConfigureAwait(false);
            Suite.Line("         without a bypass: " + bare);
            using (var engine = new Engine())
                foreach (var strategy in folder.Strategies)
                {
                    try
                    {
                        var clock = Stopwatch.StartNew();
                        await engine.StartAsync(folder, strategy, CancellationToken.None).ConfigureAwait(false);
                        var ready = clock.ElapsedMilliseconds;
                        Check.That(engine.Running && Winws().Length == 1, "winws2 is not running");
                        var report = await probe.CheckAsync(Look.Quick, CancellationToken.None).ConfigureAwait(false);
                        await engine.StopAsync().ConfigureAwait(false);
                        Suite.Line("         " + strategy.Name.PadRight(20) + " ready in " + ready + " ms; " + report);
                        Check.That(Winws().Length == 0, "winws2 is still running after a stop");
                        if (bare.All) Check.That(report.All, "the sites were open, and with this one they are not: " + report.Failed);
                    }
                    catch (Exception e) when (e is CoreException || e is CheckException) { failed.Add(strategy.Name + ": " + e.Message); }
                }
            Check.That(failed.Count == 0, string.Join("; ", failed));
            if (driver != null && !Conflicts.IsInside(driver, folder.Path))
            {
                Check.That(!await Conflicts.UnloadOwnDriverAsync(folder.Path).ConfigureAwait(false), "unloaded a foreign driver");
                Check.Same(driver, Conflicts.DriverPath(), "driver");
                Suite.Line("         the driver was loaded before the test and is still there: " + driver);
            }
            else
            {
                await Conflicts.UnloadOwnDriverAsync(folder.Path).ConfigureAwait(false);
                Check.Same<string>(null, Conflicts.DriverPath(), "our driver");
            }
        }

        [Test("the program was killed: the real winws2 closes with it")]
        public static async Task Killed()
        {
            NeedAdmin();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            using (var parent = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "hold \"" + folder.Path + "\"") { UseShellExecute = false, CreateNoWindow = true }))
            {
                await Check.Until(() => Winws().Length == 1, "winws2 to start", 15000).ConfigureAwait(false);
                parent.Kill();
                await Check.Until(() => Winws().Length == 0, "winws2 to close").ConfigureAwait(false);
            }
        }

        [Test("a search with the real winws2 and real sites")]
        public static async Task Search()
        {
            NeedAdmin();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var root = Path.GetDirectoryName(folder.Path);
            var settings = Settings.Load(Path.Combine(Temp.Folder(), "settings.json"));
            settings.CoreVersion = Path.GetFileName(folder.Path);
            using (var engine = new Engine())
            using (var control = new Controller(engine, new Probe(), new Updater(root, Temp.Folder()), settings, root, NetworkId.Current))
            {
                var papers = 0;
                string said = null;
                control.PaperLaid += (s, n, t) => papers++;
                control.Noticed += (k, t) => said = k + ": " + t;
                var clock = Stopwatch.StartNew();
                await control.TurnOn().ConfigureAwait(false);
                var state = control.State;
                Suite.Line("         " + state.Mode + ", " + state.Strategy + ", strategies checked " + papers + ", " + clock.Elapsed.TotalSeconds.ToString("0.0") + " s; " + (said ?? "no messages"));
                Check.That(state.Mode == Mode.On && engine.Running || state.Mode == Mode.Problem && engine.Running || state.Mode == Mode.Off && !engine.Running, "the state does not match winws2");

                // a strategy picked by hand turns on in any network
                await control.Pick(folder.Strategies.First(s => s.Name == "ALT11").Name).ConfigureAwait(false);
                Suite.Line("         ALT11 by hand: " + control.State.Mode + ", YouTube " + control.State.YouTube + ", Discord " + control.State.Discord);
                Check.That(engine.Running, "ALT11 does not work");
                await control.TurnOff().ConfigureAwait(false);
                Check.That(Winws().Length == 0, "winws2 is still running");
            }
        }
    }

    /// <summary>The real driver behind the real window: it must not stay in Windows after the bypass is off. Needs administrator rights.</summary>
    [Real]
    static class RealDriverTests
    {
        static string root, driver;

        /// <summary>An own copy of the core, so that the driver of an installed program is never touched.</summary>
        static async Task PrepareAsync()
        {
            RealEngineTests.NeedAdmin();
            Check.That(RealEngineTests.Winws().Length == 0, "someone else is already running winws2, staying out of the way");
            Check.Same<string>(null, Conflicts.DriverPath(), "WinDivert is already loaded, restart Windows first;");
            if (root != null) return;
            var core = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var folder = Temp.Folder("driver");
            var copy = Path.Combine(folder, "core", core.Version);
            foreach (var file in Directory.GetFiles(core.Path, "*", SearchOption.AllDirectories))
            {
                var to = copy + file.Substring(core.Path.TrimEnd('\\').Length);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(file, to);
            }
            var settings = Settings.Load(Path.Combine(folder, @"data\settings.json"));
            settings.CoreVersion = core.Version;
            settings.Remember(NetworkId.Current() ?? "", "ALT3");
            settings.Save();
            driver = Path.Combine(copy, @"bin\WinDivert64.sys");
            root = folder;
        }

        /// <summary>Windows does not let anyone write to the file of a loaded driver: a sign that does not depend on the list of services.</summary>
        static bool InMemory()
        {
            try { using (new FileStream(driver, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) return false; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; }
        }

        static void Loaded(string when)
        {
            Check.Same(driver.ToLowerInvariant(), Conflicts.DriverPath()?.ToLowerInvariant(), when + ": the loaded driver");
            Check.That(InMemory(), when + ": the driver is registered but not in memory");
        }

        static void Unloaded(string when)
        {
            Check.Same<string>(null, Conflicts.DriverPath(), when + ": the driver is still registered;");
            Check.That(!InMemory(), when + ": the driver is still in memory");
            Suite.Line("         " + when + ": unloaded");
        }

        static void Live(Func<LiveTests.Rig, Task> story) => LiveTests.Live(async r =>
        {
            await r.Click("green");
            await r.On(20000);
            Loaded("while the bypass is on");
            await story(r);
        }, r =>
        {
            r.Root = root;
            r.Real = new Engine();
            // after an exit with the bypass on the program turns it on by itself, and here every story starts with the button
            var settings = Settings.Load(Path.Combine(root, @"data\settings.json"));
            settings.WasOn = false;
            settings.Save();
            r.Probe.Script = n => FakeProbe.Both;
        }, core: false);

        static void Try(Action story)
        {
            PrepareAsync().GetAwaiter().GetResult();
            try { story(); }
            finally { Conflicts.UnloadOwnDriverAsync(root).GetAwaiter().GetResult(); }
        }

        [Test("the red button unloads the driver")]
        public static void Red() => Try(() => Live(async r =>
        {
            await r.Click("red");
            await LiveTests.Rig.Wait(() => Conflicts.DriverPath() == null, "the driver to unload", 10000);
            Unloaded("after the red button");
        }));

        [Test("exit unloads the driver before the program ends; a window hidden to the tray keeps it")]
        public static void Leave() => Try(() =>
        {
            Live(async r =>
            {
                r.Control.Settings.CloseToTray = true;
                await r.Click("close");
                await Task.Delay(1000);
                Check.That(!r.Window.Visible && r.Real.Running, "the close button did more than hide the window");
                Loaded("hidden to the tray");
                r.App.Leave();
                await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "the exit", 15000);
            });
            Unloaded("after the exit from the tray");
        });

        [Test("the close button without the tray unloads the driver")]
        public static void Close() => Try(() =>
        {
            Live(async r =>
            {
                r.Control.Settings.CloseToTray = false;
                await r.Click("close");
                await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "the exit", 15000);
            });
            Unloaded("after the close button");
        });

        [Test("the program was killed: the driver it left is unloaded at the next turn-off")]
        public static void Killed() => Try(() =>
        {
            using (var parent = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "hold \"" + Path.GetDirectoryName(Path.GetDirectoryName(driver)) + "\"") { UseShellExecute = false, CreateNoWindow = true }))
            {
                Check.Until(() => RealEngineTests.Winws().Length == 1 && Conflicts.DriverPath() != null, "winws2 with the driver", 15000).GetAwaiter().GetResult();
                parent.Kill();
                Check.Until(() => RealEngineTests.Winws().Length == 0, "winws2 to close").GetAwaiter().GetResult();
            }
            Suite.Line("         right after the kill: " + (Conflicts.DriverPath() == null ? "Windows unloaded the driver by itself" : "the driver stayed"));
            Live(async r =>
            {
                await r.Click("red");
                await LiveTests.Rig.Wait(() => Conflicts.DriverPath() == null, "the driver to unload", 10000);
                Unloaded("after the next turn-off");
            });
        });
    }

    /// <summary>The program itself from installation to removal, by clicks in its window. Needs administrator rights.</summary>
    [Real]
    static class RealAppTests
    {
        static readonly string Home = Installer.Default.Home;
        static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Packets, Please.lnk");
        static bool ours;

        static Process[] Apps() => Process.GetProcessesByName("PacketsPlease");
        static IntPtr Window() { foreach (var p in Apps()) if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle; return IntPtr.Zero; }
        static string LogText() { try { using (var s = new FileStream(Path.Combine(Home, @"data\log.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s)) return r.ReadToEnd(); } catch (IOException) { return ""; } }
        static bool Registered() { using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PacketsPlease")) return key != null; }

        static async Task Click(int x, int y)
        {
            var window = Window();
            GetClientRect(window, out var size);
            var p = (IntPtr)((int)(y * size.Right / 680.0) << 16 | (int)(x * size.Right / 680.0));
            PostMessage(window, 0x200, IntPtr.Zero, p);
            PostMessage(window, 0x201, (IntPtr)1, p);
            PostMessage(window, 0x202, IntPtr.Zero, p);
            await Task.Delay(300).ConfigureAwait(false);
        }

        static void Shot(string name)
        {
            if (WindowTests.Shots == null || Window() == IntPtr.Zero) return;
            GetClientRect(Window(), out var size);
            using (var picture = new Bitmap(size.Right, size.Bottom))
            {
                using (var g = Graphics.FromImage(picture)) { var dc = g.GetHdc(); PrintWindow(Window(), dc, 2); g.ReleaseHdc(dc); }
                picture.Save(Path.Combine(WindowTests.Shots, "real-" + name + ".png"), ImageFormat.Png);
            }
        }

        static void Signal(string name) { using (var e = EventWaitHandle.OpenExisting(@"Global\PacketsPlease." + name)) e.Set(); }

        [Test("first start: the program installs itself and opens the window")]
        public static async Task Install()
        {
            RealEngineTests.NeedAdmin();
            Check.That(!Directory.Exists(Home) && !Registered() && Apps().Length == 0, "the program is already installed, the test leaves it alone");
            ours = true;
            using (var first = Process.Start(new ProcessStartInfo(Installer.Self) { UseShellExecute = false })) Check.That(first.WaitForExit(20000), "the first start did not finish");
            await Check.Until(() => Window() != IntPtr.Zero, "the window", 15000).ConfigureAwait(false);
            await Task.Delay(1000).ConfigureAwait(false);
            Check.That(Window() != IntPtr.Zero, "the window appeared and vanished");
            Check.That(File.Exists(Installer.Default.Exe) && File.Exists(Link) && Registered(), "no file, shortcut or entry");
            Check.Same(Path.GetFullPath(Installer.Default.Exe).ToLowerInvariant(), Apps().Single().MainModule.FileName.ToLowerInvariant(), "the running copy is not the installed one");
            Shot("first");
            Check.That(WindowTests.Shots == null || File.Exists(Path.Combine(WindowTests.Shots, "real-first.png")), "could not take a shot of the window");
        }

        [Test("a second start shows the window instead of adding a copy")]
        public static async Task Second()
        {
            Check.That(ours && Window() != IntPtr.Zero, "the installation failed or there is no window");
            await Click(659, 14).ConfigureAwait(false);
            await Check.Until(() => Window() == IntPtr.Zero, "the window hid").ConfigureAwait(false);
            using (var second = Process.Start(new ProcessStartInfo(Installer.Default.Exe) { UseShellExecute = false })) Check.That(second.WaitForExit(10000), "the second copy is still running");
            await Check.Until(() => Window() != IntPtr.Zero, "the window to show up").ConfigureAwait(false);
            Check.Same(1, Apps().Length, "copies");
        }

        [Test("the 'let through' button: the core is downloaded from GitHub, the bypass turns on")]
        public static async Task Enable()
        {
            Check.That(ours, "the installation failed");
            await Click(308, 172).ConfigureAwait(false);
            await Check.Until(() => LogText().Contains("Ядро") || RealEngineTests.Winws().Length > 0 || Directory.Exists(Path.Combine(Home, "core")), "the download to start", 20000).ConfigureAwait(false);
            Shot("checking");
            // with a VPN the sites are open anyway: the search notices it and honestly does not turn on, so pick a strategy by hand from here on
            await Check.Until(() => LogText().Contains("Без обхода:") || RealEngineTests.Winws().Length > 0, "the search to decide", 60000).ConfigureAwait(false);
            await Task.Delay(3000).ConfigureAwait(false);
            Shot("decision");
        }

        [Test("a bypass that is on survives a restart of the program through the autostart task")]
        public static async Task Autostart()
        {
            Check.That(ours, "the installation failed");
            Signal("Exit");
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "the exit", 15000).ConfigureAwait(false);
            var settings = Settings.Load(Path.Combine(Home, @"data\settings.json"));
            Check.That(settings.CoreVersion != null, "the core was not installed");
            settings.Remember(NetworkId.Current() ?? "", "ALT11");
            settings.WasOn = true;
            settings.Save();
            using (Process.Start(new ProcessStartInfo(Installer.Default.Exe) { UseShellExecute = false })) { }
            await Check.Until(() => Window() != IntPtr.Zero && RealEngineTests.Winws().Length == 1, "the window and winws2", 30000).ConfigureAwait(false);
            await Check.Until(() => LogText().Contains("Проверка ALT11"), "the check", 40000).ConfigureAwait(false);
            await Task.Delay(6000).ConfigureAwait(false);
            Shot("on");

            await Click(198, 429).ConfigureAwait(false);
            Shot("settings");
            await Click(420, 212).ConfigureAwait(false);
            await Check.Until(() => Installer.Default.AutostartAsync().Result, "the task in the scheduler", 10000).ConfigureAwait(false);
            Signal("Exit");
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "the exit", 15000).ConfigureAwait(false);

            Check.Same(0, await Tool.RunAsync("schtasks.exe", "/run /tn PacketsPlease").ConfigureAwait(false), "starting the task");
            await Check.Until(() => Apps().Length == 1 && RealEngineTests.Winws().Length == 1, "the bypass after signing in to Windows", 30000).ConfigureAwait(false);
            Check.That(Window() == IntPtr.Zero, "the window must not pop up on autostart");
        }

        [Test("'remove the program' cleans up everything: files, shortcut, entry, task")]
        public static async Task Uninstall()
        {
            Check.That(ours, "the installation failed");
            try { await UninstallByHand().ConfigureAwait(false); }
            finally
            {
                // if the button did not work, the test still removes what it installed
                if (Directory.Exists(Home) || Registered())
                {
                    Suite.Line("         cleaning up after the test");
                    foreach (var app in Apps()) { app.Kill(); app.WaitForExit(5000); }
                    if (WindowTests.Shots != null && File.Exists(Path.Combine(Home, @"data\log.txt"))) File.Copy(Path.Combine(Home, @"data\log.txt"), Path.Combine(WindowTests.Shots, "real-log.txt"), true);
                    await Installer.Default.UninstallAsync().ConfigureAwait(false);
                    if (Directory.Exists(Home)) Directory.Delete(Home, true);
                }
            }
        }

        static async Task UninstallByHand()
        {
            if (WindowTests.Shots != null) File.WriteAllText(Path.Combine(WindowTests.Shots, "real-log.txt"), LogText());
            Signal("Show");
            await Check.Until(() => Window() != IntPtr.Zero, "the window").ConfigureAwait(false);
            await Task.Delay(500).ConfigureAwait(false);
            await Click(198, 429).ConfigureAwait(false);
            await Click(581, 438).ConfigureAwait(false);
            Shot("uninstall");
            await Click(600, 432).ConfigureAwait(false);
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "the program to close", 20000).ConfigureAwait(false);
            await Check.Until(() => !Directory.Exists(Home), "the folder to be deleted", 40000).ConfigureAwait(false);
            Check.That(!File.Exists(Link), "the shortcut is still there");
            Check.That(!Registered(), "the entry in the list of programs is still there");
            Check.That(!await Installer.Default.AutostartAsync().ConfigureAwait(false), "the task is still there");
        }

        struct Size4 { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Size4 size);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, int flags);
    }
}
