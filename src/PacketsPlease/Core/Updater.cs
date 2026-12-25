using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PacketsPlease.Core
{
    sealed class Release
    {
        public string Version, Url, Sha256;
        public long Size;
    }

    /// <summary>There is nothing at this address on GitHub.</summary>
    sealed class NotThereException : CoreException { public NotThereException() : base("На GitHub пока нет готового выпуска") { } }

    /// <summary>Finds Flowseal releases on GitHub, downloads and checks them and puts each version in its own folder.</summary>
    sealed class Updater
    {
        public const string Repository = "https://github.com/Flowseal/zapret-discord-youtube";
        const string Latest = "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest";
        const long MaxSize = 200L << 20;
        public static readonly Version Oldest = new Version(2, 0, 0);

        readonly string coreRoot, temp, api;

        public Updater(string coreRoot, string temp, string api = Latest)
        {
            this.coreRoot = coreRoot;
            this.temp = temp;
            this.api = api;
        }

        /// <summary>2.0.0 → 2.0.0.0; test releases (rc, beta) have no version.</summary>
        public static Version Parse(string tag)
        {
            var match = Regex.Match(tag ?? "", @"^v?(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?$");
            if (!match.Success) return null;
            int Part(int i) => match.Groups[i].Success ? int.Parse(match.Groups[i].Value) : 0;
            return new Version(Part(1), Part(2), Part(3), Part(4));
        }

        public static bool IsNewer(string candidate, string current)
        {
            var a = Parse(candidate);
            var b = Parse(current);
            return a != null && a >= Oldest && (b == null || a > b);
        }

        public async Task<Release> LatestAsync(CancellationToken cancel)
        {
            string json;
            using (var client = new Http(cancel)) json = await client.TextAsync(api).ConfigureAwait(false);
            return ReadRelease(json);
        }

        /// <param name="must">Treat a release without the required file as an error rather than as no release.</param>
        public static Release ReadRelease(string json, string extension = ".zip", bool must = true)
        {
            var root = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("tag_name", out var tag)) throw new CoreException("GitHub ответил непонятно");
            if (root.TryGetValue("prerelease", out var pre) && pre is bool isPre && isPre || Parse((string)tag) == null) return null;
            foreach (Dictionary<string, object> asset in (IEnumerable)root["assets"])
            {
                var name = (string)asset["name"];
                if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) continue;
                var digest = asset.TryGetValue("digest", out var d) ? d as string : null;
                return new Release
                {
                    Version = ((string)tag).TrimStart('v'),
                    Url = (string)asset["browser_download_url"],
                    Size = Convert.ToInt64(asset["size"]),
                    Sha256 = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest.Substring(7) : null
                };
            }
            if (!must) return null;
            throw new CoreException("В выпуске " + tag + " нет файла " + extension);
        }

        /// <summary>Downloads a release, checks its size and checksum and unpacks it next to the previous version.</summary>
        public async Task<CoreFolder> InstallAsync(Release release, CoreFolder previous, IProgress<double> progress, CancellationToken cancel)
        {
            if (release.Size > MaxSize) throw new CoreException("Архив ядра подозрительно большой");
            Directory.CreateDirectory(temp);
            var archive = Path.Combine(temp, "core-" + release.Version + ".zip");
            try
            {
                using (var client = new Http(cancel)) await client.FileAsync(release.Url, archive, release.Size, progress).ConfigureAwait(false);
                if (release.Size > 0 && new FileInfo(archive).Length != release.Size) throw new CoreException("Архив ядра скачался не полностью");
                if (release.Sha256 != null && !string.Equals(Sha256(archive), release.Sha256, StringComparison.OrdinalIgnoreCase)) throw new CoreException("Контрольная сумма ядра не сошлась");
                return InstallArchive(archive, previous, release.Version);
            }
            finally
            {
                TryDelete(archive);
            }
        }

        /// <summary>Installs a core from an archive on disk: the same path serves a manually downloaded one.</summary>
        public CoreFolder InstallArchive(string archive, CoreFolder previous, string expected = null)
        {
            var unpacked = Path.Combine(coreRoot, "new-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                Extract(archive, unpacked);
                var folder = Root(unpacked);
                var core = new CoreFolder(folder);
                core.Validate();
                var version = core.Version ?? expected;
                if (version == null || Parse(version) == null || Parse(version) < Oldest) throw new CoreException("Нужна сборка Flowseal 2.0 или новее");
                if (expected != null && Parse(expected) != Parse(version)) throw new CoreException("В архиве другая версия: " + version);
                if (previous != null && Directory.Exists(previous.Path)) core.TakeUserFilesFrom(previous);

                var home = Path.Combine(coreRoot, version);
                if (Directory.Exists(home))
                {
                    if (previous != null && string.Equals(previous.Path, Path.GetFullPath(home), StringComparison.OrdinalIgnoreCase)) return previous;
                    Directory.Delete(home, true);
                }
                Directory.Move(folder, home);
                Log.Write("Ядро " + version + " установлено");
                return new CoreFolder(home);
            }
            catch (InvalidDataException e) { throw new CoreException("Архив ядра повреждён", e); }
            finally
            {
                if (Directory.Exists(unpacked)) Directory.Delete(unpacked, true);
            }
        }

        static void Extract(string archive, string folder)
        {
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Sum(e => e.Length) > MaxSize) throw new CoreException("Архив ядра подозрительно большой");
                foreach (var entry in zip.Entries)
                {
                    var target = Path.GetFullPath(Path.Combine(folder, entry.FullName));
                    if (!Conflicts.IsInside(target, folder)) throw new CoreException("Архив ядра пытается писать мимо своей папки");
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal)) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                }
            }
        }

        // files in the archive are either at the top or in one common folder
        static string Root(string folder)
        {
            for (var depth = 0; depth < 3 && !File.Exists(Path.Combine(folder, "service.bat")); depth++)
            {
                var inner = Directory.GetDirectories(folder);
                if (inner.Length != 1) break;
                folder = inner[0];
            }
            return folder;
        }

        /// <summary>Keeps the current version and the previous one, deletes the rest.</summary>
        public void Clean(params string[] keep)
        {
            if (!Directory.Exists(coreRoot)) return;
            foreach (var folder in Directory.GetDirectories(coreRoot))
            {
                if (keep.Contains(Path.GetFileName(folder), StringComparer.OrdinalIgnoreCase)) continue;
                try { Directory.Delete(folder, true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log.Write("Старое ядро пока занято: " + Path.GetFileName(folder)); }
            }
        }

        public static string Sha256(string file)
        {
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        internal static void TryDelete(string file)
        {
            try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>A simple download with cancellation. The system proxy is used automatically.</summary>
        internal sealed class Http : IDisposable
        {
            readonly CancellationToken cancel;
            public Http(CancellationToken cancel) => this.cancel = cancel;

            async Task<HttpWebResponse> OpenAsync(string url)
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "PacketsPlease";
                request.Accept = "*/*";
                request.AllowAutoRedirect = true;
                try
                {
                    using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    using (limit.Token.Register(request.Abort))
                    {
                        limit.CancelAfter(TimeSpan.FromSeconds(20));
                        return (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false);
                    }
                }
                catch (WebException e)
                {
                    cancel.ThrowIfCancellationRequested();
                    if ((e.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound) throw new NotThereException();
                    Log.Write("GitHub: " + e.Message);
                    throw new CoreException("GitHub не отвечает.", e);
                }
            }

            public async Task<string> TextAsync(string url)
            {
                using (var response = await OpenAsync(url).ConfigureAwait(false))
                using (var reader = new StreamReader(response.GetResponseStream()))
                using (cancel.Register(response.Close))
                    try { return await reader.ReadToEndAsync().ConfigureAwait(false); }
                    catch (Exception e) when (e is IOException || e is WebException || e is ObjectDisposedException) { cancel.ThrowIfCancellationRequested(); throw new CoreException("Связь с GitHub оборвалась", e); }
            }

            public async Task FileAsync(string url, string file, long size, IProgress<double> progress)
            {
                using (var response = await OpenAsync(url).ConfigureAwait(false))
                using (var body = response.GetResponseStream())
                using (var target = File.Create(file))
                using (var stall = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                using (stall.Token.Register(response.Close))
                {
                    var buffer = new byte[65536];
                    long total = 0;
                    try
                    {
                        while (true)
                        {
                            stall.CancelAfter(TimeSpan.FromSeconds(20));
                            var read = await body.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                            if (read == 0) break;
                            total += read;
                            if (total > MaxSize) throw new CoreException("Файл подозрительно большой");
                            target.Write(buffer, 0, read);
                            if (size > 0) progress?.Report(Math.Min(1, (double)total / size));
                        }
                    }
                    catch (Exception e) when (e is IOException || e is WebException || e is ObjectDisposedException)
                    {
                        cancel.ThrowIfCancellationRequested();
                        throw new CoreException("Загрузка оборвалась", e);
                    }
                }
            }

            public void Dispose() { }
        }
    }
}
