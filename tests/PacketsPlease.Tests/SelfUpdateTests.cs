using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;
using PacketsPlease.UI;

namespace PacketsPlease.Tests
{
    /// <summary>Обновление самой программы. Всё происходит во временной папке: установленную программу и систему эти проверки не трогают.</summary>
    [Alone]
    static class SelfUpdateTests
    {
        const string Next = "9.9.9";

        /// <summary>Настоящая программа, у которой в свойствах файла другая версия. У сломанной испорчено имя файла настроек, и она падает при запуске.</summary>
        static string Exe(bool broken = false)
        {
            var data = File.ReadAllBytes(Installer.Self);
            void Swap(string was, string now)
            {
                byte[] a = Encoding.Unicode.GetBytes(was), b = Encoding.Unicode.GetBytes(now);
                var found = 0;
                for (var i = 0; i + a.Length <= data.Length; i++)
                {
                    var j = 0;
                    while (j < a.Length && data[i + j] == a[j]) j++;
                    if (j < a.Length) continue;
                    Buffer.BlockCopy(b, 0, data, i, b.Length);
                    found++;
                }
                Check.That(found > 0, "в программе нет строки " + was);
            }
            Swap(Installer.OwnVersion, Next);
            if (broken) Swap("settings.json", "settings.j|on");
            var file = Path.Combine(Temp.Folder(), "PacketsPlease.exe");
            File.WriteAllBytes(file, data);
            return file;
        }

        static FakeGitHub Hub(string exe) => new FakeGitHub(exe) { Tag = "v" + Next, Name = "PacketsPlease.exe" };

        [Test("новый выпуск находится, а старый, пробный, пустой и отсутствующий не предлагаются")]
        public static async Task Finding()
        {
            Check.Same(Next, Installer.VersionOf(Exe()).Substring(0, 5), "версия поддельного выпуска");
            using (var hub = Hub(Exe()))
            {
                Task<Release> Ask(string mine) => new AppUpdater(Temp.Folder(), mine, hub.Api).LatestAsync(CancellationToken.None);
                Check.Same(Next, (await Ask("0.1.0"))?.Version);
                Check.Same(null, await Ask(Next), "та же версия");
                Check.Same(null, await Ask("10.0.0"), "версия старее");
                hub.Tag = "v9.9.9-beta";
                Check.Same(null, await Ask("0.1.0"), "пробный выпуск");
                hub.Tag = "v" + Next;
                hub.Name = "source.zip";
                Check.Same(null, await Ask("0.1.0"), "выпуск без exe");
                hub.Missing = true;
                Check.Same(null, await Ask("0.1.0"), "выпусков ещё не было");
                hub.Missing = false;
                hub.Down = true;
                await Check.Throws<CoreException>(() => Ask("0.1.0"));
            }
        }

        [Test("скачанное проверяется: сумма, размер, версия, адрес; плохой файл не остаётся")]
        public static async Task Refusing()
        {
            async Task Refused(string archive, Action<FakeGitHub> spoil, string why)
            {
                using (var hub = Hub(archive))
                {
                    spoil(hub);
                    var temp = Temp.Folder();
                    var updater = new AppUpdater(temp, "0.1.0", hub.Api);
                    var release = await updater.LatestAsync(CancellationToken.None);
                    if (why.Contains("не защищён")) release.Url = "http://example.com/PacketsPlease.exe";
                    var error = await Check.Throws<CoreException>(() => updater.DownloadAsync(release, null, CancellationToken.None));
                    Check.That(error.Message.Contains(why), "ждали «" + why + "», получили «" + error.Message + "»");
                    Check.Same(0, Directory.GetFiles(temp).Length, "осталось файлов");
                }
            }
            await Refused(Exe(), h => h.Digest = new string('0', 64), "сумма не сошлась");
            await Refused(Exe(), h => h.NoDigest = true, "нет контрольной суммы");
            await Refused(Exe(), h => h.Cut = true, "оборвалась");
            await Refused(Exe(), h => { }, "не защищён");
            await Refused(Installer.Self, h => { }, "другая версия");
            await Refused(FakeCore.Zip("2.0.1"), h => { }, "другая версия");
        }

        [Test("замена: прежняя версия сохраняется и возвращается; более новую установленную узнаём")]
        public static void Replace()
        {
            var installer = new Installer(Temp.Folder());
            Check.That(!installer.HasSameFile && installer.NewerInstalled == null && !installer.Restore(), "пустая папка");
            File.Copy(Exe(), installer.Exe);
            Check.Same(Next, installer.NewerInstalled);
            installer.Install();
            Check.That(installer.HasSameFile && installer.NewerInstalled == null, "новый файл не встал");
            Check.That(!File.Exists(installer.Exe + ".new"), "остался промежуточный файл");
            Check.That(installer.Restore(), "вернуть нечего");
            Check.Same(Next, installer.NewerInstalled, "вернулась");
            AppUpdater.Clean(Path.Combine(installer.Home, @"data\temp"));
            Check.Same(0, Directory.GetFiles(Path.Combine(installer.Home, @"data\temp")).Length, "временных файлов");
        }

