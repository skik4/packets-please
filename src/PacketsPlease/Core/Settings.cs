using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace PacketsPlease.Core
{
    /// <summary>Settings in data\settings.json.</summary>
    sealed class Settings
    {
        const int KnownPerNetwork = 5, NetworksKept = 40;

        public string CoreVersion { get; set; }
        public string PreviousCore { get; set; }
        public string Strategy { get; set; }
        public bool AutoFix { get; set; } = true;
        /// <summary>The close button hides the window to the tray. Otherwise it turns the bypass off and exits.</summary>
        public bool CloseToTray { get; set; } = true;
        public bool WasOn { get; set; }
        public DateTime? CoreChecked { get; set; }
        /// <summary>Network → strategies that worked in it, the latest successful one first.</summary>
        public Dictionary<string, List<string>> Networks { get; set; } = new Dictionary<string, List<string>>();

        string file;

        public static Settings Load(string file)
        {
            Settings settings = null;
            try
            {
                if (File.Exists(file)) settings = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is IOException)
            {
                Log.Write("Настройки повреждены, начинаем с чистых: " + e.Message);
                try { File.Copy(file, file + ".bad", true); } catch (IOException) { }
            }
            settings = settings ?? new Settings();
            settings.Networks = settings.Networks ?? new Dictionary<string, List<string>>();
            // the file keeps UTC time
            settings.CoreChecked = settings.CoreChecked?.ToLocalTime();
            settings.file = file;
            return settings;
        }

        public void Save()
        {
            lock (this)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                // write next to it first, then swap: a power cut will not leave half a file
                File.WriteAllText(file + ".new", new JavaScriptSerializer().Serialize(this), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(file + ".new", file, null);
                else File.Move(file + ".new", file);
            }
        }

        public IReadOnlyList<string> Known(string network)
        {
            lock (this) return Networks.TryGetValue(network, out var list) ? list.ToList() : new List<string>();
        }

        public void Remember(string network, string strategy)
        {
            lock (this)
            {
                if (!Networks.TryGetValue(network, out var list)) Networks[network] = list = new List<string>();
                list.RemoveAll(s => s == strategy);
                list.Insert(0, strategy);
                if (list.Count > KnownPerNetwork) list.RemoveRange(KnownPerNetwork, list.Count - KnownPerNetwork);
                foreach (var extra in Networks.Keys.Where(k => k != network).Take(Math.Max(0, Networks.Count - NetworksKept)).ToList()) Networks.Remove(extra);
            }
        }

        public void Forget(string network, string strategy)
        {
            lock (this) if (Networks.TryGetValue(network, out var list)) list.RemoveAll(s => s == strategy);
        }
    }
}
