using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// <summary>How an attempt to open an address ended.</summary>
    enum Reach { Open, NoAddress, NoConnection, Broken, Stalled }

    sealed class SiteReport
    {
        public Reach YouTube = Reach.NoConnection, Discord = Reach.NoConnection;
        public bool YouTubeOpen => YouTube == Reach.Open;
        public bool DiscordOpen => Discord == Reach.Open;
        public bool All => YouTubeOpen && DiscordOpen;
        public bool None => !YouTubeOpen && !DiscordOpen;
        /// <summary>How many of all the addresses answered: tells "almost works" from "does not work".</summary>
        public int Addresses;
        public int Sites => (YouTubeOpen ? 1 : 0) + (DiscordOpen ? 1 : 0);
        public int Score => Sites * 100 + Addresses;
        /// <summary>Which addresses did not answer: for the log.</summary>
        public string Failed = "";
        /// <summary>What was tried for the addresses that did not open at once: for the log.</summary>
        public string Details = "";
        public override string ToString() => "YouTube: " + YouTube + ", Discord: " + Discord + (Failed == "" ? "" : " (" + Failed + ")") + (Details == "" ? "" : "; подробно: " + Details);
    }

    /// <summary>How hard to try.</summary>
    enum Look
    {
        /// <summary>One connection per address, only open the page: drops the clearly bad strategies.</summary>
        Quick,
        /// <summary>Download a part of the page too, because blocking can start after the first kilobytes, and try other servers of a silent site. Only over TCP: this decides which strategy to choose.</summary>
        Full,
        /// <summary>The same, plus QUIC and more time: everything a browser tries before it gives up. Watches over a strategy that is already chosen: here a false alarm is worse than a slow answer.</summary>
        Patient
    }

    interface IProbe
    {
        Task<SiteReport> CheckAsync(Look look, CancellationToken cancel);
        Task<bool> InternetAsync(CancellationToken cancel);
    }

    sealed class Target
    {
        public readonly string Host, Path;
        public readonly int Bytes;
        public Target(string host, string path = "/", int bytes = 0) { Host = host; Path = path; Bytes = bytes; }
    }

    /// <summary>
    /// Opens YouTube and Discord the way a browser does: TCP, TLS with certificate validation, HTTP.
    /// Discord voice and real video speed cannot be checked this way; that is what the "Try another" button is for.
    /// </summary>
    sealed class Probe : IProbe
    {
        const int Port = 443;
        // this much data safely covers blocking that starts "after 16–20 KB"
        const int Enough = 96 * 1024;

        public static readonly Target[] YouTube = { new Target("www.youtube.com", "/", Enough), new Target("i.ytimg.com", "/generate_204"), new Target("redirector.googlevideo.com", "/report_mapping") };
        public static readonly Target[] Discord = { new Target("discord.com", "/", Enough), new Target("gateway.discord.gg"), new Target("cdn.discordapp.com") };

        /// <summary>Details of failures for the real tests.</summary>
        internal static Action<string> Trace;
        /// <summary>The real tests prepare the socket here before it connects.</summary>
        internal static Action<Socket> Prepare;

        public TimeSpan Quick = TimeSpan.FromSeconds(3.5), Deep = TimeSpan.FromSeconds(8), Long = TimeSpan.FromSeconds(10), Patience = TimeSpan.FromSeconds(2.5);

        public async Task<SiteReport> CheckAsync(Look look, CancellationToken cancel)
        {
            var notes = new List<string>();
            var youtube = SiteAsync(YouTube, look, notes, cancel);
            var discord = SiteAsync(Discord, look, notes, cancel);
            await Task.WhenAll(youtube, discord).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            var all = YouTube.Concat(Discord).Zip(youtube.Result.Concat(discord.Result), (t, r) => new { t.Host, Reach = r }).ToList();
            return new SiteReport { YouTube = youtube.Result.Max(), Discord = discord.Result.Max(), Addresses = all.Count(a => a.Reach == Reach.Open), Failed = string.Join(", ", all.Where(a => a.Reach != Reach.Open).Select(a => a.Host + " " + a.Reach)), Details = string.Join("; ", notes) };
        }

        // a site is open only if all its addresses answered
        Task<Reach[]> SiteAsync(Target[] targets, Look look, List<string> notes, CancellationToken cancel) => Task.WhenAll(targets.Select(t =>
            look == Look.Quick ? TargetAsync(t, 0, Quick, cancel) :
            InsistAsync(t, look == Look.Full ? Deep : Long, Patience, note => { lock (notes) notes.Add(note); }, cancel, look == Look.Full ? null : (Func<Target, TimeSpan, Task<bool>>)Quic.OpenAsync)));

        sealed class Lane
        {
            public string Name;
            public TimeSpan From, To;
            public Task<Reach> Work;
        }

        /// <summary>
        /// A connection that went silent is not a verdict. A site has several servers, some of them may be dead,
        /// and a dead one looks exactly like blocking: it connects and says nothing. Browsers move on to the next one and also use QUIC.
        /// While there is no answer, two more addresses join in, and QUIC if it is given; the first success is enough.
        /// A site that is fine still costs one connection.
        /// </summary>
        internal static async Task<Reach> InsistAsync(Target target, TimeSpan limit, TimeSpan patience, Action<string> note, CancellationToken cancel,
            Func<Target, TimeSpan, Task<bool>> quic, IPAddress[] addresses = null, int port = Port, RemoteCertificateValidationCallback trust = null)
        {
            const int waves = 3;
            addresses = addresses ?? await AddressesAsync(target.Host, limit, cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            if (addresses.Length == 0) { note(target.Host + ": нет адреса"); return Reach.NoAddress; }

            var clock = Stopwatch.StartNew();
            var lanes = new List<Lane>();
            string Story() => target.Host + ": " + string.Join(", ", lanes.Select(l => l.Name + " " + (l.To == default(TimeSpan) ? "молчит" : l.Work.Result.ToString()) + " " + ((l.To == default(TimeSpan) ? clock.Elapsed : l.To) - l.From).TotalSeconds.ToString("0.0") + " с"));
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                void Start(string name, Func<TimeSpan, Task<Reach>> work) { var from = clock.Elapsed; lanes.Add(new Lane { Name = name, From = from, Work = work(limit - from) }); }
                async Task<Reach> OverUdp(TimeSpan left)
                {
                    var answer = quic(target, left);
                    return await Task.WhenAny(answer, Task.Delay(left, stop.Token)).ConfigureAwait(false) == answer && answer.Result ? Reach.Open : Reach.NoConnection;
                }

                for (var wave = 0; wave < waves; wave++)
                {
                    var address = addresses[wave % addresses.Length];
                    Start(address.ToString(), left => TargetAsync(target, target.Bytes, left, stop.Token, address, port, trust));
                    if (wave == 1 && quic != null) Start("QUIC", OverUdp);
                    var enough = wave < waves - 1 ? Task.Delay(patience, stop.Token) : null;
                    while (true)
                    {
                        var running = lanes.Where(l => l.To == default(TimeSpan)).Select(l => (Task)l.Work).ToList();
                        if (running.Count == 0) break;
                        if (enough != null) running.Add(enough);
                        var done = await Task.WhenAny(running).ConfigureAwait(false);
                        cancel.ThrowIfCancellationRequested();
                        if (done == enough) break;
                        var lane = lanes.First(l => l.Work == done);
                        lane.To = clock.Elapsed;
                        if (lane.Work.Result != Reach.Open) continue;
                        if (lanes.Count > 1) note(Story());
                        stop.Cancel();
                        return Reach.Open;
                    }
                }
                note(Story());
                return lanes.Where(l => l.Name != "QUIC").Max(l => l.Work.Result);
            }
        }

        static async Task<IPAddress[]> AddressesAsync(string host, TimeSpan limit, CancellationToken cancel)
        {
            try
            {
                var lookup = Dns.GetHostAddressesAsync(host);
                if (await Task.WhenAny(lookup, Task.Delay(limit, cancel)).ConfigureAwait(false) != lookup) return new IPAddress[0];
                var all = (await lookup.ConfigureAwait(false)).Where(a => !IPAddress.IsLoopback(a) && !a.Equals(IPAddress.Any)).ToArray();
                var four = all.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToArray();
                return four.Length > 0 ? four : all;
            }
            catch (SocketException) { return new IPAddress[0]; }
        }

        public async Task<bool> InternetAsync(CancellationToken cancel)
        {
            // sites that nobody blocks; one answer is enough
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
        /// A dropped connection is retried once, as a browser does. This is required: the YouTube mode
        /// in the Flowseal core resets the first connection to every googlevideo.com address and counts on a retry.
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
                                    // a redirect may be short, but only blocking cuts off a normal page like this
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
