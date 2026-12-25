using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PacketsPlease.Core
{
    /// <summary>Other bypass tools and the WinDivert driver. Nothing that is not ours is stopped without the user's consent.</summary>
    static class Conflicts
    {
        static readonly string[] ProcessNames = { "winws", "winws2", "goodbyedpi" };
        static readonly string[] ServiceNames = { "zapret", "GoodbyeDPI", "discordfix_zapret", "winws1", "winws2" };

        public sealed class Found
        {
            public readonly List<Process> Processes = new List<Process>();
            public readonly List<string> Services = new List<string>();
            public string Path;
            public bool Any => Processes.Count > 0 || Services.Count > 0;
        }

        public static Found Look(int? ours)
        {
            var found = new Found();
            foreach (var process in ProcessNames.SelectMany(Process.GetProcessesByName))
            {
                if (process.Id == ours) continue;
                found.Processes.Add(process);
                found.Path = found.Path ?? PathOf(process);
            }
            foreach (var name in ServiceNames)
                try
                {
                    using (var service = new ServiceController(name))
                        if (service.Status != ServiceControllerStatus.Stopped) found.Services.Add(service.ServiceName);
                }
                catch (InvalidOperationException) { }
            return found;
        }

        /// <summary>Called only after the user agrees.</summary>
        public static async Task StopAsync(Found found)
        {
            foreach (var service in found.Services)
            {
                await Tool.RunAsync("sc.exe", "stop \"" + service + "\"").ConfigureAwait(false);
                await Tool.RunAsync("sc.exe", "delete \"" + service + "\"").ConfigureAwait(false);
                Log.Write("Удалена служба другого обхода: " + service);
            }
            foreach (var process in found.Processes)
                try
                {
                    process.Kill();
                    process.WaitForExit(3000);
                    Log.Write("Остановлен другой обход: " + process.ProcessName);
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception e) { Log.Write("Не удалось остановить " + process.ProcessName + ": " + e.Message); }
        }

        /// <summary>Where the currently loaded driver file is, or null.</summary>
        public static string DriverPath()
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\WinDivert"))
            {
                var path = key?.GetValue("ImagePath") as string;
                return path == null ? null : path.Replace(@"\??\", "");
            }
        }

        /// <summary>Unloads WinDivert if it was loaded from our folder and nobody else needs it.</summary>
        public static async Task<bool> UnloadOwnDriverAsync(string root)
        {
            var driver = DriverPath();
            if (driver == null || !IsInside(driver, root)) return false;
            if (ProcessNames.SelectMany(Process.GetProcessesByName).Any()) return false;
            await Tool.RunAsync("sc.exe", "stop WinDivert").ConfigureAwait(false);
            if (!await GoneAsync().ConfigureAwait(false)) await Tool.RunAsync("sc.exe", "delete WinDivert").ConfigureAwait(false);
            var gone = await GoneAsync().ConfigureAwait(false);
            Log.Write(gone ? "Драйвер WinDivert выгружен" : "Драйвер WinDivert не выгрузился");
            return gone;
        }

        // Windows removes the entry a moment after the driver stops
        static async Task<bool> GoneAsync()
        {
            for (var i = 0; i < 20 && DriverPath() != null; i++) await Task.Delay(100).ConfigureAwait(false);
            return DriverPath() == null;
        }

        public static bool IsInside(string file, string folder)
        {
            var root = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
            return Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        static string PathOf(Process process)
        {
            var handle = OpenProcess(0x1000, false, process.Id);
            if (handle == IntPtr.Zero) return null;
            var text = new StringBuilder(1024);
            var size = text.Capacity;
            var ok = QueryFullProcessImageName(handle, 0, text, ref size);
            CloseHandle(handle);
            return ok ? text.ToString() : null;
        }

        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder text, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }
}
