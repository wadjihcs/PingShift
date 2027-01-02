using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>A way over the map with corners. Places on it are told by their distance from its start, in px.</summary>
    class Road
    {
        readonly double[] far;
        public readonly Point[] Corners;

        /// <summary>Corners that fall together count as one.</summary>
        public Road(IEnumerable<Point> corners)
        {
            var all = new List<Point>();
            foreach (Point p in corners) if (all.Count == 0 || (p - all.Last()).Length > 0.5) all.Add(p);
            if (all.Count == 1) all.Add(all[0]);
            Corners = all.ToArray();
            far = new double[Corners.Length];
            for (int i = 1; i < far.Length; i++) far[i] = far[i - 1] + (Corners[i] - Corners[i - 1]).Length;
        }

        public double Long { get { return far[far.Length - 1]; } }
        public double ShortestLeg { get { return Enumerable.Range(1, far.Length - 1).Min(i => far[i] - far[i - 1]); } }
        /// <summary>The corners between its two ends.</summary>
        public IEnumerable<Point> Bends { get { return Corners.Skip(1).Take(Corners.Length - 2); } }

        /// <summary>How far it is to one of the corners.</summary>
        public double FarTo(int corner) { return far[corner]; }

        /// <summary>The corner at the end of the leg that this place is on.</summary>
        public int After(double at)
        {
            int i = 1;
            while (i < far.Length - 1 && far[i] < at) i++;
            return i;
        }

        public Point Spot(double at)
        {
            int i = After(at);
            return far[i] == far[i - 1] ? Corners[i] : Corners[i - 1] + (Corners[i] - Corners[i - 1]) * ((at - far[i - 1]) / (far[i] - far[i - 1]));
        }

        public Road Part(double from, double to)
        {
            return new Road(new[] { Spot(from) }.Concat(Corners.Where((p, i) => far[i] > from && far[i] < to)).Concat(new[] { Spot(to) }));
        }

        /// <summary>The smallest distance to another road, or 0 if they cross.</summary>
        public double Distance(Road other)
        {
            return Enumerable.Range(1, Corners.Length - 1).Min(i => Enumerable.Range(1, other.Corners.Length - 1).Min(k => Between(Corners[i - 1], Corners[i], other.Corners[k - 1], other.Corners[k])));
        }

        /// <summary>The smallest distance to a box, or 0 if the road runs through it.</summary>
        public double Distance(Rect box)
        {
            if (Corners.Any(box.Contains)) return 0;
            return Distance(new Road(new[] { box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft, box.TopLeft }));
        }

        static double Between(Point a, Point b, Point c, Point d)
        {
            if (Side(a, b, c) * Side(a, b, d) < 0 && Side(c, d, a) * Side(c, d, b) < 0) return 0;
            return Math.Min(Math.Min(Off(a, c, d), Off(b, c, d)), Math.Min(Off(c, a, b), Off(d, a, b)));
        }

        static double Side(Point a, Point b, Point p) { return Vector.CrossProduct(b - a, p - a); }

        static double Off(Point p, Point a, Point b)
        {
            Vector along = b - a;
            double share = along.LengthSquared == 0 ? 0 : (p - a) * along / along.LengthSquared;
            return (p - (a + along * Math.Max(0, Math.Min(1, share)))).Length;
        }
    }
}
