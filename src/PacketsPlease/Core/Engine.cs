using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    interface IEngine
    {
        bool Running { get; }
        Task StartAsync(CoreFolder core, Strategy strategy, CancellationToken cancel);
        Task StopAsync();
        /// <summary>winws2 завершился сам, а не по нашей просьбе.</summary>
        event Action<string> Died;
    }

    /// <summary>Запускает winws2.exe без окна и следит, чтобы он не пережил программу.</summary>
    sealed class Engine : IEngine, IDisposable
    {
        static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(1500);
        readonly KillOnCloseJob job = new KillOnCloseJob();
        readonly object gate = new object();
        Process process;
        bool timestamps;

        public event Action<string> Died;

        public bool Running
        {
            get { lock (gate) return process != null && !process.HasExited; }
        }

        public int? ProcessId
        {
            get { lock (gate) return process != null && !process.HasExited ? process.Id : (int?)null; }
        }

        public async Task StartAsync(CoreFolder core, Strategy strategy, CancellationToken cancel)
        {
            var arguments = await core.ArgumentsAsync(strategy, cancel).ConfigureAwait(false);
            await StopAsync().ConfigureAwait(false);
            await EnableTimestampsAsync().ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();

            var started = new Process
            {
                EnableRaisingEvents = true,
                StartInfo = new ProcessStartInfo(core.Winws, arguments)
                {
                    WorkingDirectory = core.Bin,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            var output = new Queue<string>();
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            DataReceivedEventHandler listen = (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;
                lock (output)
                {
                    output.Enqueue(e.Data.Trim());
                    if (output.Count > 40) output.Dequeue();
                }
                if (e.Data.IndexOf("capture is started", StringComparison.OrdinalIgnoreCase) >= 0) ready.TrySetResult(true);
            };
            started.OutputDataReceived += listen;
            started.ErrorDataReceived += listen;
            started.Exited += (s, e) => ready.TrySetResult(false);

            try { started.Start(); }
            catch (Win32Exception e) { throw new CoreException("Не удалось запустить winws2.exe: " + e.Message, e); }
            job.Add(started);
            started.BeginOutputReadLine();
            started.BeginErrorReadLine();
            lock (gate) process = started;

            await Task.WhenAny(ready.Task, Task.Delay(Settle, cancel)).ConfigureAwait(false);
            if (cancel.IsCancellationRequested)
            {
                await StopAsync().ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
            }
            if (started.HasExited)
            {
                lock (gate) if (process == started) process = null;
                started.WaitForExit(500);
                throw new CoreException("winws2.exe сразу закрылся: " + LastLine(output, started.ExitCode));
            }

            started.Exited += (s, e) => OnExited(started, output);
            if (started.HasExited) OnExited(started, output);
            Log.Write("Запущена стратегия " + strategy.Name + ", процесс " + started.Id);
        }

        void OnExited(Process which, Queue<string> output)
        {
            lock (gate)
            {
                if (process != which) return;
                process = null;
            }
            var reason = LastLine(output, which.ExitCode);
            Log.Write("winws2.exe неожиданно закрылся: " + reason);
            Died?.Invoke(reason);
        }

        static string LastLine(Queue<string> output, int code)
        {
            lock (output) return output.Count > 0 ? output.Last() : "код " + code;
        }

        public Task StopAsync()
        {
            Process old;
            lock (gate)
            {
                old = process;
                process = null;
            }
            if (old == null) return Task.CompletedTask;
            return Task.Run(() =>
            {
                try
                {
                    if (!old.HasExited) old.Kill();
                    old.WaitForExit(3000);
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception e) { Log.Write("Не удалось остановить winws2.exe: " + e.Message); }
                old.Dispose();
            });
        }

        // без меток времени TCP часть стратегий не действует; так же поступает сам service.bat
        async Task EnableTimestampsAsync()
        {
            if (timestamps) return;
            timestamps = true;
            await Tool.RunAsync("netsh.exe", "interface tcp set global timestamps=enabled").ConfigureAwait(false);
        }

        public void Dispose()
        {
            StopAsync().Wait(4000);
            job.Dispose();
        }
    }

    /// <summary>Объект-задание Windows: когда закрывается наша программа, закрывается и всё, что в нём.</summary>
    sealed class KillOnCloseJob : IDisposable
    {
        IntPtr handle;

        public KillOnCloseJob()
        {
            handle = CreateJobObject(IntPtr.Zero, null);
            var info = new ExtendedLimits { Basic = new BasicLimits { LimitFlags = 0x2000 } };
            SetInformationJobObject(handle, 9, ref info, Marshal.SizeOf(typeof(ExtendedLimits)));
        }

        public void Add(Process process)
        {
            try { AssignProcessToJobObject(handle, process.Handle); }
            catch (InvalidOperationException) { }
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) CloseHandle(handle);
            handle = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BasicLimits
        {
            public long PerProcessTime, PerJobTime;
            public uint LimitFlags;
            public UIntPtr MinWorkingSet, MaxWorkingSet;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass, SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ExtendedLimits
        {
            public BasicLimits Basic;
            public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref ExtendedLimits info, int size);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    }

    /// <summary>Скрытый запуск системных утилит: sc, netsh, schtasks.</summary>
    static class Tool
    {
        public static async Task<int> RunAsync(string file, string arguments, int limit = 15000)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, file), arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = Process.Start(start))
            {
                var text = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (await Task.WhenAny(Task.WhenAll(text, error), Task.Delay(limit)).ConfigureAwait(false) is Task<string[]> == false)
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    return -1;
                }
                process.WaitForExit(1000);
                if (process.ExitCode != 0) Log.Write(file + " " + arguments + " → " + process.ExitCode + " " + (await text.ConfigureAwait(false) + await error.ConfigureAwait(false)).Trim().Replace("\r\n", " "));
                return process.ExitCode;
            }
        }
    }
}
