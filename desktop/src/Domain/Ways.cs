using System;
using System.Collections.Generic;
using System.Linq;

namespace Skippr.Domain
{
    /// <summary>What carries the match: nothing but the provider, Skippr, or another program.</summary>
    public enum Way { Normal, Skippr, Other }

    /// <summary>Remembers which of League's readings were made through the relay, because League's log doesn't say that.</summary>
    public class Ways
    {
        const double Apart = 10;        // seconds from one reading to the next
        readonly List<bool> carried = new List<bool>();
        DateTime last;                  // when the newest of them was written

        /// <summary>Takes in the readings of a running match, and which way it takes right now.</summary>
        public void Look(MatchReadings match, bool relay)
        {
            TimeSpan since = match.Written - last;
            if (since == TimeSpan.Zero) return;
            bool follows = since > TimeSpan.Zero && since < MatchReadings.Fresh;
            if (!follows) carried.Clear();
            for (int i = follows ? (int)Math.Round(since.TotalSeconds / Apart) : 1; i > 0; i--) carried.Add(relay);
            last = match.Written;
        }

        /// <summary>For each of these readings whether it was made through the relay, or null if the app wasn't there.</summary>
        public bool?[] Of(MatchReadings match)
        {
            int unseen = match.Samples.Count - (match.Written == last ? carried.Count : 0);
            return match.Samples.Select((s, i) => i < unseen ? null : (bool?)carried[i - unseen]).ToArray();
        }
    }
}
