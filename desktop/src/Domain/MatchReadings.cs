using System;
using System.Collections.Generic;
using System.Linq;

namespace PingShift.Domain
{
    /// <summary>One of League's own measurements. It makes one every ten seconds during a match.</summary>
    public struct Sample
    {
        /// <summary>In ms.</summary>
        public double Ping, Jitter;
        /// <summary>Packets.</summary>
        public double Lost, Sent;

        public double LossPercent { get { return Sent > 0 ? 100 * Lost / Sent : 0; } }
    }

    /// <summary>The last readings of one match, never empty.</summary>
    public class MatchReadings
    {
        /// <summary>League writes every ten seconds, so older readings belong to a match that is over.</summary>
        public static readonly TimeSpan Fresh = TimeSpan.FromSeconds(25);

        /// <summary>When League wrote the last one, in UTC.</summary>
        public readonly DateTime Written;
        public readonly List<Sample> Samples;

        public MatchReadings(DateTime written, IEnumerable<Sample> samples)
        {
            Written = written;
            Samples = samples.ToList();
        }

        public Sample Last { get { return Samples[Samples.Count - 1]; } }

        /// <summary>Whether the match still runs.</summary>
        public bool IsLive(DateTime now) { return now - Written < Fresh; }

        /// <summary>The share of packets lost in these readings, in percent.</summary>
        public double LossPercent { get { return new Sample { Lost = Samples.Sum(s => s.Lost), Sent = Samples.Sum(s => s.Sent) }.LossPercent; } }

        /// <summary>The share of readings within 15 ms of the middle one, in percent.</summary>
        public double StablePercent
        {
            get
            {
                double middle = Statistics.Median(Samples.Select(s => s.Ping));
                return 100.0 * Samples.Count(s => Math.Abs(s.Ping - middle) <= 15) / Samples.Count;
            }
        }

        /// <summary>The average ping of the newest readings.</summary>
        public double Average(int newest) { return Samples.Skip(Samples.Count - newest).Average(s => s.Ping); }
    }
}
