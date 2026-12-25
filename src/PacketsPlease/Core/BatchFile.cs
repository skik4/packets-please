using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Стратегия Flowseal, прочитанная как текст. Сам bat-файл не запускается:
    /// из него берутся параметры winws2.exe и список загрузчиков service.bat, которые задают переменные.
    /// </summary>
    sealed class BatchFile
    {
        static readonly Regex Variable = new Regex(@"%([A-Za-z_][A-Za-z0-9_]*)%", RegexOptions.Compiled);
        static readonly Regex SetLine = new Regex("^set\\s+\"([A-Za-z_][A-Za-z0-9_]*)=(.*)\"\\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex LoaderLine = new Regex(@"^call\s+""?(?:%~dp0)?service\.bat""?\s+(load_[A-Za-z0-9_]+)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex StartLine = new Regex("^start\\s.*?winws2\\.exe\"?", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        readonly string template;
        readonly Dictionary<string, string> own;

        public IReadOnlyList<string> Loaders { get; }
        public bool NotRecommended { get; }

        BatchFile(string template, Dictionary<string, string> own, List<string> loaders, bool notRecommended)
        {
            this.template = template;
            this.own = own;
            Loaders = loaders;
            NotRecommended = notRecommended;
        }

        public static BatchFile Read(string path) => Parse(File.ReadAllText(path, Encoding.UTF8), Path.GetDirectoryName(Path.GetFullPath(path)) + "\\");

        public static BatchFile Parse(string text, string folder)
        {
            var own = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var loaders = new List<string>();
            StringBuilder command = null;
            var finished = false;

            foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;

                if (command == null)
                {
                    var set = SetLine.Match(line);
                    if (set.Success)
                    {
                        own[set.Groups[1].Value] = Substitute(set.Groups[2].Value.Replace("%~dp0", folder), own);
                        continue;
                    }

                    var loader = LoaderLine.Match(line);
                    if (loader.Success) loaders.Add(loader.Groups[1].Value);

                    var start = StartLine.Match(line);
                    if (!start.Success) continue;
                    command = new StringBuilder();
                    line = line.Substring(start.Length).Trim();
                }
                else if (finished)
                {
                    break;
                }

                // команда тянется, пока строка кончается на ^
                finished = !line.EndsWith("^", StringComparison.Ordinal);
                if (!finished) line = line.Substring(0, line.Length - 1).Trim();
                if (line.Length > 0) command.Append(command.Length > 0 ? " " : "").Append(line);
            }

            if (command == null || command.Length == 0) throw new CoreException("В файле стратегии нет запуска winws2.exe");
            if (!finished) throw new CoreException("Команда запуска в файле стратегии обрывается");
            return new BatchFile(command.ToString(), own, loaders, Regex.IsMatch(text, @"^\s*(::|rem\b).*NOT\s+RECOMMENDED", RegexOptions.IgnoreCase | RegexOptions.Multiline));
        }

        /// <summary>Переменные, которых нет в самом файле: их должен задать service.bat.</summary>
        public IEnumerable<string> Needs
        {
            get
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match m in Variable.Matches(template))
                    if (!own.ContainsKey(m.Groups[1].Value) && seen.Add(m.Groups[1].Value)) yield return m.Groups[1].Value;
            }
        }

        /// <summary>Готовые параметры для winws2.exe. Незаданная переменная, как и в cmd, превращается в пустоту.</summary>
        public string Arguments(IReadOnlyDictionary<string, string> variables)
        {
            var all = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in variables) all[pair.Key] = pair.Value;
            foreach (var pair in own) all[pair.Key] = pair.Value;
            return Unescape(Substitute(template, all));
        }

        static string Substitute(string text, Dictionary<string, string> values) =>
            Variable.Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var value) ? value : "");

        // ^ вне кавычек экранирует следующий знак, %% означает один процент
        static string Unescape(string text)
        {
            var result = new StringBuilder(text.Length);
            var quoted = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '"') quoted = !quoted;
                if (c == '^' && !quoted && i + 1 < text.Length) { result.Append(text[++i]); continue; }
                if (c == '%' && i + 1 < text.Length && text[i + 1] == '%') i++;
                result.Append(c);
            }
            return result.ToString();
        }
    }

    class CoreException : Exception
    {
        public CoreException(string message, Exception inner = null) : base(message, inner) { }
    }
}
