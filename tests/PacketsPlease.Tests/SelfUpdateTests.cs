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
    /// <summary>Updates of the program itself. Everything happens in a temporary folder: these tests do not touch the installed program or the system.</summary>
    [Alone]
    static class SelfUpdateTests
    {
        const string Next = "9.9.9";

        /// <summary>The real program with another version in its file properties. The broken one has a spoiled settings file name and crashes at start.</summary>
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
                Check.That(found > 0, "the program has no string " + was);
            }
            Swap(Installer.OwnVersion, Next);
            if (broken) Swap("settings.json", "settings.j|on");
            var file = Path.Combine(Temp.Folder(), "PacketsPlease.exe");
            File.WriteAllBytes(file, data);
            return file;
        }

        static FakeGitHub Hub(string exe) => new FakeGitHub(exe) { Tag = "v" + Next, Name = "PacketsPlease.exe" };

        [Test("a new release is found; old, test, empty and missing ones are not offered")]
        public static async Task Finding()
        {
            Check.Same(Next, Installer.VersionOf(Exe()).Substring(0, 5), "the version of the fake release");
            using (var hub = Hub(Exe()))
            {
                Task<Release> Ask(string mine) => new AppUpdater(Temp.Folder(), mine, hub.Api).LatestAsync(CancellationToken.None);
                Check.Same(Next, (await Ask("0.1.0"))?.Version);
                Check.Same(null, await Ask(Next), "the same version");
                Check.Same(null, await Ask("10.0.0"), "an older version");
                hub.Tag = "v9.9.9-beta";
                Check.Same(null, await Ask("0.1.0"), "a test release");
                hub.Tag = "v" + Next;
                hub.Name = "source.zip";
                Check.Same(null, await Ask("0.1.0"), "a release without an exe");
                hub.Missing = true;
                Check.Same(null, await Ask("0.1.0"), "no releases yet");
                hub.Missing = false;
                hub.Down = true;
                await Check.Throws<CoreException>(() => Ask("0.1.0"));
            }
        }

        [Test("the download is checked: sum, size, version, address; a bad file does not stay")]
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
                    Check.That(error.Message.Contains(why), "expected '" + why + "', got '" + error.Message + "'");
                    Check.Same(0, Directory.GetFiles(temp).Length, "files left");
                }
            }
            await Refused(Exe(), h => h.Digest = new string('0', 64), "сумма не сошлась");
            await Refused(Exe(), h => h.NoDigest = true, "нет контрольной суммы");
            await Refused(Exe(), h => h.Cut = true, "оборвалась");
            await Refused(Exe(), h => { }, "не защищён");
            await Refused(Installer.Self, h => { }, "другая версия");
            await Refused(FakeCore.Zip("2.0.1"), h => { }, "другая версия");
        }

        [Test("replacing: the previous version is kept and comes back; a newer installed one is recognised")]
        public static void Replace()
        {
            var installer = new Installer(Temp.Folder());
            Check.That(!installer.HasSameFile && installer.NewerInstalled == null && !installer.Restore(), "an empty folder");
            File.Copy(Exe(), installer.Exe);
            Check.Same(Next, installer.NewerInstalled);
            installer.Install();
            Check.That(installer.HasSameFile && installer.NewerInstalled == null, "the new file is not in place");
            Check.That(!File.Exists(installer.Exe + ".new"), "the intermediate file is still there");
            Check.That(installer.Restore(), "there is nothing to bring back");
            Check.Same(Next, installer.NewerInstalled, "came back");
            AppUpdater.Clean(Path.Combine(installer.Home, @"data\temp"));
            Check.Same(0, Directory.GetFiles(Path.Combine(installer.Home, @"data\temp")).Length, "temporary files");
        }

        [Test("in the window: offer the program first, offer nothing during a check, explain an error, the bypass is not affected")]
        public static void Offer()
        {
            using (var hub = Hub(Exe()))
                LiveTests.Live(async r =>
                {
                    await r.Click("green");
                    await r.On();
                    Check.That(!await r.Control.LookForUpdate(), "the core did not answer after all");
                    await Task.Delay(50);
                    Check.That(r.Control.State.OfferIsApp && r.Control.State.Offer.Version == Next, "the update was not offered");
                    r.SamePicture("offer-app");
                    Check.That(r.App.Menu.Items.OfType<Menus.Row>().Any(i => i.Text == "Обновить до " + Next), "missing from the tray menu");
                    hub.Digest = new string('0', 64);
                    await r.Control.LookForUpdate();
                    await Task.Delay(50);
                    await r.Click("update");
                    await LiveTests.Rig.Wait(() => r.Window.Telegram != null, "the explanation");
                    Check.That(r.Window.Telegram.Contains("не обновилась") && r.Window.Telegram.Contains("сумма"), r.Window.Telegram);
                    Check.That(r.Engine.Running && r.Control.State.Mode == Mode.On && r.Control.State.Download == null, "the bypass was affected");
                    r.SamePicture("offer-failed");
                    await r.Click("telegram");
                    _ = r.Control.Search();
                    await LiveTests.Rig.Wait(() => r.Control.State.Mode == Mode.Searching, "the search");
                    Check.That(r.Control.State.NewApp != null && !r.Window.Buttons.Contains("update"), "offered in the middle of a search");
                    await r.On();
                    Check.That(r.Window.Buttons.Contains("update"), "did not come back after the search");
                }, r => r.Self = new AppUpdater(Path.Combine(r.Root, "temp"), "0.1.0", hub.Api));
        }

        [Test("as a whole: downloaded, the previous one closed, the new one took its place and started, settings are intact")]
        public static void Whole() => Update(false);

        [Test("as a whole: the new version crashes at start, the previous one comes back by itself")]
        public static void Broken() => Update(true);

        static void Update(bool broken)
        {
            // the program asks for administrator rights; they are not needed here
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
                        r.Control.Settings.Remember("home", "ALT10");
                        r.Control.Settings.Save();
                        await r.Control.LookForUpdate();
                        r.Window.Hide();
                        _ = r.Control.TakeOffer();
                        await LiveTests.Rig.Wait(() => r.Window.IsDisposed, "the new version to ask us to close", 15000);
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
                        Check.That(clock.ElapsedMilliseconds < 20000, "no line '" + wanted + "' in the log, there is: " + LogText());
                        Thread.Sleep(20);
                    }
                    Suite.Line("         " + (broken ? "the previous one came back in " : "the new one started in ") + clock.ElapsedMilliseconds + " ms");
                    // the updating exe has made sure that the program is alive and has exited; one program is left, in its place
                    Check.Until(() => Running().Length == 1, "the updating copy to exit", 40000).Wait();
                    Thread.Sleep(500);
                    Check.Same(installer.Exe.ToLowerInvariant(), Running().Single().MainModule.FileName.ToLowerInvariant(), "running");
                    Check.Same(broken ? Installer.OwnVersion : Next, Installer.VersionOf(installer.Exe).Substring(0, 5), "the version on disk");
                    Check.List(Settings.Load(Path.Combine(installer.Home, @"data\settings.json")).Known("home"), "ALT10");
                    exit.Set();
                    Check.Until(() => Running().Length == 0, "the program to close", 15000).Wait();
                }
                finally
                {
                    foreach (var process in installer == null ? new Process[0] : Running()) { process.Kill(); process.WaitForExit(3000); }
                    only?.Dispose();
                }
        }
    }
}
