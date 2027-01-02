using System;
using System.Collections.Generic;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>A spot on the map and its name, which is null if it isn't known.</summary>
    class Place
    {
        public readonly Point At;
        public readonly string Name;

        public Place(Point at, string name)
        {
            At = at;
            Name = name;
        }
    }

    /// <summary>Where the PC and the servers are on the map.</summary>
    static class Places
    {
        // Where the mark of a place can be, so that there is room for its name too, and where the ones from further away stand.
        static readonly Rect Room = new Rect(42, 26, 660, 452), Edge = new Rect(42, 40, 660, 400);

        // As longitude and latitude. A country is shown at its middle, except for these. The middle of some isn't on the map but the capital
        // is. In France and Britain those are too close to the servers, so it's the south of France and the south west of England.
        static readonly Dictionary<string, Point> Countries = new Dictionary<string, Point>
        {
            { "DZ", new Point(3.06, 36.75) }, { "TN", new Point(10.18, 36.8) }, { "GB", new Point(-3.5, 50.7) }, { "SK", new Point(17.11, 48.15) },
            { "FR", new Point(1.44, 43.6) }
        };
        static readonly Dictionary<string, Point> Cities = new Dictionary<string, Point>
        {
            { "Brussels", new Point(4.35, 50.85) }, { "Madrid", new Point(-3.7, 40.4) }, { "Marseille", new Point(5.4, 43.3) }, { "Paris", new Point(2.35, 48.86) }, { "Milan", new Point(9.2, 45.5) },
            { "Frankfurt", new Point(8.7, 50.1) }, { "Zurich", new Point(8.5, 47.4) }, { "Amsterdam", new Point(4.9, 52.4) }, { "London", new Point(-0.1, 51.5) }, { "Warsaw", new Point(21, 52.2) }
        };

        /// <summary>Riot's match server for western Europe is drawn at Paris.</summary>
        public static readonly Place Match = new Place(On(Cities["Paris"]), "EU West");

        /// <summary>A country that isn't on the map is at its edge, in the right direction.</summary>
        public static Place Pc(Country country)
        {
            Point at;
            if (Countries.TryGetValue(country.Code, out at)) return new Place(On(at), country.Name);
            return country.Middle == null ? new Place(On(Countries["DZ"]), null) : new Place(On(country.Middle.Value), country.Name);
        }

        public static Place Server(string city)
        {
            Point at;
            return Cities.TryGetValue(city, out at) ? new Place(On(at), city) : new Place(On(Cities["Brussels"]), null);
        }

        static Point On(Point place)
        {
            Vector ground = Camera.Ground(place.X, place.Y);
            if (Camera.IsBefore(ground) && Room.Contains(Camera.See(ground))) return Camera.See(ground);
            Vector way = Camera.Towards(ground);
            double wide = ((way.X > 0 ? Edge.Right : Edge.Left) - Camera.Middle.X) / way.X, high = ((way.Y > 0 ? Edge.Bottom : Edge.Top) - Camera.Middle.Y) / way.Y;
            return Camera.Round(Camera.Middle + way * Math.Min(wide, high));
        }

        /// <summary>Moves a place away from others if there is no room for a label between them. Labels are wide, so that needs more room to the side.</summary>
        public static Point Beside(Point place, double apart, params Point[] others)
        {
            // Away from one can be closer to the other, so it takes a few steps.
            for (int i = 0; i < 10; i++)
                foreach (Point o in others)
                {
                    Vector away = place - o;
                    if (away.Length < 1) away = new Vector(1, 0);
                    double free = new Vector(away.X / 1.6, away.Y).Length;
                    if (free >= apart) continue;
                    Point there = o + away * (apart / free);
                    place = Camera.Round(new Point(Math.Max(Room.Left, Math.Min(Room.Right, there.X)), Math.Max(Room.Top, Math.Min(Room.Bottom, there.Y))));
                }
            return place;
        }
    }
}
