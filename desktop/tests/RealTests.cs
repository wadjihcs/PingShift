using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PingShift.Domain;
using PingShift.Infrastructure.Network;
using PingShift.Infrastructure.Relay;

namespace PingShift.Tests.Real
{
    /// <summary>The real pathrelay, with a server on this same PC.</summary>
    public static class RelayTests
    {
        const string Server = "127.0.0.1:51900";
        static readonly string Secret = string.Concat(Enumerable.Repeat("0123456789abcdef", 4));
        static readonly string[] Game = { "127.9.9.9" };

        public static void ItStartsFollowsTheServerAndEnds()
        {
            string key = Path.Combine(Run.Folder, "relay.key"), list = Path.Combine(Run.Folder, "clients.conf"), exe = Path.Combine(Run.Folder, "pathrelay.exe");
            File.WriteAllText(key, Secret);
            File.WriteAllText(list, "listen " + Server + "\nclient " + Secret + "\n");
            File.Copy(Path.Combine(Run.App, "pathrelay.exe"), exe, true);
            RelayProcess first = new RelayProcess(exe, key), second = new RelayProcess(exe, key), wrong = new RelayProcess(exe, key + "none");
            Process server = null;
            try
            {
                Expect.True(first.Start(Server, Game) && !first.Answering, "without a server it runs, but doesn't answer");
                server = Process.Start(new ProcessStartInfo(Path.Combine(Run.App, "pathrelay.exe"), "server \"" + list + "\"") { UseShellExecute = false, CreateNoWindow = true });
                Expect.Soon(() => first.Answering, 8, "it answers once the server is there");
                Expect.Same("2 of 16", first.Status.InUse.Count + " of " + first.Status.All.Count, "paths");
                // Other programs may hold a few of the 1002 ports.
                Expect.True(first.Status.Open > 900, "it listens for the game");
                Expect.True(second.Start(Server, Game), "a second one starts");
                Expect.Soon(() => second.Answering && !first.Running, 8, "it took the first one's place");
                server.Kill();
                Expect.Soon(() => !second.Answering, 8, "without its server it stops answering");
                Expect.True(wrong.Start(Server, Game), "one without a key starts");
                Expect.Soon(() => !wrong.Running && wrong.Error != null, 3, "and says what is wrong");
            }
            finally
            {
                foreach (RelayProcess r in new[] { first, second, wrong }) r.Stop();
                if (server != null && !server.HasExited) server.Kill();
            }
            Expect.Same(0, Process.GetProcessesByName("pathrelay").Count(p => !p.HasExited && p.MainModule.FileName == exe), "relays that are left over");
        }
    }

    /// <summary>The real network: a few small pings and DNS questions.</summary>
    public static class NetworkTests
    {
        public static async Task ItMeasuresTheWayOut()
        {
            var probe = new NetworkProbe();
            string router = probe.Router();
            Expect.True(Ipv4.IsAddress(router), "there is a router: " + router);
            Expect.True((await probe.Ping(router, 3)).Count <= 3, "no more answers than pings");
            double?[] abroad = await Task.WhenAll(Enumerable.Range(0, 16).Select(i => probe.Abroad()));
            Expect.True(abroad.Any(t => t > 0), "something abroad answers");
            Console.WriteLine("  links abroad: " + string.Join(" ", abroad.Select(t => t == null ? "-" : t.Value.ToString("0"))));
        }
    }
}
