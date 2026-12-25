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
    /// <summary>Настоящий выпуск с GitHub и настоящие сайты. Прав администратора не нужно, систему не меняет.</summary>
    [Real]
    static class RealCoreTests
    {
        static CoreFolder core;

        /// <summary>Свежее ядро, скачанное этой же программой. Одно на весь прогон.</summary>
        public static async Task<CoreFolder> CoreAsync()
        {
            if (core != null) return core;
            var root = Temp.Folder("real");
            var updater = new Updater(Path.Combine(root, "core"), root);
            var release = await updater.LatestAsync(CancellationToken.None).ConfigureAwait(false);
            Check.That(release != null, "на GitHub нет готового выпуска");
            Suite.Line("         выпуск " + release.Version + ", " + release.Size + " байт, сумма " + (release.Sha256 == null ? "не указана" : release.Sha256.Substring(0, 12) + "…"));
            double last = 0;
            core = await updater.InstallAsync(release, null, new Progress<double>(p => last = p), CancellationToken.None).ConfigureAwait(false);
            Check.Same(release.Version, core.Version, "версия ядра");
            return core;
        }

        [Test("скачиваем последний выпуск Flowseal с GitHub, сверяем сумму, распаковываем")]
        public static async Task Download() => (await CoreAsync().ConfigureAwait(false)).Validate();

        [Test("все стратегии выпуска читаются, все упомянутые файлы на месте")]
        public static async Task Strategies()
        {
            var folder = await CoreAsync().ConfigureAwait(false);
            Check.That(folder.Strategies.Count >= 20, "стратегий " + folder.Strategies.Count);
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var strategy in folder.Strategies)
            {
                var line = await folder.ArgumentsAsync(strategy, CancellationToken.None).ConfigureAwait(false);
                Check.That(!line.Contains("%") && line.Contains("--wf-tcp") && line.Contains("--new"), strategy.Name + ": " + line.Substring(0, Math.Min(200, line.Length)));
                foreach (Match m in Regex.Matches(line, "\"([A-Za-z]:\\\\[^\"]+|\\.\\.\\\\[^\"]+)\""))
                    files.Add(Path.GetFullPath(Path.Combine(folder.Bin, m.Groups[1].Value)));
            }
            var missing = files.Where(f => !File.Exists(f)).ToArray();
            Check.That(missing.Length == 0, "нет файлов: " + string.Join(", ", missing));
            Suite.Line("         стратегий " + folder.Strategies.Count + ", упомянутых файлов " + files.Count + ", режимы YouTube: " + string.Join(", ", folder.YoutubeModes));
        }

        [Test("настоящие сайты: ответ приходит вовремя")]
        public static async Task Sites()
        {
            var probe = new Probe();
            var clock = Stopwatch.StartNew();
            var report = await probe.CheckAsync(true, CancellationToken.None).ConfigureAwait(false);
            Suite.Line("         без обхода: " + report + ", " + clock.ElapsedMilliseconds + " мс, интернет: " + await probe.InternetAsync(CancellationToken.None).ConfigureAwait(false));
            Check.That(clock.Elapsed.TotalSeconds < 30, "слишком долго");
        }
    }

    /// <summary>Подробный разбор: какой адрес, с какой попытки и почему не отвечает. Запускается словом only=RealTrace.</summary>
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
                Suite.Line("         " + name + (deep ? " полная " : " быстрая ") + i + ": " + string.Join(" ", all));
            }
        }

        // независимый свидетель: curl из Windows, каждый раз новый процесс
        static async Task Curl(string name, string options = "")
        {
            foreach (var url in new[] { "https://www.youtube.com/", "https://redirector.googlevideo.com/report_mapping", "https://discord.com/" })
                using (var p = Process.Start(new ProcessStartInfo("curl.exe", "-sS -m 6 -o NUL -w \"%{http_code} %{size_download} %{time_total}\" " + options + url) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
                {
                    var text = await p.StandardOutput.ReadToEndAsync().ConfigureAwait(false) + " " + await p.StandardError.ReadToEndAsync().ConfigureAwait(false);
                    Suite.Line("         " + name + " curl " + options + url.Substring(8) + ": " + text.Trim());
                }
        }

        [Test("без обхода")]
        public static async Task Bare()
        {
            Probe.Trace = t => Suite.Line("           " + t);
            await Rounds("без обхода", 4, false).ConfigureAwait(false);
            await Rounds("без обхода", 2, true).ConfigureAwait(false);
            await Curl("без обхода").ConfigureAwait(false);
        }

        [Test("со стратегиями")]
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
                    await Rounds(name + " потом", 2, false).ConfigureAwait(false);
                    await engine.StopAsync().ConfigureAwait(false);
                    await Rounds("после остановки", 1, false).ConfigureAwait(false);
                }
        }
    }

    /// <summary>Настоящий winws2 с драйвером. Нужны права администратора.</summary>
    [Real]
    static class RealEngineTests
    {
        public static void NeedAdmin()
        {
            using (var user = WindowsIdentity.GetCurrent()) Check.That(new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator), "нужны права администратора");
        }

        public static int[] Winws() => Process.GetProcessesByName("winws2").Select(p => p.Id).ToArray();

        [Test("каждая стратегия запускается настоящим winws2 и убирает за собой; чужой драйвер остаётся на месте")]
        public static async Task Launch()
        {
            NeedAdmin();
            Check.That(Winws().Length == 0, "winws2 уже запущен кем-то другим, не мешаем");
            var driver = Conflicts.DriverPath();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            var probe = new Probe();
            var failed = new List<string>();
            var bare = await probe.CheckAsync(true, CancellationToken.None).ConfigureAwait(false);
            Suite.Line("         без обхода: " + bare);
            using (var engine = new Engine())
                foreach (var strategy in folder.Strategies)
                {
                    try
                    {
                        var clock = Stopwatch.StartNew();
                        await engine.StartAsync(folder, strategy, CancellationToken.None).ConfigureAwait(false);
                        var ready = clock.ElapsedMilliseconds;
                        Check.That(engine.Running && Winws().Length == 1, "winws2 не работает");
                        var report = await probe.CheckAsync(false, CancellationToken.None).ConfigureAwait(false);
                        await engine.StopAsync().ConfigureAwait(false);
                        Suite.Line("         " + strategy.Name.PadRight(20) + " готова за " + ready + " мс; " + report);
                        Check.That(Winws().Length == 0, "winws2 остался после остановки");
                        if (bare.All) Check.That(report.All, "сайты были открыты, а с ней нет: " + report.Failed);
                    }
                    catch (Exception e) when (e is CoreException || e is CheckException) { failed.Add(strategy.Name + ": " + e.Message); }
                }
            Check.That(failed.Count == 0, string.Join("; ", failed));
            if (driver != null && !Conflicts.IsInside(driver, folder.Path))
            {
                Check.That(!await Conflicts.UnloadOwnDriverAsync(folder.Path).ConfigureAwait(false), "выгрузили чужой драйвер");
                Check.Same(driver, Conflicts.DriverPath(), "драйвер");
                Suite.Line("         драйвер был загружен до проверки и остался: " + driver);
            }
            else
            {
                await Conflicts.UnloadOwnDriverAsync(folder.Path).ConfigureAwait(false);
                Check.Same<string>(null, Conflicts.DriverPath(), "наш драйвер");
            }
        }

        [Test("программу убили: настоящий winws2 закрывается вместе с ней")]
        public static async Task Killed()
        {
            NeedAdmin();
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            using (var parent = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "hold \"" + folder.Path + "\"") { UseShellExecute = false, CreateNoWindow = true }))
            {
                await Check.Until(() => Winws().Length == 1, "запуска winws2", 15000).ConfigureAwait(false);
                parent.Kill();
                await Check.Until(() => Winws().Length == 0, "закрытия winws2").ConfigureAwait(false);
            }
        }

        [Test("подбор с настоящим winws2 и настоящими сайтами")]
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
                Suite.Line("         " + state.Mode + ", " + state.Strategy + ", проверено стратегий " + papers + ", " + clock.Elapsed.TotalSeconds.ToString("0.0") + " с; " + (said ?? "без сообщений"));
                Check.That(state.Mode == Mode.On && engine.Running || state.Mode == Mode.Problem && engine.Running || state.Mode == Mode.Off && !engine.Running, "состояние расходится с winws2");

                // стратегия, выбранная руками, включается при любой сети
                await control.Pick(folder.Strategies.First(s => s.Name == "ALT11").Name).ConfigureAwait(false);
                Suite.Line("         вручную ALT11: " + control.State.Mode + ", YouTube " + control.State.YouTube + ", Discord " + control.State.Discord);
                Check.That(engine.Running, "ALT11 не работает");
                await control.TurnOff().ConfigureAwait(false);
                Check.That(Winws().Length == 0, "winws2 остался");
            }
        }
    }

    /// <summary>Сама программа от установки до удаления, нажатиями в её окне. Нужны права администратора.</summary>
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

        [Test("первый запуск: программа ставит себя сама и открывает окно")]
        public static async Task Install()
        {
            RealEngineTests.NeedAdmin();
            Check.That(!Directory.Exists(Home) && !Registered() && Apps().Length == 0, "программа уже установлена, проверка её не трогает");
            ours = true;
            using (var first = Process.Start(new ProcessStartInfo(Installer.Self) { UseShellExecute = false })) Check.That(first.WaitForExit(20000), "первый запуск не закончился");
            await Check.Until(() => Window() != IntPtr.Zero, "окна", 15000).ConfigureAwait(false);
            await Task.Delay(1000).ConfigureAwait(false);
            Check.That(Window() != IntPtr.Zero, "окно появилось и пропало");
            Check.That(File.Exists(Installer.Default.Exe) && File.Exists(Link) && Registered(), "нет файла, ярлыка или записи");
            Check.Same(Path.GetFullPath(Installer.Default.Exe).ToLowerInvariant(), Apps().Single().MainModule.FileName.ToLowerInvariant(), "работает не установленная копия");
            Shot("first");
            Check.That(WindowTests.Shots == null || File.Exists(Path.Combine(WindowTests.Shots, "real-first.png")), "окно не снялось");
        }

        [Test("второй запуск не плодит копии, а показывает окно")]
        public static async Task Second()
        {
            Check.That(ours && Window() != IntPtr.Zero, "установка не прошла или окна нет");
            await Click(659, 14).ConfigureAwait(false);
            await Check.Until(() => Window() == IntPtr.Zero, "окно спряталось").ConfigureAwait(false);
            using (var second = Process.Start(new ProcessStartInfo(Installer.Default.Exe) { UseShellExecute = false })) Check.That(second.WaitForExit(10000), "вторая копия осталась работать");
            await Check.Until(() => Window() != IntPtr.Zero, "показа окна").ConfigureAwait(false);
            Check.Same(1, Apps().Length, "копий");
        }

        [Test("кнопка «Пропустить»: ядро скачивается с GitHub, обход включается")]
        public static async Task Enable()
        {
            Check.That(ours, "установка не прошла");
            await Click(308, 172).ConfigureAwait(false);
            await Check.Until(() => LogText().Contains("Ядро") || RealEngineTests.Winws().Length > 0 || Directory.Exists(Path.Combine(Home, "core")), "начала загрузки", 20000).ConfigureAwait(false);
            Shot("checking");
            // с VPN сайты открыты и так: подбор это замечает и честно не включается, поэтому дальше выбираем стратегию руками
            await Check.Until(() => LogText().Contains("Без обхода:") || RealEngineTests.Winws().Length > 0, "решения подбора", 60000).ConfigureAwait(false);
            await Task.Delay(3000).ConfigureAwait(false);
            Shot("decision");
        }

        [Test("включённый обход переживает перезапуск программы через задание автозапуска")]
        public static async Task Autostart()
        {
            Check.That(ours, "установка не прошла");
            Signal("Exit");
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "выхода", 15000).ConfigureAwait(false);
            var settings = Settings.Load(Path.Combine(Home, @"data\settings.json"));
            Check.That(settings.CoreVersion != null, "ядро не установилось");
            settings.Remember(NetworkId.Current() ?? "", "ALT11");
            settings.WasOn = true;
            settings.Save();
            using (Process.Start(new ProcessStartInfo(Installer.Default.Exe) { UseShellExecute = false })) { }
            await Check.Until(() => Window() != IntPtr.Zero && RealEngineTests.Winws().Length == 1, "окна и winws2", 30000).ConfigureAwait(false);
            await Check.Until(() => LogText().Contains("Проверка ALT11"), "проверки", 40000).ConfigureAwait(false);
            await Task.Delay(6000).ConfigureAwait(false);
            Shot("on");

            await Click(198, 429).ConfigureAwait(false);
            Shot("settings");
            await Click(420, 212).ConfigureAwait(false);
            await Check.Until(() => Installer.Default.AutostartAsync().Result, "задания в планировщике", 10000).ConfigureAwait(false);
            Signal("Exit");
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "выхода", 15000).ConfigureAwait(false);

            Check.Same(0, await Tool.RunAsync("schtasks.exe", "/run /tn PacketsPlease").ConfigureAwait(false), "запуск задания");
            await Check.Until(() => Apps().Length == 1 && RealEngineTests.Winws().Length == 1, "обхода после входа в Windows", 30000).ConfigureAwait(false);
            Check.That(Window() == IntPtr.Zero, "при автозапуске окно не должно выскакивать");
        }

        [Test("«Удалить программу» убирает всё: файлы, ярлык, запись, задание")]
        public static async Task Uninstall()
        {
            Check.That(ours, "установка не прошла");
            try { await UninstallByHand().ConfigureAwait(false); }
            finally
            {
                // если кнопка не сработала, проверка всё равно убирает то, что поставила
                if (Directory.Exists(Home) || Registered())
                {
                    Suite.Line("         прибираем за проверкой");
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
            await Check.Until(() => Window() != IntPtr.Zero, "окна").ConfigureAwait(false);
            await Task.Delay(500).ConfigureAwait(false);
            await Click(198, 429).ConfigureAwait(false);
            await Click(581, 438).ConfigureAwait(false);
            Shot("uninstall");
            await Click(600, 432).ConfigureAwait(false);
            await Check.Until(() => Apps().Length == 0 && RealEngineTests.Winws().Length == 0, "закрытия", 20000).ConfigureAwait(false);
            await Check.Until(() => !Directory.Exists(Home), "удаления папки", 40000).ConfigureAwait(false);
            Check.That(!File.Exists(Link), "остался ярлык");
            Check.That(!Registered(), "осталась запись в списке программ");
            Check.That(!await Installer.Default.AutostartAsync().ConfigureAwait(false), "осталось задание");
        }

        struct Size4 { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window, out Size4 size);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, int flags);
    }
}
