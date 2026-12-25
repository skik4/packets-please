using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    /// <summary>A fake winws2: writes down what it was started with and behaves the way the arguments ask.</summary>
    static class FakeWinws
    {
        public static int Run(string[] args)
        {
            File.WriteAllLines("last-args.txt", args, Encoding.UTF8);
            File.WriteAllText("last-dir.txt", Environment.CurrentDirectory);
            var fail = args.FirstOrDefault(a => a.StartsWith("--fake-fail=", StringComparison.Ordinal));
            if (fail != null)
            {
                Console.Error.WriteLine("windivert: error opening filter: " + fail.Substring(12));
                return 7;
            }
            Console.WriteLine("windivert initialized. capture is started.");
            var die = args.FirstOrDefault(a => a.StartsWith("--fake-die=", StringComparison.Ordinal));
            Thread.Sleep(die == null ? 60000 : int.Parse(die.Substring(11)));
            if (die != null) Console.Error.WriteLine("fake crash");
            return 9;
        }
    }

    static class FakeCore
    {
        public const string Service = "@echo off\r\nset \"LOCAL_VERSION={0}\"\r\nif \"%~1\"==\"load_game_filter\" (\r\n    call :game\r\n    exit /b\r\n)\r\nif \"%~1\"==\"load_youtube_ws\" (\r\n    call :ws\r\n    exit /b\r\n)\r\necho unexpected\r\npause\r\nexit /b\r\n:game\r\nset \"GameFilterTCP=12\"\r\nset \"GameFilterUDP=12\"\r\nif exist \"%~dp0utils\\game_filter.enabled\" for /f \"usebackq delims=\" %%A in (\"%~dp0utils\\game_filter.enabled\") do if \"%%A\"==\"mode=all\" set \"GameFilterTCP=1024-65535\"\r\nexit /b\r\n:ws\r\nset \"YoutubeWSOptions=--lua-init=@\"..\\lua\\wssize.lua\"\"\r\nset \"YoutubeWSProfile=\"\r\nexit /b\r\n:youtube_ws_menu\r\ncall :youtube_ws_mode disabled\r\ncall :youtube_ws_mode ws-fake\r\ncall :youtube_ws_mode ws-disorder\r\nexit /b\r\n";

        public static string Bat(string extra = "", string remark = "") => "@echo off\r\nchcp 65001 > nul\r\n:: 65001 - UTF-8\r\n" + remark + "\r\ncd /d \"%~dp0\"\r\ncall service.bat status_zapret\r\ncall service.bat check_updates\r\ncall service.bat load_game_filter\r\ncall service.bat load_youtube_ws\r\necho:\r\n\r\nset \"BIN=%~dp0bin\\\"\r\nset \"LISTS=%~dp0lists\\\"\r\ncd /d %BIN%\r\n\r\nstart \"zapret: %~n0\" /min \"%BIN%winws2.exe\" --wf-tcp=80,443,%GameFilterTCP% --wf-udp=443,%GameFilterUDP% ^\r\n\r\n%YoutubeWSOptions% ^\r\n--filter-tcp=443 --hostlist=\"%LISTS%list-general.txt\" --payload=tls_client_hello ^\r\n%YoutubeWSProfile% " + extra + "--new ^\r\n--filter-udp=443 --out-range=\"-n^3\" --blob=a^&b\r\n";

        public static CoreFolder Make(string folder, string version = "2.0.0", params string[] names)
        {
            foreach (var sub in new[] { "bin", "lists", "lua", "utils" }) Directory.CreateDirectory(Path.Combine(folder, sub));
            File.WriteAllText(Path.Combine(folder, "service.bat"), Service.Replace("{0}", version));
            File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, Path.Combine(folder, @"bin\winws2.exe"), true);
            foreach (var file in new[] { @"bin\WinDivert.dll", @"bin\WinDivert64.sys" }) File.WriteAllText(Path.Combine(folder, file), "fake");
            File.WriteAllText(Path.Combine(folder, @"lists\list-general.txt"), "discord.com\r\n");
            foreach (var name in names.Length > 0 ? names : new[] { "general", "general (ALT)", "general (ALT2)", "general (ALT10)" })
                File.WriteAllText(Path.Combine(folder, name + ".bat"), Bat());
            return new CoreFolder(folder);
        }

        public static string Zip(string version, bool nested = true, Action<string> change = null)
        {
            var folder = Temp.Folder("zip");
            var inner = nested ? Path.Combine(folder, "content", "zapret-" + version) : Path.Combine(folder, "content");
            Directory.CreateDirectory(inner);
            Make(inner, version);
            change?.Invoke(inner);
            var file = Path.Combine(folder, "core.zip");
            ZipFile.CreateFromDirectory(Path.Combine(folder, "content"), file);
            return file;
        }
    }

    sealed class FakeEngine : IEngine
    {
        public readonly List<string> Started = new List<string>();
        public string Now;
        public int Stops;
        public Func<string, Exception> Fails = n => null;
        public TimeSpan Delay = TimeSpan.Zero;
        public CoreFolder LastCore;
        public event Action<string> Died;
        public bool Running => Now != null;

        public async Task StartAsync(CoreFolder core, Strategy strategy, CancellationToken cancel)
        {
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, cancel).ConfigureAwait(false);
            Now = null;
            lock (Started) Started.Add(strategy.Name);
            LastCore = core;
            var error = Fails(strategy.Name);
            if (error != null) throw error;
            Now = strategy.Name;
        }

        public Task StopAsync() { Now = null; Stops++; return Task.CompletedTask; }
        public void Crash() { Now = null; Died?.Invoke("crashed"); }
    }

    /// <summary>Sites open depending on which strategy is running now.</summary>
    sealed class FakeProbe : IProbe
    {
        public const string Both = "yd";
        readonly FakeEngine engine;
        public readonly Dictionary<string, string> Works = new Dictionary<string, string>();
        public string Bare = "";
        public bool Internet = true;
        public int Checks;
        public TimeSpan Delay = TimeSpan.Zero;
        /// <summary>If set, the check with this number decides by itself.</summary>
        public Func<int, string> Script;

        public FakeProbe(FakeEngine engine) => this.engine = engine;

        public readonly List<Look> Looks = new List<Look>();

        public async Task<SiteReport> CheckAsync(Look look, CancellationToken cancel)
        {
            var deep = look != Look.Quick;
            lock (Looks) Looks.Add(look);
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            var number = Interlocked.Increment(ref Checks);
            var open = !Internet ? "" : Script?.Invoke(number) ?? (engine.Now == null ? Bare : Works.TryGetValue(engine.Now, out var w) ? w : Bare);
            // "Y": the quick check is happy, but the download is cut off
            var y = open.Contains("y") || !deep && open.Contains("Y");
            var d = open.Contains("d") || !deep && open.Contains("D");
            return new SiteReport { YouTube = y ? Reach.Open : Reach.Broken, Discord = d ? Reach.Open : Reach.Broken, Addresses = (y ? 3 : 0) + (d ? 3 : 0) };
        }

        public Task<bool> InternetAsync(CancellationToken cancel) => Task.FromResult(Internet);
    }
}
