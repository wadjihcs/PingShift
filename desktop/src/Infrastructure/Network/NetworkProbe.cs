using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure.Network
{
    /// <summary>Measures with a few small pings and DNS lookups.</summary>
    public class NetworkProbe : INetworkProbe
    {
        const string ServerAbroad = "9.9.9.9";              // Quad9's public DNS
        const int Patience = 900, DnsPort = 53;
        // A DNS question for the root's name servers.
        static readonly byte[] Question = { 0x50, 0x53, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 1 };

        public string Router()
        {
            return NetworkCards.Find(all => all.Where(c => c.IsUp() && !c.IsLoopback()).SelectMany(c => c.GetIPProperties().GatewayAddresses).Select(g => g.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)).Select(a => a.ToString())).FirstOrDefault();
        }

        // A ping that may only pass two devices is sent back by the second one.
        public async Task<string> Provider()
        {
            for (int i = 0; i < 3; i++)
            {
                PingReply reply = await Send(ServerAbroad, new PingOptions(2, true));
                if (reply != null && reply.Status == IPStatus.TtlExpired) return reply.Address.ToString();
            }
            return null;
        }

        public async Task<List<double>> Ping(string address, int count)
        {
            var times = new List<double>();
            for (int i = 0; i < count; i++)
            {
                PingReply reply = await Send(address, null);
                if (reply != null && reply.Status == IPStatus.Success) times.Add(reply.RoundtripTime);
                await Task.Delay(100);
            }
            return times;
        }

        static async Task<PingReply> Send(string address, PingOptions options)
        {
            try { using (var p = new Ping()) return await p.SendPingAsync(address, Patience, new byte[32], options); }
            catch (PingException) { return null; }          // there is no way to it right now
        }

        // The middle one of three small lookups from one port.
        public async Task<double?> Abroad()
        {
            var times = new List<double>();
            try
            {
                using (var u = new UdpClient(AddressFamily.InterNetwork))
                {
                    u.Connect(ServerAbroad, DnsPort);
                    for (int i = 0; i < 3; i++)
                    {
                        Stopwatch t = Stopwatch.StartNew();
                        await u.SendAsync(Question, Question.Length);
                        Task<UdpReceiveResult> answer = u.ReceiveAsync();
                        if (await Task.WhenAny(answer, Task.Delay(Patience)) != answer)
                        {
                            Task ignored = answer.ContinueWith(a => a.Exception, TaskContinuationOptions.OnlyOnFaulted);
                            break;                          // a late answer would be mistaken for the next one
                        }
                        await answer;
                        times.Add(t.Elapsed.TotalMilliseconds);
                        await Task.Delay(150);
                    }
                }
            }
            catch (SocketException) { }                     // what was measured until then still counts
            return times.Count == 0 ? (double?)null : Statistics.Median(times);
        }
    }
}
