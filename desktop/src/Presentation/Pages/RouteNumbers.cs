using System;
using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;

namespace Skippr.Presentation.Pages
{
    /// <summary>Decides which bars get their number written under them. There isn't room for all.</summary>
    static class RouteNumbers
    {
        const double Gap = 8;

        /// <summary>centres and widths: where the numbers would stand, and how wide they are. pointed: the bar under the mouse, or -1.</summary>
        public static HashSet<int> Choose(IList<Route> routes, IList<double> centres, IList<double> widths, int pointed)
        {
            var chosen = new HashSet<int>();
            foreach (int i in ByImportance(routes, pointed))
                if (chosen.All(c => Math.Abs(centres[c] - centres[i]) >= (widths[c] + widths[i]) / 2 + Gap)) chosen.Add(i);
            return chosen;
        }

        // The one that is pointed at, the ones in use, the slowest, where the largest jump is, and the fastest.
        static IEnumerable<int> ByImportance(IList<Route> routes, int pointed)
        {
            int answers = routes.Count(r => r.Time != null);
            if (pointed >= 0 && pointed < routes.Count) yield return pointed;
            for (int i = 0; i < answers; i++) if (routes[i].Used) yield return i;
            if (answers > 0) yield return answers - 1;
            if (answers > 1) yield return Enumerable.Range(1, answers - 1).OrderByDescending(i => routes[i].Time - routes[i - 1].Time).First();
            if (answers > 0) yield return 0;
        }
    }
}
