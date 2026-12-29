using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace PingShift.Domain
{
    /// <summary>IPv4 addresses as text.</summary>
    public static class Ipv4
    {
        /// <summary>True for a full address. "1.2" can also be read as one, so it has to look the same when it is written again.</summary>
        public static bool IsAddress(string text)
        {
            IPAddress ip;
            return IPAddress.TryParse(text, out ip) && ip.AddressFamily == AddressFamily.InterNetwork && ip.ToString() == text;
        }

        internal static uint Number(string address)
        {
            byte[] b = IPAddress.Parse(address).GetAddressBytes();
            return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
        }
    }

    /// <summary>
    /// Parts of the internet, written like 162.249.72.0/21. The app uses one list, Riot's, which pathrelay's server has too: nothing
    /// else may use the relay, so no program can use the service to pose as another site.
    /// </summary>
    public class Networks
    {
        class Network { public uint Address; public int Bits; }

        readonly List<Network> all;

        public Networks(IEnumerable<string> lines)
        {
            all = lines.Where(l => l != "").Select(l => l.Split('/')).Select(p => new Network { Address = Ipv4.Number(p[0]), Bits = int.Parse(p[1], CultureInfo.InvariantCulture) }).ToList();
        }

        public bool Contain(string address)
        {
            if (!Ipv4.IsAddress(address)) return false;
            uint ip = Ipv4.Number(address);
            return all.Any(n => (n.Address ^ ip) >> (32 - n.Bits) == 0);
        }
    }
}
