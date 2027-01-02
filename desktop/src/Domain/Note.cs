using System;

namespace Skippr.Domain
{
    /// <summary>One of League's readings, with what Skippr measured during the same ten seconds. Times are in ms.</summary>
    public class Note
    {
        /// <summary>When League wrote it, in UTC.</summary>
        public DateTime Written;
        public Way Way;
        /// <summary>For how many seconds the match had taken that way. A reading right after a change still belongs to the way before.</summary>
        public double Since;
        public Sample Reading;
        /// <summary>The average of the two paths in use to Skippr's server, or null if they didn't answer.</summary>
        public double? First, Second;
        /// <summary>The same for the fastest path of each kind.</summary>
        public double? Direct, Google;
        /// <summary>How many of the paths in use went through Google at the end.</summary>
        public int ThroughGoogle;
    }
}
