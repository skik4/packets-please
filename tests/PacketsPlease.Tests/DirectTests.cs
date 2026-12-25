using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using PacketsPlease.Core;

namespace PacketsPlease.Tests
{
    /// <summary>
    /// Настоящая блокировка провайдера при включённом VPN: соединения этой проверки, и только они, идут мимо VPN,
    /// прямо через Wi-Fi или кабель. Настройки сети не меняются. Запускается только словом only=RealDirect,
    /// потому что трафик мимо рабочего VPN можно пускать лишь с согласия хозяина компьютера.
    /// </summary>
    [Real, Asked]
    static class RealDirect
    {
        static Action<Socket> Around()
        {
            var card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up
                && (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)));
            Check.That(card != null, "нет Wi-Fi или кабеля с выходом в интернет");
            var place = card.GetIPProperties();
            var mine = place.UnicastAddresses.First(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Address;
            var index = IPAddress.HostToNetworkOrder(place.GetIPv4Properties().Index);
            Suite.Line("         соединения проверки идут через «" + card.Name + "»");
            return socket =>
            {
                socket.SetSocketOption(SocketOptionLevel.IP, (SocketOptionName)31, index); // IP_UNICAST_IF
                socket.Bind(new IPEndPoint(mine, 0)); // адрес Wi-Fi: через VPN такое соединение уйти не может
            };
        }

        [Test("настоящая блокировка провайдера: что закрыто и какую стратегию находит подбор")]
        public static async Task Provider()
        {
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            Probe.Prepare = Around();
            try
            {
                var probe = new Probe();
                Probe.Trace = t => Suite.Line("           " + t);
                Check.That(await probe.InternetAsync(CancellationToken.None).ConfigureAwait(false), "соединения мимо VPN не проходят: скорее всего, он настроен отправлять в туннель весь трафик, тогда настоящую блокировку можно проверить только без VPN");
                Probe.Trace = t => Suite.Line("           " + t);
                var bare = await probe.CheckAsync(true, CancellationToken.None).ConfigureAwait(false);
                Suite.Line("         без обхода: " + bare);
                Probe.Trace = null;
                RealEngineTests.NeedAdmin();

                var root = Path.GetDirectoryName(folder.Path);
                var settings = Settings.Load(Path.Combine(Temp.Folder(), "settings.json"));
                settings.CoreVersion = Path.GetFileName(folder.Path);
                using (var engine = new Engine())
                using (var control = new Controller(engine, probe, new Updater(root, Temp.Folder()), settings, root, () => "мимо VPN"))
                {
                    var papers = new List<string>();
                    control.PaperLaid += (s, n, t) => papers.Add(s.Name);
                    var before = "";
                    control.Changed += () => { var s = control.State; var now = s.Trying + ": YouTube " + s.YouTube + ", Discord " + s.Discord; if (s.Trying != null && s.YouTube != SiteState.Waiting && now != before) Suite.Line("           " + (before = now)); };
                    control.Noticed += (k, t) => Suite.Line("         сказали: " + t);
                    var clock = Stopwatch.StartNew();
                    await control.TurnOn().ConfigureAwait(false);
                    var state = control.State;
                    Suite.Line("         итог: " + state.Mode + ", " + state.Strategy + ", YouTube " + state.YouTube + ", Discord " + state.Discord + ", проверено стратегий " + papers.Count + ", " + clock.Elapsed.TotalSeconds.ToString("0") + " с");
                    await control.TurnOff().ConfigureAwait(false);
                    Check.That(bare.All || state.Mode == Mode.On, "подбор не открыл всё, что закрыл провайдер");
                }
            }
            finally { Probe.Prepare = null; }
        }
    }
}
