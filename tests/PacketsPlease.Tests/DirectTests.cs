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
    /// Real blocking by the provider while a VPN is on: the connections of this test, and only they, go around the VPN,
    /// straight through Wi-Fi or cable. Network settings are not changed. Runs only with only=RealDirect,
    /// because traffic may go around a work VPN only with the consent of the computer's owner.
    /// </summary>
    [Real, Asked]
    static class RealDirect
    {
        static Action<Socket> Around()
        {
            var card = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up
                && (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 || n.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)));
            Check.That(card != null, "no Wi-Fi or cable with internet access");
            var place = card.GetIPProperties();
            var mine = place.UnicastAddresses.First(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Address;
            var index = IPAddress.HostToNetworkOrder(place.GetIPv4Properties().Index);
            Suite.Line("         the connections of this test go through '" + card.Name + "'");
            return socket =>
            {
                socket.SetSocketOption(SocketOptionLevel.IP, (SocketOptionName)31, index); // IP_UNICAST_IF
                socket.Bind(new IPEndPoint(mine, 0)); // the Wi-Fi address: such a connection cannot go through the VPN
            };
        }

        [Test("real blocking by the provider: what is blocked and which strategy the search finds")]
        public static async Task Provider()
        {
            var folder = await RealCoreTests.CoreAsync().ConfigureAwait(false);
            Probe.Prepare = Around();
            try
            {
                var probe = new Probe();
                Probe.Trace = t => Suite.Line("           " + t);
                Check.That(await probe.InternetAsync(CancellationToken.None).ConfigureAwait(false), "connections do not go around the VPN: most likely it is set to send all traffic into the tunnel, then real blocking can be tested only without the VPN");
                Probe.Trace = t => Suite.Line("           " + t);
                var bare = await probe.CheckAsync(Look.Full, CancellationToken.None).ConfigureAwait(false);
                Suite.Line("         without a bypass: " + bare);
                Probe.Trace = null;
                RealEngineTests.NeedAdmin();

                var root = Path.GetDirectoryName(folder.Path);
                var settings = Settings.Load(Path.Combine(Temp.Folder(), "settings.json"));
                settings.CoreVersion = Path.GetFileName(folder.Path);
                using (var engine = new Engine())
                using (var control = new Controller(engine, probe, new Updater(root, Temp.Folder()), settings, root, () => "around the VPN"))
                {
                    var papers = new List<string>();
                    control.PaperLaid += (s, n, t) => papers.Add(s.Name);
                    var before = "";
                    control.Changed += () => { var s = control.State; var now = s.Trying + ": YouTube " + s.YouTube + ", Discord " + s.Discord; if (s.Trying != null && s.YouTube != SiteState.Waiting && now != before) Suite.Line("           " + (before = now)); };
                    control.Noticed += (k, t) => Suite.Line("         said: " + t);
                    var clock = Stopwatch.StartNew();
                    await control.TurnOn().ConfigureAwait(false);
                    var state = control.State;
                    Suite.Line("         result: " + state.Mode + ", " + state.Strategy + ", YouTube " + state.YouTube + ", Discord " + state.Discord + ", strategies checked " + papers.Count + ", " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
                    await control.TurnOff().ConfigureAwait(false);
                    Check.That(bare.All || state.Mode == Mode.On, "the search did not open everything that the provider blocked");
                }
            }
            finally { Probe.Prepare = null; }
        }
    }
}
