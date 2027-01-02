using System;
using System.Linq;

namespace Skippr.Presentation.Pages
{
    /// <summary>How high the chart reaches, and where its lines are. All in ms.</summary>
    class RouteScale
    {
        const double Usual = 180;
        static readonly double[] Steps = { 50, 100, 200, 500 };

        public readonly double Top, Step;

        /// <summary>highest: the longest time that has to fit in.</summary>
        public RouteScale(double highest)
        {
            Top = highest <= Usual ? Usual : Math.Ceiling(highest / 50) * 50;
            // More than five lines would be too much to read.
            Step = Steps.First(s => Top / s <= 5 || s == Steps.Last());
        }

        public double[] Lines { get { return Enumerable.Range(0, (int)(Top / Step) + 1).Select(i => i * Step).ToArray(); } }
    }
}
