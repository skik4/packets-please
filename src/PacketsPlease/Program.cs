using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;
using PacketsPlease.Core;

namespace PacketsPlease
{
    static class Program
    {
        const string Key = @"Global\PacketsPlease";
        const string FolderArg = "--folder=", FailedArg = "--failed=";

        /// <summary>A copy started from its own folder does not get in the way of the installed one: it has its own lock and signals.</summary>
        internal static string KeyOf(Installer installer) => installer.OwnsSystem ? Key : Key + "." + StableHash(installer.Home.ToLowerInvariant()).ToString("x8");

        static uint StableHash(string text) => text.Aggregate(2166136261u, (hash, c) => unchecked((hash ^ c) * 16777619));

        /// <summary>The argument with which another copy will work in the same folder.</summary>
        internal static string FolderOf(Installer installer) => installer.OwnsSystem ? "" : " " + FolderArg + "\"" + installer.Home + "\"";

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Log.Write("Ошибка окна: " + e.Exception);
            // no Windows error dialog: while it is on the screen, the previous version cannot return to its place
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log.Write("Ошибка: " + e.ExceptionObject); Environment.Exit(1); };

            // --folder: work right from the given folder and change nothing in the system; needed for tests
            var folder = args.FirstOrDefault(a => a.StartsWith(FolderArg, StringComparison.Ordinal))?.Substring(FolderArg.Length);
            var installer = folder == null ? Installer.Default : new Installer(Path.GetFullPath(folder));
            var update = args.Contains("--update");
            var key = KeyOf(installer);

            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, key + ".Show"))
            using (var exit = new EventWaitHandle(false, EventResetMode.ManualReset, key + ".Exit"))
            using (var alive = new EventWaitHandle(false, EventResetMode.ManualReset, key + ".Alive"))
            using (var only = new Mutex(false, key))
            {
                if (args.Contains("--uninstall")) return Uninstall(installer, only, exit);

                if (installer.IsInstalledCopy || folder != null && !update)
                {
                    if (!Take(only, 0)) { show.Set(); return 0; }
                    exit.Reset();
                    Work(installer, args, show, exit, alive);
                    only.ReleaseMutex();
                    return 0;
                }

                var newer = installer.NewerInstalled;
                if (newer != null && MessageBox.Show("Уже установлена версия " + newer + ", а это более старая " + Installer.OwnVersion + ".\nЗаменить на старую? Настройки останутся.", Installer.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                {
                    Start(installer, "")?.Dispose();
                    return 0;
                }
                if (!Take(only, 0))
                {
                    if (installer.HasSameFile) { show.Set(); return 0; }
                    // another version is running: it closes and makes room
                    exit.Set();
                    if (!Take(only, 20000)) return 1;
                }
                exit.Reset();
                return Settle(installer, args.Contains("--tray") ? " --tray" : "", update, only, alive);
            }
        }

        static void Work(Installer installer, string[] args, EventWaitHandle show, EventWaitHandle exit, EventWaitHandle alive)
        {
            Log.Open(Path.Combine(installer.Home, "data", "log.txt"));
            Log.Write("Запуск " + Installer.OwnVersion + " " + string.Join(" ", args));
            using (var app = new App(installer.Home, installer, args.Contains("--tray"), show, exit))
            {
                var failed = args.FirstOrDefault(a => a.StartsWith(FailedArg, StringComparison.Ordinal))?.Substring(FailedArg.Length);
                if (failed != null) app.Say("Версия " + failed + " не запустилась, вернули прежнюю.");
                else if (args.Contains("--updated")) app.Say("Программа обновлена до " + Installer.OwnVersion + ".");

                // the window is created and messages are flowing, so the program has started
                EventHandler first = null;
                first = (s, e) => { Application.Idle -= first; alive.Set(); };
                Application.Idle += first;
                Application.Run(app);
            }
        }

        /// <summary>Puts this copy in place. If there was a previous version and the new one did not start, brings the previous one back.</summary>
        static int Settle(Installer installer, string tray, bool update, Mutex only, EventWaitHandle alive)
        {
            var had = File.Exists(installer.Exe);
            try { installer.Install(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                only.ReleaseMutex();
                MessageBox.Show("Не получилось установить программу: " + e.Message, Installer.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                if (had) Start(installer, tray)?.Dispose();
                return 1;
            }
            alive.Reset();
            only.ReleaseMutex();
            using (var process = Start(installer, tray + (update ? " --updated" : "")))
            {
                if (!had || Lives(process, alive)) return 0;
                try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                process.WaitForExit(5000);
            }
            if (installer.Restore()) Start(installer, tray + " " + FailedArg + Installer.OwnVersion)?.Dispose();
            return 1;
        }

        static bool Lives(Process process, EventWaitHandle alive)
        {
            using (var gone = new ManualResetEvent(false) { SafeWaitHandle = new SafeWaitHandle(process.Handle, false) })
                return WaitHandle.WaitAny(new WaitHandle[] { alive, gone }, 30000) == 0;
        }

        static Process Start(Installer installer, string args) => Process.Start(new ProcessStartInfo(installer.Exe, args + FolderOf(installer)) { UseShellExecute = false });

        static bool Take(Mutex only, int wait)
        {
            try { return only.WaitOne(wait); }
            // the previous program crashed without releasing the lock: it is ours now
            catch (AbandonedMutexException) { return true; }
        }

        // "Uninstall" in Windows Settings
        static int Uninstall(Installer installer, Mutex only, EventWaitHandle exit)
        {
            if (MessageBox.Show("Удалить " + Installer.Title + " вместе с ядром, настройками и автозапуском?", Installer.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 1;
            exit.Set();
            if (!Take(only, 20000)) return 1;
            installer.UninstallAsync().GetAwaiter().GetResult();
            installer.RemoveSelfAfterExit();
            only.ReleaseMutex();
            return 0;
        }
    }
}
