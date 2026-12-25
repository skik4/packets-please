using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Новые выпуски самой программы. Скачивает и проверяет exe, а на место его ставит уже он сам, запущенный с ключом --update.
    /// </summary>
    sealed class AppUpdater
    {
        /// <summary>Если переименовать репозиторий, GitHub сам переведёт со старого адреса на новый.</summary>
        public const string Repository = "skik4/packets-please";
        const string Latest = "https://api.github.com/repos/" + Repository + "/releases/latest";

        readonly string temp, api, current;

        public AppUpdater(string temp, string current = null, string api = Latest)
        {
            this.temp = temp;
            this.api = api;
            this.current = current ?? Installer.OwnVersion;
        }

        public static bool IsNewer(string candidate, string current)
        {
            Version a = Updater.Parse(candidate), b = Updater.Parse(current);
            return a != null && b != null && a > b;
        }

        /// <summary>Выпуск новее нынешнего. null: новее ничего нет.</summary>
        public async Task<Release> LatestAsync(CancellationToken cancel)
        {
            string json;
            try { using (var client = new Updater.Http(cancel)) json = await client.TextAsync(api).ConfigureAwait(false); }
            catch (NotThereException) { return null; } // выпусков ещё не было
            var release = Updater.ReadRelease(json, ".exe", false);
            return release != null && IsNewer(release.Version, current) ? release : null;
        }

        /// <summary>Скачивает exe и убеждается, что это он: размер, контрольная сумма, версия.</summary>
        public async Task<string> DownloadAsync(Release release, IProgress<double> progress, CancellationToken cancel)
        {
            var from = new Uri(release.Url);
            if (from.Scheme != Uri.UriSchemeHttps && !from.IsLoopback) throw new CoreException("Адрес выпуска не защищён");
            if (release.Sha256 == null) throw new CoreException("У выпуска нет контрольной суммы");
            Directory.CreateDirectory(temp);
            var file = Path.Combine(temp, Installer.Name + "-" + Updater.Parse(release.Version) + ".exe");
            var good = false;
            try
            {
                using (var client = new Updater.Http(cancel)) await client.FileAsync(release.Url, file, release.Size, progress).ConfigureAwait(false);
                if (new FileInfo(file).Length != release.Size) throw new CoreException("Файл скачался не полностью");
                if (!string.Equals(Updater.Sha256(file), release.Sha256, StringComparison.OrdinalIgnoreCase)) throw new CoreException("Контрольная сумма не сошлась");
                if (!Equals(Updater.Parse(Installer.VersionOf(file)), Updater.Parse(release.Version))) throw new CoreException("В выпуске лежит другая версия");
                good = true;
                return file;
            }
            finally
            {
                if (!good) Updater.TryDelete(file);
            }
        }

        /// <summary>Убирает скачанные и прежние exe, когда они больше не нужны.</summary>
        public static void Clean(string temp)
        {
            if (!Directory.Exists(temp)) return;
            foreach (var file in Directory.GetFiles(temp, "*.exe")) Updater.TryDelete(file);
        }
    }
}
