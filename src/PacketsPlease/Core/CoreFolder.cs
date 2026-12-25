using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    sealed class Strategy
    {
        public string Name { get; }
        public string File { get; }
        public bool NotRecommended { get; }

        public Strategy(string name, string file, bool notRecommended)
        {
            Name = name;
            File = file;
            NotRecommended = notRecommended;
        }

        public override string ToString() => Name;
    }

    enum GameFilter { Off, All, Tcp, Udp }

    /// <summary>A folder with an unpacked Flowseal build: strategies, variables, lists and switches.</summary>
    sealed class CoreFolder
    {
        const string Placeholder = "domain.example.abc";
        static readonly string[] UserFiles = { @"lists\list-general-user.txt", @"lists\list-exclude-user.txt", @"lists\ipset-exclude-user.txt", @"utils\game_filter.enabled", @"utils\youtube_ws.enabled" };

        IReadOnlyList<Strategy> strategies;

        public string Path { get; }
        public CoreFolder(string path) => Path = System.IO.Path.GetFullPath(path);

        public string Bin => At("bin");
        public string Winws => At(@"bin\winws2.exe");
        string At(string relative) => System.IO.Path.Combine(Path, relative);

        /// <summary>The number from service.bat: it is more reliable than the folder name.</summary>
        public string Version
        {
            get
            {
                var service = At("service.bat");
                if (!File.Exists(service)) return null;
                var match = Regex.Match(File.ReadAllText(service), "LOCAL_VERSION=([0-9A-Za-z.\\-]+)");
                return match.Success ? match.Groups[1].Value : null;
            }
        }

        /// <summary>Checks that this program understands the build. Otherwise explains what is missing.</summary>
        public void Validate()
        {
            foreach (var file in new[] { "service.bat", @"bin\winws2.exe", @"bin\WinDivert.dll", @"bin\WinDivert64.sys" })
                if (!File.Exists(At(file))) throw new CoreException("В ядре нет файла " + file);
            if (Strategies.Count == 0) throw new CoreException("В ядре нет ни одной стратегии");
        }

        public IReadOnlyList<Strategy> Strategies => strategies ?? (strategies = ReadStrategies());

        List<Strategy> ReadStrategies()
        {
            var found = new List<Strategy>();
            foreach (var file in Directory.GetFiles(Path, "*.bat"))
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(file);
                if (name.StartsWith("service", StringComparison.OrdinalIgnoreCase)) continue;
                try { found.Add(new Strategy(ShortName(name), file, BatchFile.Read(file).NotRecommended)); }
                catch (CoreException e) { Log.Write("Стратегия «" + name + "» пропущена: " + e.Message); }
            }
            return found.OrderBy(s => SortKey(s.Name), StringComparer.Ordinal).ToList();
        }

        /// <summary>general (ALT11) → ALT11, general → general.</summary>
        public static string ShortName(string file)
        {
            var match = Regex.Match(file, @"^general\s*\((.+)\)$", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.Trim() : file;
        }

        // general first, then ALT, ALT2 … ALT10: numbers are compared as numbers
        static string SortKey(string name) => (name == "general" ? "0" : "1") + Regex.Replace(name.ToUpperInvariant(), @"\d+", m => m.Value.PadLeft(6, '0'));

        public Strategy Find(string name) => Strategies.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Builds the winws2.exe arguments for a strategy. The values of the variables are computed by service.bat itself.</summary>
        public async Task<string> ArgumentsAsync(Strategy strategy, CancellationToken cancel)
        {
            var batch = BatchFile.Read(strategy.File);
            var variables = await ServiceVariables.LoadAsync(Path, batch.Loaders, cancel).ConfigureAwait(false);
            // one variable may be empty, but not all at once: that means service.bat did not work
            if (batch.Needs.Any() && !batch.Needs.Any(variables.ContainsKey)) throw new CoreException("service.bat не задал настройки стратегии");
            return batch.Arguments(variables);
        }

        // ---------- switches ----------

        string GameFile => At(@"utils\game_filter.enabled");
        string YoutubeFile => At(@"utils\youtube_ws.enabled");

        public GameFilter Game
        {
            get
            {
                if (!File.Exists(GameFile)) return GameFilter.Off;
                foreach (var line in File.ReadAllLines(GameFile))
                {
                    var parts = line.Trim().Split(new[] { '=' }, 2);
                    var value = parts[0].Trim().ToLowerInvariant();
                    if (value == "mode" && parts.Length == 2) value = parts[1].Trim().ToLowerInvariant();
                    else if (parts.Length == 2 && parts[1].Trim().Length > 0) continue;
                    if (value == "all") return GameFilter.All;
                    if (value == "tcp") return GameFilter.Tcp;
                    if (value == "udp") return GameFilter.Udp;
                }
                return GameFilter.Off;
            }
            set
            {
                // port ranges stay as they are if they were set in service.bat
                var ranges = File.Exists(GameFile) ? File.ReadAllLines(GameFile).Where(l => Regex.IsMatch(l, @"^\s*(tcp|udp)\s*=\s*\d", RegexOptions.IgnoreCase)).ToList() : new List<string>();
                var mode = value == GameFilter.Off ? "disabled" : value.ToString().ToLowerInvariant();
                Write(GameFile, new[] { "mode=" + mode }.Concat(ranges));
            }
        }

        /// <summary>The game filter works only for the addresses in this list, and the build comes with a placeholder instead of them.</summary>
        public bool GameListEmpty
        {
            get
            {
                var file = At(@"lists\ipset-all.txt");
                return File.Exists(file) && File.ReadLines(file).Take(2).Any(l => l.Trim() == "203.0.113.113/32");
            }
        }

        /// <summary>YouTube modes come from service.bat, so new ones appear by themselves after a core update.</summary>
        public IReadOnlyList<string> YoutubeModes
        {
            get
            {
                var service = At("service.bat");
                if (!File.Exists(service)) return new string[0];
                return Regex.Matches(File.ReadAllText(service), @"^\s*call :youtube_ws_mode ([a-z][a-z0-9-]*)", RegexOptions.Multiline | RegexOptions.IgnoreCase)
                    .Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(m => m == "disabled" ? 1 : 0).ToList();
            }
        }

        public string YoutubeMode
        {
            get
            {
                if (!File.Exists(YoutubeFile)) return "ws-disorder";
                var match = Regex.Match(File.ReadAllText(YoutubeFile), @"^\s*mode=([a-z][a-z0-9-]*)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                return match.Success ? match.Groups[1].Value.ToLowerInvariant() : "disabled";
            }
            set => Write(YoutubeFile, new[] { "mode=" + value });
        }

        // ---------- own domains ----------

        string DomainsFile => At(@"lists\list-general-user.txt");

        public string[] Domains
        {
            get => !File.Exists(DomainsFile) ? new string[0] : File.ReadAllLines(DomainsFile).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#' && l != Placeholder).ToArray();
            // winws2 would read an empty list as "all sites", so the placeholder stays
            set => Write(DomainsFile, new[] { "# Never leave this file empty" }.Concat(value.Length > 0 ? value : new[] { Placeholder }));
        }

        /// <summary>Turns a line typed by the user into a domain: a full address, capital letters and Cyrillic are fine.</summary>
        public static string NormalizeDomain(string text)
        {
            var value = (text ?? "").Trim().ToLowerInvariant();
            value = Regex.Replace(value, @"^[a-z][a-z0-9+.\-]*://", "");
            value = Regex.Replace(value, @"[/?#].*$", "");
            value = Regex.Replace(value, @"^[^@]*@", "");
            value = Regex.Replace(value, @":\d+$", "");
            var exact = value.StartsWith("^", StringComparison.Ordinal);
            value = value.TrimStart('^', '*', '.').TrimEnd('.');
            if (value.Length == 0 || value.IndexOf('.') < 0) return null;
            try { value = new IdnMapping().GetAscii(value); } catch (ArgumentException) { return null; }
            return Regex.IsMatch(value, @"^([a-z0-9_]([a-z0-9_\-]{0,61}[a-z0-9_])?\.)+[a-z0-9\-]{2,63}$") ? (exact ? "^" : "") + value : null;
        }

        /// <summary>Carries over everything the user has set up in the previous core version.</summary>
        public void TakeUserFilesFrom(CoreFolder old)
        {
            foreach (var file in UserFiles)
            {
                var source = old.At(file);
                if (!File.Exists(source)) continue;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(At(file)));
                File.Copy(source, At(file), true);
            }
        }

        static void Write(string file, IEnumerable<string> lines)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            File.WriteAllText(file, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
        }
    }
}
