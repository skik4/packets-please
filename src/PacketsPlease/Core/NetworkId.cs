using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace PacketsPlease.Core
{
    /// <summary>
    /// Узнаёт сеть, чтобы дома и на работе помнились разные стратегии.
    /// Учитываются только сети, через которые есть интернет.
    /// </summary>
    static class NetworkId
    {
        public const string Unknown = "default";

        /// <summary>Номера активных сетей, null без сети. Незнание сети не должно мешать включению обхода.</summary>
        public static string Current()
        {
            try
            {
                var manager = (INetworkListManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
                var ids = new List<string>();
                foreach (INetwork network in (IEnumerable)manager.GetNetworks(1))
                    if (network.IsConnectedToInternet) ids.Add(network.GetNetworkId().ToString());
                return ids.Count == 0 ? null : string.Join("+", ids.OrderBy(i => i, StringComparer.Ordinal));
            }
            catch (Exception e)
            {
                Log.Write("Сеть не определяется: " + e.Message);
                return Unknown;
            }
        }

        // номер сети Windows отдаёт только через объявленный интерфейс, поэтому порядок методов здесь важен
        [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface INetworkListManager
        {
            [return: MarshalAs(UnmanagedType.IDispatch)] object GetNetworks(int flags);
        }

        [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface INetwork
        {
            [return: MarshalAs(UnmanagedType.BStr)] string GetName();
            void SetName([MarshalAs(UnmanagedType.BStr)] string name);
            [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
            void SetDescription([MarshalAs(UnmanagedType.BStr)] string description);
            Guid GetNetworkId();
            int GetDomainType();
            [return: MarshalAs(UnmanagedType.IDispatch)] object GetNetworkConnections();
            void GetTimeCreatedAndConnected(out uint lowCreated, out uint highCreated, out uint lowConnected, out uint highConnected);
            bool IsConnectedToInternet { [return: MarshalAs(UnmanagedType.VariantBool)] get; }
        }
    }
}
