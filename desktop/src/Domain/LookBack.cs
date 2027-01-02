using System;

namespace Skippr.Domain
{
    /// <summary>
    /// While the relay carries a match, the normal route can't be measured. So now and then the match goes back to it for a moment.
    /// This says when, and what came of it. Only League can tell, and it makes one reading every ten seconds.
    /// </summary>
    public class LookBack
    {
        // In the replayed matches of December, a look won nothing on average when the relay was faster than this, in ms.
        const double Worth = 70;
        // How much better the normal route has to be to keep the match, and how much worse it may get after that, in ms.
        const double Gain = 5, Worse = 15;
        // One reading is nearly always right about its ten seconds, but a bad route often has a good moment.
        const int Enough = 2;
        // The relay often takes over because of a bad minute, so the first look comes soon. Most later ones only cost ten seconds of lag.
        static readonly TimeSpan First = TimeSpan.FromMinutes(2), Later = TimeSpan.FromMinutes(20), Longest = TimeSpan.FromSeconds(30);

        bool had;               // the relay has had this match before
        bool first;             // it has it for the first time now
        DateTime next, seen;    // "seen" is when League wrote the newest reading that was looked at
        DateTime? begun;
        double relay;           // the ping through the relay before the look, in ms, or 0 if there was no look
        int inARow;

        /// <summary>Whether the match is on its normal route for a look.</summary>
        public bool IsOn { get { return begun != null; } }

        /// <summary>Forgets everything, because the match is over or the relay went away.</summary>
        public void Reset()
        {
            had = false;
            begun = null;
            relay = 0;
        }

        /// <summary>The relay got the match, for the first time or again.</summary>
        public void Carried(DateTime now)
        {
            first = !had;
            next = now + (had ? Later : First);
            Reset();
            had = true;
        }

        /// <summary>Whether this is the first look of the match, or would be.</summary>
        public bool IsFirst { get { return first; } }

        /// <summary>
        /// Whether to look now. Only if there is something to win, and right after a reading, because then the next one is almost all
        /// about the normal route. "proving" is whether the first look of a match is wanted in any case.
        /// </summary>
        public bool IsDue(MatchReadings match, DateTime now, bool proving) { return IsNew(match) && now >= next && (match.Average(6) >= Worth || proving && first); }

        /// <summary>The match is about to go to its normal route.</summary>
        public void Begin(MatchReadings match, DateTime now)
        {
            relay = match.Average(6);
            begun = now;
            inARow = 0;
        }

        /// <summary>
        /// Takes in what League measured since. Returns whether the normal route keeps the match, which ends the look, or null while that
        /// isn't known. "match" may be null.
        /// </summary>
        public bool? Judge(MatchReadings match, DateTime now)
        {
            if (IsNew(match))
            {
                if (match.Last.Ping + Gain > relay) return false;
                if (++inARow == Enough)
                {
                    begun = null;
                    inARow = 0;
                    return true;
                }
            }
            return now - begun >= Longest ? false : (bool?)null;
        }

        /// <summary>Whether a normal route that kept the match after a look got bad again. "match" may be null.</summary>
        public bool IsWorseAgain(MatchReadings match)
        {
            if (relay > 0 && IsNew(match)) inARow = match.Last.Ping > relay + Worse ? inARow + 1 : 0;
            return match != null && relay > 0 && inARow >= Enough;
        }

        bool IsNew(MatchReadings match)
        {
            if (match == null || match.Written == seen) return false;
            seen = match.Written;
            return true;
        }
    }
}