        [Test("в окне: сначала предлагаем программу, посреди проверки не предлагаем, ошибку объясняем, обход не страдает")]
        public static void Offer()
        {
            using (var hub = Hub(Exe()))
                LiveTests.Live(async r =>
                {
                    await r.Click("green");
                    await r.On();
                    Check.That(!await r.Control.LookForUpdate(), "ядро ведь не ответило");
                    await Task.Delay(50);
                    Check.That(r.Control.State.OfferIsApp && r.Control.State.Offer.Version == Next, "обновление не предложено");
                    r.SamePicture("offer-app");
                    Check.That(r.App.Menu.Items.OfType<Menus.Row>().Any(i => i.Text == "Обновить до " + Next), "нет в меню трея");
                    hub.Digest = new string('0', 64);
                    await r.Control.LookForUpdate();
                    await Task.Delay(50);
                    await r.Click("update");
                    await LiveTests.Rig.Wait(() => r.Window.Telegram != null, "объяснения");
                    Check.That(r.Window.Telegram.Contains("не обновилась") && r.Window.Telegram.Contains("сумма"), r.Window.Telegram);
                    Check.That(r.Engine.Running && r.Control.State.Mode == Mode.On && r.Control.State.Download == null, "обход пострадал");
                    r.SamePicture("offer-failed");
                    await r.Click("telegram");
                    _ = r.Control.Search();
                    await LiveTests.Rig.Wait(() => r.Control.State.Mode == Mode.Searching, "подбора");
                    Check.That(r.Control.State.NewApp != null && !r.Window.Buttons.Contains("update"), "предложили посреди подбора");
                    await r.On();
                    Check.That(r.Window.Buttons.Contains("update"), "после подбора не вернулось");
                }, r => r.Self = new AppUpdater(Path.Combine(r.Root, "temp"), "0.1.0", hub.Api));
        }

        [Test("целиком: скачали, прежняя закрылась, новая встала на место и запустилась, настройки целы")]
        public static void Whole() => Update(false);

        [Test("целиком: новая версия падает при запуске, прежняя возвращается сама")]
        public static void Broken() => Update(true);

        static void Update(bool broken)
        {
            // программа просит права администратора; здесь они не нужны
            Environment.SetEnvironmentVariable("__COMPAT_LAYER", "RunAsInvoker");
            Mutex only = null;
            EventWaitHandle exit = null;
            Installer installer = null;
            Process[] Running() => Process.GetProcessesByName(Installer.Name).Where(p => { try { return p.MainModule.FileName.StartsWith(installer.Home, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } }).ToArray();
            string LogText() { try { return File.ReadAllText(Path.Combine(installer.Home, @"data\log.txt")); } catch (IOException) { return ""; } }
            using (var hub = Hub(Exe(broken)))
                try
                {
                    LiveTests.Live(async r =>
                    {
                        r.Control.Settings.Remember("дом", "ALT10");
                        r.Control.Settings.Save();
                        await r.Control.LookForUpdate();
                        r.Window.Hide();
                        _ = r.Control.TakeOffer();
                        await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "просьбы закрыться от новой версии", 15000);
                    }, r =>
                    {
                        installer = new Installer(r.Root);
                        File.Copy(Installer.Self, installer.Exe);
                        only = new Mutex(true, global::PacketsPlease.Program.KeyOf(installer));
                        r.Exit = exit = new EventWaitHandle(false, EventResetMode.ManualReset, global::PacketsPlease.Program.KeyOf(installer) + ".Exit");
                        r.Self = new AppUpdater(Path.Combine(r.Root, @"data\temp"), "0.1.0", hub.Api);
                    });
                    only.ReleaseMutex();
                    var clock = Stopwatch.StartNew();
                    var wanted = broken ? "Запуск " + Installer.OwnVersion + " --tray --failed=" + Next : "Запуск " + Next + " --tray --updated";
                    while (!LogText().Contains(wanted))
                    {
                        Check.That(clock.ElapsedMilliseconds < 20000, "нет строки «" + wanted + "» в журнале, есть: " + LogText());
                        Thread.Sleep(20);
                    }
                    Suite.Line("         " + (broken ? "прежняя вернулась за " : "новая запустилась за ") + clock.ElapsedMilliseconds + " мс");
                    // обновлявший exe убедился, что программа жива, и вышел; осталась одна программа на своём месте
                    Check.Until(() => Running().Length == 1, "выхода обновлявшего", 40000).Wait();
                    Thread.Sleep(500);
                    Check.Same(installer.Exe.ToLowerInvariant(), Running().Single().MainModule.FileName.ToLowerInvariant(), "работает");
                    Check.Same(broken ? Installer.OwnVersion : Next, Installer.VersionOf(installer.Exe).Substring(0, 5), "версия на диске");
                    Check.List(Settings.Load(Path.Combine(installer.Home, @"data\settings.json")).Known("дом"), "ALT10");
                    exit.Set();
                    Check.Until(() => Running().Length == 0, "закрытия", 15000).Wait();
                }
                finally
                {
                    foreach (var process in installer == null ? new Process[0] : Running()) { process.Kill(); process.WaitForExit(3000); }
                    only?.Dispose();
                }
        }
    }
}
