namespace Skippr.Domain
{
    /// <summary>The server that is built into the app. Without an address there is none.</summary>
    public class RelayServer
    {
        const int Port = 51900;
        public readonly string Address, City;
        /// <summary>The address of the database that carries the detour, or null if there is none.</summary>
        public readonly string Detour;

        public RelayServer(string address, string city, string detour = null)
        {
            Address = Ipv4.IsAddress(address) ? address : null;
            City = Exists ? city : "";
            Detour = Exists ? detour : null;
        }

        public bool Exists { get { return Address != null; } }
        public string EndPoint { get { return Address + ":" + Port; } }
    }

    /// <summary>What it takes to use the relay: a server, and the key this PC shares with it.</summary>
    public class Access
    {
        public readonly RelayServer Server;
        /// <summary>What is wrong with the key, or null.</summary>
        public readonly string KeyError;

        public Access(RelayServer server, string keyError)
        {
            Server = server;
            KeyError = keyError;
        }

        public bool Ready { get { return Server.Exists && KeyError == null; } }
    }
}
