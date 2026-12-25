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
    /// Installation without a wizard: the program copies itself to Program Files, makes a Start menu shortcut
    /// and an entry in the list of programs. Removal deletes everything that was created.
    /// </summary>
    sealed class Installer
    {
        /// <summary>The name for files, folders, the registry and the scheduler: no comma, no space.</summary>
        public const string Name = "PacketsPlease";
        /// <summary>The name that people see.</summary>
        public const string Title = "Packets, Please";
        const string Licenses = "LICENSES.txt";
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Name;

        public static readonly Installer Default = new Installer(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name));

        public string Home { get; }
        public string Exe => Path.Combine(Home, Name + ".exe");
        static string Shortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Title + ".lnk");

        public Installer(string home) => Home = home;

        /// <summary>Only the installed copy has a shortcut, an entry in the list of apps and autostart. A copy started from another folder does not touch them.</summary>
        public bool OwnsSystem => string.Equals(Path.GetFullPath(Home), Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Name)), StringComparison.OrdinalIgnoreCase);

        public static string Self => Assembly.GetExecutingAssembly().Location;
        public bool IsInstalledCopy => string.Equals(Path.GetFullPath(Self), Path.GetFullPath(Exe), StringComparison.OrdinalIgnoreCase);

        public static string VersionOf(string exe) => File.Exists(exe) ? FileVersionInfo.GetVersionInfo(exe).FileVersion : null;
        /// <summary>The version of this program without the last zero: 0.1.0.</summary>
        public static readonly string OwnVersion = Short(VersionOf(Self));
        static string Short(string version) => Updater.Parse(version)?.ToString(3) ?? version;

        /// <summary>Exactly this file is installed. The same version is not enough: builds with one number can differ.</summary>
        public bool HasSameFile => File.Exists(Exe) && Updater.Sha256(Exe) == Updater.Sha256(Self);
        /// <summary>The installed version if it is newer than this one, otherwise null.</summary>
        public string NewerInstalled => AppUpdater.IsNewer(VersionOf(Exe), OwnVersion) ? Short(VersionOf(Exe)) : null;

        string Previous => Path.Combine(Home, "data", "temp", "previous.exe");

        public void Install()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Previous));
            // write next to it first, then swap: a power cut will not leave half a program
            var fresh = Exe + ".new";
            File.Copy(Self, fresh, true);
            for (var i = 0; ; i++)
                try
                {
                    if (File.Exists(Exe)) File.Replace(fresh, Exe, Previous);
                    else File.Move(fresh, Exe);
                    break;
                }
                // the previous copy may still be closing
                catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(250); }

            using (var notices = Assembly.GetExecutingAssembly().GetManifestResourceStream("licenses"))
            using (var file = File.Create(Path.Combine(Home, Licenses))) notices.CopyTo(file);
            if (!OwnsSystem) return;
            CreateShortcut();
            Register();
            Log.Write("Программа установлена в " + Home);
        }

        /// <summary>The new version did not start: bring the previous one back. false: there is nothing to bring back.</summary>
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

        /// <summary>Removes entries and files. The folder itself is cleaned up by a hidden command after the program closes.</summary>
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
            // only what the program itself created: other files in the folder stay
            foreach (var folder in new[] { "core", "data" }.Select(f => Path.Combine(Home, f)).Where(Directory.Exists))
                try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>Called last, right before exit.</summary>
        public void RemoveSelfAfterExit()
        {
            var script = "for /l %i in (1,1,30) do @(if exist \"" + Home + "\" (ping -n 2 127.0.0.1 >nul & del /f /q \"" + Exe + "\" \"" + Path.Combine(Home, Licenses) + "\" & rd /s /q \"" + Path.Combine(Home, "core") + "\" & rd /s /q \"" + Path.Combine(Home, "data") + "\" & rd \"" + Home + "\")) 2>nul";
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + script + "\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }

        // ---------- starting with Windows ----------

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

        // a scheduled task with highest privileges: no UAC prompt at sign-in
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
