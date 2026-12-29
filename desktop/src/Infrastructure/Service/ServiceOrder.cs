using System.Globalization;
using System.Linq;
using PingShift.Domain;

namespace PingShift.Infrastructure.Service
{
    /// <summary>What the service is started with: pathrelay's process number, and the addresses to take over.</summary>
    public class ServiceOrder
    {
        public readonly int Relay;
        public readonly string[] Addresses;

        public ServiceOrder(int relay, string[] addresses)
        {
            Relay = relay;
            Addresses = addresses;
        }

        public string[] Arguments { get { return new[] { Relay.ToString(CultureInfo.InvariantCulture) }.Concat(Addresses).ToArray(); } }

        /// <summary>Returns null if anything is wrong with it. Any program of this user can start the service, so nothing is taken on trust.</summary>
        public static ServiceOrder Parse(string[] arguments, Networks riot)
        {
            int relay;
            if (arguments.Length < 2 || arguments.Length > 1 + MatchServers.Most || !int.TryParse(arguments[0], NumberStyles.None, CultureInfo.InvariantCulture, out relay)) return null;
            string[] addresses = arguments.Skip(1).ToArray();
            return addresses.All(riot.Contain) ? new ServiceOrder(relay, addresses) : null;
        }
    }
}
