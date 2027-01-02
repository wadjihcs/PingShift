using System.Collections.Generic;
using System.Linq;

namespace Skippr.Domain
{
    /// <summary>One of the routes to the Skippr server, as the window shows them.</summary>
    public class Route
    {
        // pathrelay lists its 16 direct paths first. What follows are the ones through Google.
        const int Direct = 16;

        /// <summary>In ms, or null if it doesn't answer.</summary>
        public double? Time;
        /// <summary>Whether it is one of those that carry the game, or would.</summary>
        public bool Used;
        /// <summary>Whether it goes through Google. That only matters while a route in use does.</summary>
        public bool Google;

        /// <summary>All routes from the fastest to the slowest. The ones without an answer come last.</summary>
        public static List<Route> Sorted(PathStatus paths)
        {
            List<Route> all = paths.All.Select((ms, i) => new Route { Time = ms, Google = paths.Detoured && i >= Direct }).OrderBy(r => r.Time ?? double.MaxValue).ToList();
            // pathrelay names the ones in use only by their times. They aren't always the fastest ones.
            foreach (double ms in paths.Answers)
            {
                Route used = all.FirstOrDefault(r => r.Time == ms && !r.Used);
                if (used != null) used.Used = true;
            }
            return all;
        }
    }
}
