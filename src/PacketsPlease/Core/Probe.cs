using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PacketsPlease.Core
{
    /// <summary>Чем кончилась попытка открыть адрес.</summary>
    enum Reach { Open, NoAddress, NoConnection, Broken, Stalled }

    sealed class SiteReport
    {
        public Reach YouTube = Reach.NoConnection, Discord = Reach.NoConnection;
        public bool YouTubeOpen => YouTube == Reach.Open;
        public bool DiscordOpen => Discord == Reach.Open;
        public bool All => YouTubeOpen && DiscordOpen;
        public bool None => !YouTubeOpen && !DiscordOpen;
        /// <summary>Сколько адресов из всех ответило: отличает «почти работает» от «не работает».</summary>
        public int Addresses;
        public int Sites => (YouTubeOpen ? 1 : 0) + (DiscordOpen ? 1 : 0);
        public int Score => Sites * 100 + Addresses;
        /// <summary>Какие адреса не ответили: для журнала.</summary>
        public string Failed = "";
        public override string ToString() => "YouTube: " + YouTube + ", Discord: " + Discord + (Failed == "" ? "" : " (" + Failed + ")");
    }

    interface IProbe
    {
        /// <param name="deep">Не только открыть, но и скачать часть страницы: блокировка бывает и после первых килобайт.</param>
        Task<SiteReport> CheckAsync(bool deep, CancellationToken cancel);
        Task<bool> InternetAsync(CancellationToken cancel);
    }

    sealed class Target
    {
        public readonly string Host, Path;
        public readonly int Bytes;
        public Target(string host, string path = "/", int bytes = 0) { Host = host; Path = path; Bytes = bytes; }
    }

    /// <summary>
    /// Открывает YouTube и Discord так же, как браузер: TCP, TLS с проверкой сертификата, HTTP.
    /// Голос Discord и настоящую скорость видео так не проверить, для этого есть кнопка «Попробовать другую».
    /// </summary>
    sealed class Probe : IProbe
    {
        const int Port = 443;
        // столько данных с запасом перекрывает блокировку «после 16–20 КБ»
        const int Enough = 96 * 1024;

        public static readonly Target[] YouTube = { new Target("www.youtube.com", "/", Enough), new Target("i.ytimg.com", "/generate_204"), new Target("redirector.googlevideo.com", "/report_mapping") };
        public static readonly Target[] Discord = { new Target("discord.com", "/", Enough), new Target("gateway.discord.gg"), new Target("cdn.discordapp.com") };

        /// <summary>Подробности неудач для реальных проверок.</summary>
        internal static Action<string> Trace;
        /// <summary>Реальные проверки готовят здесь сокет до соединения.</summary>
        internal static Action<Socket> Prepare;

        public TimeSpan Quick = TimeSpan.FromSeconds(3.5), Deep = TimeSpan.FromSeconds(8);

        public async Task<SiteReport> CheckAsync(bool deep, CancellationToken cancel)
        {
            var youtube = SiteAsync(YouTube, deep, cancel);
            var discord = SiteAsync(Discord, deep, cancel);
            await Task.WhenAll(youtube, discord).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            var all = YouTube.Concat(Discord).Zip(youtube.Result.Concat(discord.Result), (t, r) => new { t.Host, Reach = r }).ToList();
            return new SiteReport { YouTube = youtube.Result.Max(), Discord = discord.Result.Max(), Addresses = all.Count(a => a.Reach == Reach.Open), Failed = string.Join(", ", all.Where(a => a.Reach != Reach.Open).Select(a => a.Host + " " + a.Reach)) };
        }

        // сайт открыт, только если ответили все его адреса
        Task<Reach[]> SiteAsync(Target[] targets, bool deep, CancellationToken cancel) =>
            Task.WhenAll(targets.Select(t => TargetAsync(t, deep ? t.Bytes : 0, deep ? Deep : Quick, cancel)));

        public async Task<bool> InternetAsync(CancellationToken cancel)
        {
            // сайты, которые не блокируют; хватит одного ответа
            var tries = new[] { "www.microsoft.com", "www.gstatic.com", "ya.ru" }.Select(h => TargetAsync(new Target(h), 0, Quick, cancel)).ToList();
            while (tries.Count > 0)
            {
                var done = await Task.WhenAny(tries).ConfigureAwait(false);
                if (done.Result == Reach.Open) return true;
                tries.Remove(done);
            }
            return false;
        }

        /// <summary>
        /// Оборванное соединение повторяется один раз, как это делает браузер. Без этого нельзя: режим YouTube
        /// в ядре Flowseal сам сбрасывает первое соединение с каждым адресом googlevideo.com и рассчитывает на повтор.
        /// </summary>
        public static async Task<Reach> TargetAsync(Target target, int bytes, TimeSpan limit, CancellationToken cancel, IPAddress address = null, int port = Port, RemoteCertificateValidationCallback trust = null)
        {
            var stage = Reach.NoAddress;
            using (var clock = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                clock.CancelAfter(limit);
                for (var attempt = 1; ; attempt++)
                {
                    Socket socket = null;
                    try
                    {
                        if (address == null)
                        {
                            var lookup = Dns.GetHostAddressesAsync(target.Host);
                            if (await Task.WhenAny(lookup, Task.Delay(Timeout.Infinite, clock.Token)).ConfigureAwait(false) != lookup) return stage;
                            var all = await lookup.ConfigureAwait(false);
                            address = all.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? all.FirstOrDefault();
                            if (address == null || IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any)) return stage;
                        }

                        stage = Reach.NoConnection;
                        socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                        Prepare?.Invoke(socket);
                        using (clock.Token.Register(socket.Close))
                        {
                            await Task.Factory.FromAsync(socket.BeginConnect, socket.EndConnect, new IPEndPoint(address, port), null).ConfigureAwait(false);
                            stage = Reach.Broken;
                            using (var secure = new SslStream(new NetworkStream(socket, false), false, trust))
                            {
                                await secure.AuthenticateAsClientAsync(target.Host, null, SslProtocols.None, false).ConfigureAwait(false);
                                var request = Encoding.ASCII.GetBytes("GET " + target.Path + " HTTP/1.1\r\nHost: " + target.Host + "\r\nUser-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64)\r\nAccept: */*\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n");
                                await secure.WriteAsync(request, 0, request.Length, clock.Token).ConfigureAwait(false);

                                var buffer = new byte[16384];
                                var total = 0;
                                var whole = false;
                                while (true)
                                {
                                    var read = await secure.ReadAsync(buffer, 0, buffer.Length, clock.Token).ConfigureAwait(false);
                                    if (total == 0 && (read < 5 || Encoding.ASCII.GetString(buffer, 0, 5) != "HTTP/")) return Reach.Broken;
                                    if (total == 0) whole = Encoding.ASCII.GetString(buffer, 0, Math.Min(read, 13)).EndsWith(" 200 ", StringComparison.Ordinal);
                                    total += read;
                                    stage = Reach.Stalled;
                                    if (total >= bytes) return Reach.Open;
                                    // перенаправление может быть коротким, а обычную страницу так обрывает только блокировка
                                    if (read == 0) return whole ? Reach.Stalled : Reach.Open;
                                }
                            }
                        }
                    }
                    catch (Exception e) when (e is SocketException || e is IOException || e is AuthenticationException || e is ObjectDisposedException || e is OperationCanceledException || e is InvalidOperationException || e is NullReferenceException)
                    {
                        cancel.ThrowIfCancellationRequested();
                        Trace?.Invoke(target.Host + " " + address + ": " + stage + ", " + e.GetType().Name + ", " + (e.InnerException ?? e).Message);
                        if (stage != Reach.Broken || attempt == 2 || !(e is IOException) || clock.IsCancellationRequested) return stage;
                    }
                    finally
                    {
                        socket?.Dispose();
                    }
                }
            }
        }
    }
}
