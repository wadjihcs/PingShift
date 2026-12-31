using System;

namespace Skippr.Domain
{
    /// <summary>Decides which way is faster for the game: the relay or the normal route. All times are in ms.</summary>
    public class SpeedCheck
    {
        // From the server on to Riot. The relay's paths end at the server, and League's ping doesn't.
        const double Beyond = 10;
        // Each change of the way loses about two packets, so a tie changes nothing.
        const double Gain = 5, Slower = 15;
        // What is too slow while the normal ping isn't known.
        const double Unplayable = 200;
        static readonly TimeSpan Proof = TimeSpan.FromSeconds(10), Patience = TimeSpan.FromSeconds(30);

        double normal;
        DateTime since;         // when the relay was last fast enough
        DateTime? faster;       // since when the relay has been the faster way, while the game takes the normal route

        // The ping League would show through a path that takes this long.
        static double Expected(double path) { return path + Beyond; }

        /// <summary>Says how the two ways compare.</summary>
        public static string Compare(double path, double normal)
        {
            string both = normal.ToString("0") + " ms, and the relay would take " + Expected(path).ToString("0") + ".";
            return Math.Abs(Expected(path) - normal) < Gain ? "Both ways are about as fast: normal takes " + both : "Your normal route takes " + both;
        }

        /// <summary>
        /// Takes in one look while the game takes the normal route. Null is for what isn't known. Returns whether the relay has been
        /// faster for long enough to change over.
        /// </summary>
        public bool Worth(double? path, double? normal, DateTime now)
        {
            if (path == null || normal == null || Expected(path.Value) + Gain > normal) faster = null;
            else if (faster == null) faster = now;
            return faster != null && now - faster >= Proof;
        }

        /// <summary>Begins to watch a relay that just got the game. "normal" is the ping it has to beat, or 0 if it isn't known.</summary>
        public void Start(double normal, DateTime now)
        {
            this.normal = normal;
            since = now;
            faster = null;
        }

        /// <summary>
        /// Takes in one look while the relay has the game: how long its fastest path takes, and League's own ping through it. Null is
        /// for what isn't known. Returns why the game has to go back to the normal route, or null.
        /// </summary>
        public string Look(double? path, double? ping, DateTime now)
        {
            double slowest = Math.Max(path == null ? 0 : Expected(path.Value), ping ?? 0);
            if (slowest <= (normal > 0 ? normal + Slower : Unplayable)) since = now;
            if (now - since < Patience) return null;
            return "Your ping through the relay was " + slowest.ToString("0") + " ms" + (normal > 0 ? ", normally " + normal.ToString("0") : "");
        }
    }
}
