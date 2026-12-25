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

    /// <summary>Папка с распакованной сборкой Flowseal: стратегии, переменные, списки и переключатели.</summary>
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

        /// <summary>Номер из service.bat: он точнее имени папки.</summary>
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

        /// <summary>Проверяет, что сборку понимает эта программа. Иначе объясняет, чего не хватает.</summary>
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

        // general первой, дальше ALT, ALT2 … ALT10: числа сравниваются как числа
        static string SortKey(string name) => (name == "general" ? "0" : "1") + Regex.Replace(name.ToUpperInvariant(), @"\d+", m => m.Value.PadLeft(6, '0'));

        public Strategy Find(string name) => Strategies.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Собирает параметры winws2.exe для стратегии. Значения переменных считает сам service.bat.</summary>
        public async Task<string> ArgumentsAsync(Strategy strategy, CancellationToken cancel)
        {
            var batch = BatchFile.Read(strategy.File);
            var variables = await ServiceVariables.LoadAsync(Path, batch.Loaders, cancel).ConfigureAwait(false);
            // пустой может быть одна переменная, но не все сразу: тогда service.bat просто не отработал
            if (batch.Needs.Any() && !batch.Needs.Any(variables.ContainsKey)) throw new CoreException("service.bat не задал настройки стратегии");
            return batch.Arguments(variables);
        }

        // ---------- переключатели ----------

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
                // диапазоны портов, если их задавали в service.bat, остаются как были
                var ranges = File.Exists(GameFile) ? File.ReadAllLines(GameFile).Where(l => Regex.IsMatch(l, @"^\s*(tcp|udp)\s*=\s*\d", RegexOptions.IgnoreCase)).ToList() : new List<string>();
                var mode = value == GameFilter.Off ? "disabled" : value.ToString().ToLowerInvariant();
                Write(GameFile, new[] { "mode=" + mode }.Concat(ranges));
            }
        }

        /// <summary>Режимы YouTube берутся из service.bat, поэтому новые появятся сами после обновления ядра.</summary>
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

        // ---------- свои домены ----------

        string DomainsFile => At(@"lists\list-general-user.txt");

        public string[] Domains
        {
            get => !File.Exists(DomainsFile) ? new string[0] : File.ReadAllLines(DomainsFile).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#' && l != Placeholder).ToArray();
            // пустой список winws2 понял бы как «все сайты», поэтому заглушка остаётся
            set => Write(DomainsFile, new[] { "# Never leave this file empty" }.Concat(value.Length > 0 ? value : new[] { Placeholder }));
        }

        /// <summary>Приводит строку пользователя к домену: адрес целиком, заглавные буквы и кириллица допустимы.</summary>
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

        /// <summary>Переносит всё, что настроил пользователь, из прежней версии ядра.</summary>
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
