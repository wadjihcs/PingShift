// The Diagnostics page's measurements. All of them are a few small pings and DNS lookups, safe to run during a match.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace PingShift
{
    /// <summary>One line of the test. Grade: 0 good, 1 worth a look, 2 bad.</summary>
    public class Finding
    {
        public string Ping = "–", Loss = "–", Text;
        public int Grade;
    }

    public static class Diagnose
    {
        const int Count = 10;

        /// <summary>The router: slow or lossy here means Wi-Fi or the router itself.</summary>
        public static async Task<Finding> Router()
        {
            IPAddress gateway = null;
            try
            {
                gateway = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(n => n.GetIPProperties().GatewayAddresses).Select(g => g.Address)
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
            }
            catch (NetworkInformationException) { }
            if (gateway == null) return new Finding { Text = "No router found", Grade = 2 };
            return Grade(await Pings(gateway), 10, "Good", "Your Wi-Fi or router is slow");
        }

        /// <summary>The first device after the router, which belongs to the internet provider.</summary>
        public static async Task<Finding> Provider()
        {
            IPAddress hop = null;
            try
            {
                using (var p = new Ping())
                    for (int i = 0; i < 3 && hop == null; i++)
                    {
                        PingReply r = await p.SendPingAsync(IPAddress.Parse("9.9.9.9"), 900, new byte[32], new PingOptions(2, true));
                        if (r.Status == IPStatus.TtlExpired) hop = r.Address;
                    }
            }
            catch (PingException) { }
            if (hop == null) return new Finding { Text = "It doesn't answer pings", Grade = 1 };
            return Grade(await Pings(hop), 30, "Good", "The line to your provider is slow");
        }

        /// <summary>
        /// 16 connections abroad at once. The provider spreads them over several links, so if some are fast and some slow,
        /// a few of its links are crowded, and each match is a matter of luck.
        /// </summary>
        public static async Task<Finding> Abroad()
        {
            double?[] times = await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Path()));
            List<double> ok = times.Where(t => t != null).Select(t => t.Value).OrderBy(t => t).ToList();
            if (ok.Count == 0) return new Finding { Text = "Nothing abroad answers", Loss = "100%", Grade = 2 };
            int fast = ok.Count(t => t < 70);
            return new Finding
            {
                Ping = ok[0].ToString("0") + " to " + ok[ok.Count - 1].ToString("0") + " ms",
                Loss = (100.0 * (16 - ok.Count) / 16).ToString("0") + "%",
                Text = fast + " of 16 routes are fast" + (fast < 12 ? ". Your provider is crowded" : ""),
                Grade = fast >= 12 ? 0 : fast >= 4 ? 1 : 2
            };
        }

        // The median of three small lookups from one port, or null if none was answered.
        static async Task<double?> Path()
        {
            var times = new List<double>();
            // A DNS question for the root's name servers.
            byte[] question = { 0x50, 0x53, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 1 };
            try
            {
                using (var u = new UdpClient(AddressFamily.InterNetwork))
                {
                    u.Connect("9.9.9.9", 53);
                    for (int i = 0; i < 3; i++)
                    {
                        Stopwatch t = Stopwatch.StartNew();
                        await u.SendAsync(question, question.Length);
                        Task<UdpReceiveResult> answer = u.ReceiveAsync();
                        if (await Task.WhenAny(answer, Task.Delay(900)) != answer)
                        {
                            Task ignored = answer.ContinueWith(a => a.Exception, TaskContinuationOptions.OnlyOnFaulted);
                            break;                              // a late answer would be mistaken for the next one
                        }
                        await answer;
                        times.Add(t.Elapsed.TotalMilliseconds);
                        await Task.Delay(150);
                    }
                }
            }
            catch (SocketException) { }
            if (times.Count == 0) return null;
            times.Sort();
            return times[times.Count / 2];
        }

        static async Task<List<double>> Pings(IPAddress to)
        {
            var times = new List<double>();
            using (var p = new Ping())
                for (int i = 0; i < Count; i++)
                {
                    try
                    {
                        PingReply r = await p.SendPingAsync(to, 900);
                        if (r.Status == IPStatus.Success) times.Add(r.RoundtripTime);
                    }
                    catch (PingException) { }
                    await Task.Delay(100);
                }
            return times;
        }

        static Finding Grade(List<double> times, double limit, string good, string bad)
        {
            if (times.Count == 0) return new Finding { Text = "It doesn't answer pings", Loss = "100%", Grade = 1 };
            times.Sort();
            double median = times[times.Count / 2], loss = 100.0 * (Count - times.Count) / Count;
            bool fine = median < limit && loss < 10;
            return new Finding { Ping = Math.Max(1, median).ToString("0") + " ms", Loss = loss.ToString("0") + "%", Text = fine ? good : bad, Grade = fine ? 0 : 2 };
        }
    }
}
