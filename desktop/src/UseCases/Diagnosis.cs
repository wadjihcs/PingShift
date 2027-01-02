using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>One line of the lag test: what it looks at, and how.</summary>
    public class DiagnosisStep
    {
        public readonly string Name;
        public readonly Func<Task<Finding>> Run;

        public DiagnosisStep(string name, Func<Task<Finding>> run)
        {
            Name = name;
            Run = run;
        }
    }

    /// <summary>Finds out where the lag comes from, from the PC outwards.</summary>
    public class Diagnosis
    {
        const int Pings = 10, Connections = 16, FastRoute = 70, FastServer = 90;
        const string Good = "Good", NoAnswer = "It doesn't answer pings", AllLost = "100 %";
        readonly INetworkProbe probe;
        readonly RelaySwitch relaySwitch;
        readonly RelayConnection connection;

        public readonly IList<DiagnosisStep> Steps;

        public Diagnosis(INetworkProbe probe, RelaySwitch relaySwitch, RelayConnection connection)
        {
            this.probe = probe;
            this.relaySwitch = relaySwitch;
            this.connection = connection;
            Steps = new[] { new DiagnosisStep("Your router", Router), new DiagnosisStep("Your provider", Provider), new DiagnosisStep("Links abroad", Abroad), new DiagnosisStep("Skippr server", Relay) };
        }

        /// <summary>The router: slow or lossy here means Wi-Fi or the router itself.</summary>
        async Task<Finding> Router()
        {
            string router = probe.Router();
            return router == null ? new Finding(Grade.Bad, "No router found") : await Near(router, 10, "Your Wi-Fi or router is slow");
        }

        /// <summary>The first device after the router, which belongs to the internet provider.</summary>
        async Task<Finding> Provider()
        {
            string provider = await probe.Provider();
            return provider == null ? new Finding(Grade.Fair, NoAnswer) : await Near(provider, 30, "Your provider is slow");
        }

        async Task<Finding> Near(string address, double limit, string slow)
        {
            List<double> times = await probe.Ping(address, Pings);
            if (times.Count == 0) return new Finding(Grade.Fair, NoAnswer, loss: AllLost);
            double middle = Statistics.Median(times), loss = Lost(times.Count, Pings);
            // One ping can always get lost.
            bool near = middle < limit, fine = near && loss <= 100.0 / Pings;
            return new Finding(fine ? Grade.Good : Grade.Bad, fine ? Good : near ? "Packets get lost there" : slow, Ms(Math.Max(1, middle)), Percent(loss));
        }

        /// <summary>
        /// 16 connections abroad at once. The provider spreads them over several links, so if some are fast and some slow,
        /// a few of its links are crowded, and each match is a matter of luck.
        /// </summary>
        async Task<Finding> Abroad()
        {
            double?[] times = await Task.WhenAll(Enumerable.Range(0, Connections).Select(i => probe.Abroad()));
            List<double> answers = times.Where(t => t != null).Select(t => t.Value).ToList();
            if (answers.Count == 0) return new Finding(Grade.Bad, "Nothing abroad answers", loss: AllLost);
            int fast = answers.Count(t => t < FastRoute);
            return new Finding(fast >= 12 ? Grade.Good : fast >= 4 ? Grade.Fair : Grade.Bad, fast >= 12 ? Good : "Only " + fast + " of " + Connections + " are fast",
                answers.Min().ToString("0") + " to " + Ms(answers.Max()), Percent(Lost(answers.Count, Connections)));
        }

        /// <summary>The relay's paths, which are measured during a match while it is turned on.</summary>
        Task<Finding> Relay()
        {
            PathStatus status = connection.Relay.Status;
            double[] answers = status == null ? new double[0] : status.Answers;
            Finding found = !relaySwitch.TurnedOn ? new Finding(Grade.None, connection.Access.Ready ? "Turn Skippr on to test it" : "No server yet")
                : status == null ? new Finding(Grade.None, "It is tested during a match")
                : answers.Length == 0 ? new Finding(Grade.Bad, "It doesn't answer", loss: AllLost)
                : answers.Min() <= FastServer ? new Finding(Grade.Good, Good, Ms(answers.Min())) : new Finding(Grade.Fair, "Slow", Ms(answers.Min()));
            return Task.FromResult(found);
        }

        static double Lost(int answers, int sent) { return 100.0 * (sent - answers) / sent; }
        static string Ms(double time) { return time.ToString("0") + " ms"; }
        static string Percent(double share) { return share.ToString("0") + " %"; }
    }
}
