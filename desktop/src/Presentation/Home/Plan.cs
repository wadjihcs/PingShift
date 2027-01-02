using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>
    /// How the two routes run over the map and where the words beside them stand, for any place of the PC and of the Skippr server.
    /// It tries one way after the other, and takes the first on which nothing covers anything else.
    /// </summary>
    class Plan
    {
        public const double ChipHeight = 28, ChipWidth = 66;
        // How far marks, the corners around the server and the roads reach to each side. Apart: how close two roads may come, except at their ends.
        const double Mark = 12, Aim = 18, Bed = 6, Line = 3, Apart = 20, Ends = 34, Shortest = 18, Visible = 26;

        // Skippr's route should look like the short one, so a detour counts as a fault.
        const int Detour = 2, Tries = 4;

        public readonly Point Pc, Server, Match;
        /// <summary>The normal route.</summary>
        public readonly Road Normal;
        /// <summary>The route from the PC to the Skippr server and on to the match server.</summary>
        public readonly Road Skippr;
        public readonly Name PcName, ServerName, MatchName;
        /// <summary>Where the two times of Skippr's route stand: to its server and from there on. Null if there is no room.</summary>
        public readonly Caption First, Last;
        /// <summary>The middle of the chip on Skippr's route.</summary>
        public readonly Point SkipprChip;
        readonly Room room = new Room();
        int faults;

        /// <summary>The widths are those of the places' names.</summary>
        public static Plan For(Place home, Place relay, double pcWidth, double serverWidth, double matchWidth)
        {
            Point match = Places.Match.At, server = Places.Beside(relay.At, 50, match), pc = Places.Beside(home.At, 90, server, match);
            List<Road> direct = Bends.Direct(pc, server).ToList();
            var ways = from first in direct.Concat(Bends.Around(pc, server)) from last in Bends.Direct(server, match).OrderBy(r => r.Corners.Length == 3 ? 0 : 1)
                       select new { First = first, Last = last, Faults = Crossing(first, last, pc, match) + (direct.Contains(first) ? 0 : Detour) };
            var plans = from way in ways.OrderBy(w => w.Faults).Take(Tries) from normal in Bends.Around(pc, match) select new Plan(way.Faults, normal, way.First, way.Last, pcWidth, serverWidth, matchWidth);
            return Room.Best(plans, p => p.faults);
        }

        Plan(int faults, Road normal, Road first, Road last, double pcWidth, double serverWidth, double matchWidth)
        {
            this.faults = faults;
            Normal = normal;
            Skippr = new Road(first.Corners.Concat(last.Corners));
            double toServer = first.Long;
            Pc = first.Corners.First();
            Server = last.Corners.First();
            Match = last.Corners.Last();
            room.Take(Box(Pc, 2 * Mark, 2 * Mark));
            room.Take(Box(Server, 2 * Aim, 2 * Aim));
            room.Take(Box(Match, 2 * Mark, 2 * Mark));
            room.Take(Skippr, Bed);
            room.Take(Normal, Line);
            MatchName = Put(Name.Around(Match, matchWidth, Mark).OrderBy(n => n.At.Y > Match.Y ? 0 : 1));
            PcName = Put(Name.Around(Pc, pcWidth, Mark));
            ServerName = Put(Name.Around(Server, serverWidth, Aim));

            Rect white = Box(NormalChip(ChipWidth), ChipWidth, ChipHeight);
            var full = new Room(room, white);
            SkipprChip = Spot(full, Skippr, toServer / 2, ChipWidth);
            Rect blue = Box(SkipprChip, ChipWidth, ChipHeight);
            this.faults += Covered(room, Normal, white) + Covered(full, Skippr, blue) + Touching();
            full = new Room(full, blue);
            // The middle of each leg to the server, the last one first.
            First = Free(full, Caption.Beside(Skippr, Enumerable.Range(1, first.Corners.Length - 1).Reverse().Select(i => (Skippr.FarTo(i - 1) + Skippr.FarTo(i)) / 2), false));
            Last = Free(full, Caption.Beside(Skippr, Enumerable.Range(0, 8).Select(i => toServer + 36 + 8 * i).Where(at => at < Skippr.Long - Mark), true));
        }

        /// <summary>The middle of the chip on the normal route. A wide one may need another spot.</summary>
        public Point NormalChip(double width) { return Spot(room, Normal, (Normal.FarTo(1) + Normal.FarTo(2)) / 2, width); }

        // The spot on a road that is closest to the best one and covers nothing.
        static Point Spot(Room room, Road road, double best, double width)
        {
            IEnumerable<Point> spots = Enumerable.Range(0, 120).Select(i => best + (i % 2 == 0 ? i : -i - 1) * 4).Where(at => at >= 0 && at <= road.Long).Select(road.Spot);
            return Room.Best(spots, p => Covered(room, road, Box(p, width, ChipHeight)));
        }

        static int Covered(Room room, Road road, Rect chip)
        {
            // A bend at the edge of a chip would look out from under it.
            Rect wider = Rect.Inflate(chip, 2, 5);
            return room.Faults(chip, road) + road.Bends.Count(wider.Contains);
        }

        static Rect Box(Point middle, double wide, double high) { return new Rect(middle.X - wide / 2, middle.Y - high / 2, wide, high); }

        static int Crossing(Road first, Road last, Point pc, Point match)
        {
            Road before = first.Part(0, Math.Max(0, first.Long - Ends)), after = last.Part(Math.Min(last.Long, Ends), last.Long);
            return Short(first) + Short(last) + (first.Distance(Box(match, 2 * Mark, 2 * Mark)) < Mark ? 3 : 0)
                + (last.Distance(Box(pc, 2 * Mark, 2 * Mark)) < Mark ? 3 : 0) + (before.Distance(after) < Apart ? 3 : 0) + Outside(first);
        }

        // A leg that is hardly seen between its bends, or between a bend and a mark.
        static int Short(Road road) { return road.ShortestLeg < Shortest || road.FarTo(1) < Visible || road.Long - road.FarTo(road.Corners.Length - 2) < Visible ? 1 : 0; }

        // The normal route must not touch the other one, except where both begin and end.
        int Touching()
        {
            Road mine = Normal.Part(Ends, Normal.Long - Ends), other = Skippr.Part(Ends, Skippr.Long - Ends);
            return (mine.Distance(other) < Apart ? 3 : 0) + (Normal.Distance(Box(Server, 2 * Aim, 2 * Aim)) < Line ? 3 : 0) + Short(Normal)
                + Outside(Normal);
        }

        static int Outside(Road road) { return 3 * road.Bends.Count(b => !new Rect(40, 20, 680, 480).Contains(b)); }

        Name Put(IEnumerable<Name> spots)
        {
            Name best = Room.Best(spots, n => room.Faults(n.Box));
            faults += room.Faults(best.Box);
            room.Take(best.Box);
            return best;
        }

        // A time without a free spot is left out, because it is only an extra.
        Caption Free(Room full, IEnumerable<Caption> spots)
        {
            Caption best = Room.Best(spots, c => c.Faults(full));
            if (best == null || best.Faults(full) > 0) { faults++; return null; }
            foreach (Rect b in best.Boxes) full.Take(b);
            return best;
        }
    }
}
