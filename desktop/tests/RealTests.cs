using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.Network;
using Skippr.Infrastructure.Relay;

namespace Skippr.Tests.Real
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
            var none = new Detour(null, Secret);
            RelayProcess first = new RelayProcess(exe, key, none), second = new RelayProcess(exe, key, none), wrong = new RelayProcess(exe, key + "none", none);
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

    /// <summary>The real database, if this PC's app has one. The test plays the server's part under a name nobody uses.</summary>
    public static class DetourTests
    {
        public static void PacketsGoThereAndBack()
        {
            string host = ServerFile.Read(Run.App).Detour, room = Detour.Room(string.Concat(Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N")));
            if (host == null) { Console.WriteLine("  no detour in this app, so nothing to test"); return; }
            using (DatabaseLink server = DatabaseLink.Open(host))
            using (var lane = new DetourLane(host, room, 0))
            using (var relay = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                server.Listen("/r/" + room + "/u0");
                Task.Run(() =>
                {
                    try { for (int i = 0; ; i++) { byte[] p = DetourLane.PacketOf(server.Read()); if (p != null) server.Put("/r/" + room + "/d0", DetourLane.TextOf(p, i)); } }
                    catch (IOException) { }                 // the test is over
                    catch (InvalidOperationException) { }
                });
                relay.Client.ReceiveTimeout = 1000;
                string[] at = lane.Address.Split(':');
                relay.Connect(at[0], int.Parse(at[1]));
                var times = new List<double>();
                for (int i = 0; i < 40 && times.Count < 10; i++)
                {
                    var packet = new byte[300];
                    packet[0] = (byte)(i + 1);
                    Stopwatch t = Stopwatch.StartNew();
                    relay.Send(packet, packet.Length);
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    try { if (relay.Receive(ref from).SequenceEqual(packet)) times.Add(t.Elapsed.TotalMilliseconds); }
                    catch (SocketException) { }             // the lane is still connecting
                }
                Expect.Same(10, times.Count, "packets that came back unchanged");
                Console.WriteLine("  twice to Google and back, ms: " + string.Join(" ", times.Select(x => x.ToString("0"))));
            }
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
