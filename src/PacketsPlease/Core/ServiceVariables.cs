using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Asks service.bat to compute the variables of a strategy and reads the answer.
    /// The rules stay in the core this way: if Flowseal changes them, the program needs no edits.
    /// </summary>
    static class ServiceVariables
    {
        static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

        public static async Task<IReadOnlyDictionary<string, string>> LoadAsync(string folder, IEnumerable<string> loaders, CancellationToken cancel)
        {
            var calls = loaders.Distinct(StringComparer.OrdinalIgnoreCase).Select(l => "call \".\\service.bat\" " + l + " >nul 2>nul").ToList();
            // ".\" is needed: Windows may be set not to look for programs in the current folder
            if (calls.Count == 0) return new Dictionary<string, string>();

            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /s /c \"" + string.Join(" & ", calls) + " & set\"")
            {
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.GetEncoding(437)
            };
            start.EnvironmentVariables["NO_UPDATE_CHECK"] = "1";

            using (var process = Process.Start(start))
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                process.StandardInput.Close();
                limit.CancelAfter(Limit);
                string output;
                using (limit.Token.Register(() => Kill(process)))
                    output = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                if (limit.IsCancellationRequested) throw new CoreException("service.bat не ответил вовремя");

                var result = Parse(output);
                if (result.Count == 0) throw new CoreException("service.bat не вернул настройки");
                return result;
            }
        }

        public static Dictionary<string, string> Parse(string output)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in output.Split('\n'))
            {
                var at = line.IndexOf('=');
                if (at > 0) result[line.Substring(0, at)] = line.Substring(at + 1).TrimEnd('\r');
            }
            return result;
        }

        static void Kill(Process process)
        {
            try { process.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
        }
    }
}
