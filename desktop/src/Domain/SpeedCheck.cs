using System;

namespace Skippr.Domain
{
    /// <summary>Decides whether the relay makes the game slower than the normal route. All times are in ms.</summary>
    public class SpeedCheck
    {
        // What is too slow while the normal ping isn't known.
        const double Unplayable = 200;
        // Not turning it on costs nothing, so a little slower is enough.
        const double Slower = 30;
        // The normal route can't be measured while the relay is on and may have become slow too, so this takes more.
        const double FarSlower = 100;
        static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

        double normal;
        DateTime since;         // when the relay was last fast enough

        /// <summary>Returns why the relay isn't worth turning on, or null. "normal" is 0 if it isn't known.</summary>
        public static string Before(double? relay, double normal)
        {
            if (relay == null || relay <= Limit(normal, Slower)) return null;
            return (normal > 0 ? "The relay would be slower now (" + Compare(relay.Value, normal) + ")" : "The relay is too slow right now (" + Ms(relay.Value) + ")")
                + ", so your game keeps its normal route.";
        }

        /// <summary>Begins to watch a relay that was just turned on.</summary>
        public void Start(double normal, DateTime now)
        {
            this.normal = normal;
            since = now;
        }

        /// <summary>
        /// Takes in one look at the relay: how long its fastest path takes, and League's own ping through it. Null is for what isn't
        /// known. Returns why the relay has to be switched off, or null.
        /// </summary>
        public string Look(double? path, double? ping, DateTime now)
        {
            double slowest = Math.Max(path ?? 0, ping ?? 0);
            if (slowest <= Limit(normal, FarSlower)) since = now;
            if (now - since < Patience) return null;
            return "Your ping through the relay was " + (normal > 0 ? Compare(slowest, normal) : Ms(slowest));
        }

        static double Limit(double normal, double more) { return normal > 0 ? normal + more : Unplayable; }
        static string Compare(double relay, double normal) { return Ms(relay) + ", normally " + normal.ToString("0"); }
        static string Ms(double time) { return time.ToString("0") + " ms"; }
    }
}
