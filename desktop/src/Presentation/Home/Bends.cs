using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>
    /// Ways between two places that only run straight or at 45 degrees, like the lines on a circuit board. The real course of the cables
    /// isn't known, so the map doesn't pretend to show it. The first way of each kind is the one of the design.
    /// </summary>
    static class Bends
    {
        // Clockwise from the top.
        static readonly Vector[] Compass = { new Vector(0, -1), new Vector(1, -1), new Vector(1, 0), new Vector(1, 1), new Vector(0, 1), new Vector(-1, 1), new Vector(-1, 0), new Vector(-1, -1) };
        // How long the first two legs of a way around can be.
        static readonly double[][] Sizes = { new double[] { 50, 60 }, new double[] { 50, 30 }, new double[] { 30, 60 }, new double[] { 30, 30 }, new double[] { 50, 110 }, new double[] { 80, 60 }, new double[] { 80, 110 }, new double[] { 20, 20 }, new double[] { 0, 30 }, new double[] { 0, 60 }, new double[] { 0, 110 } };

        /// <summary>The short ways: one straight piece and one at 45 degrees, either of them in two halves or whole.</summary>
        public static IEnumerable<Road> Direct(Point from, Point to)
        {
            Vector all = to - from;
            double both = Math.Min(Math.Abs(all.X), Math.Abs(all.Y));
            var slant = new Vector(Math.Sign(all.X) * both, Math.Sign(all.Y) * both);
            Vector straight = all - slant;
            // Nearly in line with each other. A bend for these few px would look like a mistake.
            if (Math.Min(both, straight.Length) < 12) yield return new Road(new[] { from, to });
            yield return Steps(from, to, slant / 2, straight);
            yield return Steps(from, to, straight);
            yield return Steps(from, to, slant);
            yield return Steps(from, to, straight / 2, slant);
        }

        /// <summary>Ways that first lead away from the place and then turn towards it in three bends.</summary>
        public static IEnumerable<Road> Around(Point from, Point to)
        {
            Vector all = to - from;
            int towards = (int)Math.Round(Math.Atan2(all.X, -all.Y) / (Math.PI / 4));
            foreach (double[] size in Sizes)
                foreach (int start in new[] { -2, -1, -3 })
                    foreach (int turn in new[] { 1, -1 })
                    {
                        Vector[] way = Enumerable.Range(start, 4).Select(i => Compass[(towards + turn * i + 16) % 8]).ToArray();
                        Vector first = way[0] * size[0], second = way[1] * size[1], rest = all - first - second;
                        double third = Vector.CrossProduct(rest, way[3]) / Vector.CrossProduct(way[2], way[3]), fourth = Vector.CrossProduct(way[2], rest) / Vector.CrossProduct(way[2], way[3]);
                        if (third > 0 && fourth > 0) yield return Steps(from, to, first, second, way[2] * third);
                    }
        }

        static Road Steps(Point from, Point to, params Vector[] steps)
        {
            var corners = new List<Point> { from };
            foreach (Vector s in steps) corners.Add(Camera.Round(corners.Last() + s));
            corners.Add(to);
            return new Road(corners);
        }
    }
}
