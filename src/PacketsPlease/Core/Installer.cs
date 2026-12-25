using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Установка без мастера: программа кладёт себя в Program Files, делает ярлык в «Пуске»
    /// и запись в списке программ. Удаление убирает всё, что было создано.
    /// </summary>
    sealed class Installer
    {
        /// <summary>Имя для файлов, папок, реестра и планировщика: без запятой и пробела.</summary>
        public const string Name = "PacketsPlease";
        /// <summary>Имя, которое видит человек.</summary>
        public const string Title = "Packets, Please";
        const string Licenses = "LICENSES.txt";
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;

        public static readonly Installer Default = new Installer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name));

        public string Home { get; }
        public string Exe => Path.Combine(Home, Name + ".exe");
        static string Shortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Title + ".lnk");

        public Installer(string home) => Home = home;

        /// <summary>Ярлык, запись в списке приложений и автозапуск есть только у установленной копии. Запущенная из другой папки их не трогает.</summary>
        public bool OwnsSystem => string.Equals(Path.GetFullPath(Home), Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name)), StringComparison.OrdinalIgnoreCase);

        public static string Self => Assembly.GetExecutingAssembly().Location;
        public bool IsInstalledCopy => string.Equals(Path.GetFullPath(Self), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase);

        public static string VersionOf(string exe) => File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).FileVersion : null;
        /// <summary>Версия этой программы без последнего нуля: 0.1.0.</summary>
        public static readonly string OwnVersion = Short(VersionOf(Self));
        static string Short(string version) => Updater.Parse(version)?.ToString(3) ?? version;

        /// <summary>Установлен ровно этот файл. Одной версии мало: сборки с одним номером бывают разные.</summary>
        public bool HasSameFile => File.Exists(Exe) && Updater.Sha256(Exe) == Updater.Sha256(Self);
        /// <summary>Установленная версия, если она новее этой, иначе null.</summary>
        public string NewerInstalled => AppUpdater.IsNewer(VersionOf(Exe), OwnVersion) ? Short(VersionOf(Exe)) : null;

        string Previous => Path.Combine(Home, "data", "temp", "previous.exe");

        public void Install()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Previous));
            // сначала рядом, потом замена: выключение компьютера не оставит половину программы
            var fresh = Exe + ".new";
            File.Copy(Self, fresh, true);
            for (var i = 0; ; i++)
                try
                {
                    if (File.Exists(Exe)) File.Replace(fresh, Exe, Previous);
                    else File.Move(fresh, Exe);
                    break;
                }
                // прежняя копия может ещё закрываться
                catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(250); }

            using (var notices = Assembly.GetExecutingAssembly().GetManifestResourceStream("licenses"))
            using (var file = File.Create(Path.Combine(Home, Licenses))) notices.CopyTo(file);
            if (!OwnsSystem) return;
            CreateShortcut();
            Register();
            Log.Write("Программа установлена в " + Home);
        }

        /// <summary>Новая версия не запустилась: возвращаем прежнюю. false: возвращать нечего.</summary>
        public bool Restore()
        {
            if (!File.Exists(Previous)) return false;
            File.Copy(Previous, Exe, true);
            if (OwnsSystem) Register();
            return true;
        }

        void Register()
        {
            using (var key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", Title);
                key.SetValue("DisplayVersion", Short(VersionOf(Exe)));
                key.SetValue("DisplayIcon", Exe);
                key.SetValue("InstallLocation", Home);
                key.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
                key.SetValue("EstimatedSize", 6000);
            }
        }

        void CreateShortcut()
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(Shortcut);
            link.TargetPath = Exe;
            link.WorkingDirectory = Home;
            link.Description = "Обход блокировок YouTube и Discord";
            link.Save();
            Marshal.FinalReleaseComObject(shell);
        }

        /// <summary>Удаляет записи и файлы. Саму папку добирает скрытая команда, когда программа закроется.</summary>
        public async Task UninstallAsync()
        {
            await SetAutostartAsync(false).ConfigureAwait(false);
            await Conflicts.UnloadOwnDriverAsync(Home).ConfigureAwait(false);
            if (OwnsSystem)
            {
                if (File.Exists(Shortcut)) File.Delete(Shortcut);
                Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
            }

            Log.Close();
            // только то, что создала сама программа: чужие файлы в папке останутся
            foreach (var folder in new[] { "core", "data" }.Select(f => Path.Combine(Home, f)).Where(Directory.Exists))
                try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>Запускается последней, перед самым выходом.</summary>
        public void RemoveSelfAfterExit()
        {
            var script = "for /l %i in (1,1,30) do @(if exist \"" + Home + "\" (ping -n 2 127.0.0.1 >nul & del /f /q \"" + Exe + "\" \"" + Path.Combine(Home, Licenses) + "\" & rd /s /q \"" + Path.Combine(Home, "core") + "\" & rd /s /q \"" + Path.Combine(Home, "data") + "\" & rd \"" + Home + "\")) 2>nul";
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }

        // ---------- запуск вместе с Windows ----------

        public async Task<bool> AutostartAsync() => OwnsSystem && await Tool.RunAsync("schtasks.exe", "/query /tn " + Name).ConfigureAwait(false) == 0;

        public async Task SetAutostartAsync(bool on)
        {
            if (!OwnsSystem) return;
            if (!on)
            {
                if (await AutostartAsync().ConfigureAwait(false)) await Tool.RunAsync("schtasks.exe", "/delete /tn " + Name + " /f").ConfigureAwait(false);
                return;
            }
            var file = Path.Combine(Path.GetTempPath(), Name + "-" + Guid.NewGuid().ToString("N") + ".xml");
            File.WriteAllText(file, TaskXml(Exe, WindowsIdentity.GetCurrent().User.Value), Encoding.Unicode);
            try
            {
                if (await Tool.RunAsync("schtasks.exe", "/create /tn " + Name + " /xml \"" + file + "\" /f").ConfigureAwait(false) != 0) throw new CoreException("Планировщик не принял задание автозапуска");
            }
            finally { File.Delete(file); }
        }

        // задание планировщика с высшими правами: при входе в Windows не появляется запрос UAC
        public static string TaskXml(string exe, string user) =>
            "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
            "<RegistrationInfo><Description>Запуск Packets, Please при входе в Windows</Description></RegistrationInfo>" +
            "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId></LogonTrigger></Triggers>" +
            "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
            "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>" +
            "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--tray</Arguments></Exec></Actions></Task>";
    }
}
