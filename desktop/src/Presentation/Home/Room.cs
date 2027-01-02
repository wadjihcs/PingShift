using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>What is on the map already, so that words find a free spot.</summary>
    class Room
    {
        static readonly Rect Inside = new Rect(20, 12, 710, 496);
        /// <summary>The words that are printed on the ground.</summary>
        static readonly Rect[] Printed = { new Rect(80, 70, 56, 12), new Rect(233, 336, 50, 12), new Rect(448, 455, 54, 12) };
        readonly List<Rect> taken;
        readonly List<KeyValuePair<Road, double>> roads;

        public Room()
        {
            taken = Printed.ToList();
            roads = new List<KeyValuePair<Road, double>>();
        }

        /// <summary>The same, with more boxes on it.</summary>
        public Room(Room before, params Rect[] more)
        {
            taken = before.taken.Concat(more).ToList();
            roads = before.roads;
        }

        public void Take(Rect box) { taken.Add(box); }

        /// <summary>half: how far the road reaches to each side.</summary>
        public void Take(Road road, double half) { roads.Add(new KeyValuePair<Road, double>(road, half)); }

        /// <summary>How much a box would cover or cut off. "on" is the road it is meant to lie on.</summary>
        public int Faults(Rect box, Road on = null)
        {
            return (Inside.Contains(box) ? 0 : 3) + 2 * taken.Count(t => t.IntersectsWith(box)) + roads.Count(r => r.Key != on && r.Key.Distance(box) < r.Value);
        }

        /// <summary>The first choice without a fault, or the one with the fewest.</summary>
        public static T Best<T>(IEnumerable<T> choices, Func<T, int> faults)
        {
            T best = default(T);
            int least = int.MaxValue;
            foreach (T c in choices)
            {
                int n = faults(c);
                if (n < least) { best = c; least = n; }
                if (n == 0) break;
            }
            return best;
        }
    }
}
