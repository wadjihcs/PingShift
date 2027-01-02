using System;

namespace Skippr.Domain
{
    /// <summary>Decides whether a relay that is on still does its job.</summary>
    public class RelayHealth
    {
        const int MostMisses = 3;
        // A match is thousands of bytes a second, so this little in this time is as good as nothing.
        const long Few = 1000;
        static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

        int misses;
        long heard;             // bytes received when the current 20 seconds began
        DateTime since;

        /// <summary>A match runs, but its traffic doesn't come through the relay, for example because Riot uses a new address.</summary>
        public bool Silent { get; private set; }

        /// <summary>Begins to watch a relay that was just turned on.</summary>
        public void Start(long received, DateTime now)
        {
            misses = 0;
            Listen(false, received, now);
        }

        /// <summary>
        /// Takes in one look at the relay. "received" is null if it said nothing, and "taken" is whether the relay takes the traffic of
        /// the match's server: silence only blames it if it does. Returns why the relay has to be switched off, or null.
        /// </summary>
        public string Look(bool running, bool answering, long? received, bool playing, bool taken, DateTime now)
        {
            misses = !running ? MostMisses : answering ? 0 : misses + 1;
            Listen(playing, received ?? heard, now);
            if (Silent && taken) return "Your match got no answer through Skippr";
            return misses >= MostMisses ? "The Skippr server stopped answering" : null;
        }

        // Outside a match silence is normal.
        void Listen(bool playing, long received, DateTime now)
        {
            bool fine = !playing || received - heard >= Few || received < heard;
            if (!fine && now - since < Patience) return;
            Silent = !fine;
            heard = received;
            since = now;
        }
    }
}
