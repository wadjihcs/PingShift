using System.Collections.Generic;
using System.Linq;

namespace PingShift.Domain
{
    /// <summary>What pathrelay last said about its paths, in ms. Null means no answer yet.</summary>
    public class PathStatus
    {
        public List<double?> InUse, All;
        /// <summary>How many of the game's ports pathrelay listens on. 0 while this PC doesn't have the match server's address.</summary>
        public int Open;
        /// <summary>Bytes from Riot that were handed to the game.</summary>
        public long Received;

        /// <summary>The paths in use that answer.</summary>
        public double[] Answers { get { return InUse.Where(x => x != null).Select(x => x.Value).ToArray(); } }
    }
}
