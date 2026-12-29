using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;

namespace PingShift.Infrastructure.Network
{
    static class NetworkCards
    {
        /// <summary>Looks something up in this PC's network cards. Finds nothing if Windows can't list them right now.</summary>
        public static List<T> Find<T>(Func<IEnumerable<NetworkInterface>, IEnumerable<T>> look)
        {
            try { return look(NetworkInterface.GetAllNetworkInterfaces()).ToList(); }
            catch (NetworkInformationException) { return new List<T>(); }
        }

        public static bool IsUp(this NetworkInterface card) { return card.OperationalStatus == OperationalStatus.Up; }
        public static bool IsLoopback(this NetworkInterface card) { return card.NetworkInterfaceType == NetworkInterfaceType.Loopback; }
    }
}
