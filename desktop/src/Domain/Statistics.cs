using System.Collections.Generic;
using System.Linq;

namespace PingShift.Domain
{
    public static class Statistics
    {
        /// <summary>The middle value. There must be at least one.</summary>
        public static double Median(IEnumerable<double> values)
        {
            List<double> sorted = values.OrderBy(v => v).ToList();
            return sorted[sorted.Count / 2];
        }
    }
}
