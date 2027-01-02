using System;
using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>
    /// Collects what it takes to say whether Skippr helps. It notes every reading of League's next to what Skippr measured, and asks for a
    /// short look at the normal route in the first matches, because nothing else shows what that one would have taken. tools/proof.py
    /// draws the conclusion.
    /// </summary>
    public class Proof
    {
        // By luck alone, seven of eight looks would speak for Skippr only once in 28 times.
        const int Enough = 8;
        readonly IPreferences preferences;
        readonly INotes notes;
        readonly List<PathStatus> paths = new List<PathStatus>();       // what the relay said since the last reading
        Way way;
        DateTime since, seen, written;      // since when the match takes that way, the last look, and the newest reading noted

        public Proof(IPreferences preferences, INotes notes)
        {
            this.preferences = preferences;
            this.notes = notes;
        }

        /// <summary>Whether the first look of a match is wanted even if there is nothing to win.</summary>
        public bool NeedsLook { get { return preferences.Looks < Enough; } }

        /// <summary>The first look of a match gave a reading over the normal route.</summary>
        public void Looked() { if (NeedsLook) preferences.Looks++; }

        /// <summary>Takes in one look at a running match. "status" is what the relay said, or null.</summary>
        public void Look(MatchReadings match, Way now, PathStatus status, DateTime time)
        {
            if (time - seen >= MatchReadings.Fresh) since = time;
            // The way changes right after a look, so it began with the last one.
            else if (now != way) since = seen;
            way = now;
            seen = time;
            if (status != null) paths.Add(status);
            if (match.Written == written) return;
            written = match.Written;
            notes.Add(new Note
            {
                Written = written, Way = way, Since = Math.Max(0, (written - since).TotalSeconds), Reading = match.Last,
                First = paths.Average(p => p.Fastest), Second = paths.Average(p => p.Second), Direct = paths.Average(p => p.FastestDirect), Google = paths.Average(p => p.FastestGoogle),
                ThroughGoogle = status == null || status.Detours == null ? 0 : status.Detours.Count(d => d)
            });
            paths.Clear();
        }
    }
}
