using System.Collections.Generic;
using System.Linq;

namespace Skippr.Domain
{
    /// <summary>What pathrelay last said about its paths, in ms. Null means no answer yet.</summary>
    public class PathStatus
    {
        public List<double?> InUse, All;
        /// <summary>For each path in use whether it goes over the detour through Google, or null if none does.</summary>
        public bool[] Detours;
        public bool Detoured { get { return Detours != null && Detours.Contains(true); } }
        /// <summary>How many of the game's ports pathrelay listens on. 0 while this PC doesn't have the match server's address.</summary>
        public int Open;
        /// <summary>Bytes from Riot that were handed to the game.</summary>
        public long Received;

        /// <summary>The paths in use that answer.</summary>
        public double[] Answers { get { return InUse.Where(x => x != null).Select(x => x.Value).ToArray(); } }

        /// <summary>The fastest path in use, or null. The game takes whichever copy arrives first.</summary>
        public double? Fastest { get { return InUse.Min(); } }
    }
}
