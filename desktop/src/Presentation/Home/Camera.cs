using System;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>How the map is looked at: from the south and above, with north turned to the right. docs/design/steel/steel.py draws the land the same way.</summary>
    static class Camera
    {
        const double Turn = 38 * Math.PI / 180, Steep = 50 * Math.PI / 180, Far = 60, Zoom = 1560;
        /// <summary>How high the top of the land is above the sea.</summary>
        const double Land = 0.6;
        const double Longitude = 8.2, Latitude = 44.6;
        /// <summary>The point of the map that the camera looks at.</summary>
        public static readonly Point Middle = new Point(396, 272);

        /// <summary>A place on the ground. Its parts are to the right and into the distance, in degrees.</summary>
        public static Vector Ground(double longitude, double latitude)
        {
            double east = longitude - Longitude, north = Up(latitude) - Up(Latitude);
            return new Vector(east * Math.Cos(Turn) + north * Math.Sin(Turn), north * Math.Cos(Turn) - east * Math.Sin(Turn));
        }

        // Mercator's projection, in degrees.
        static double Up(double latitude) { return Math.Log(Math.Tan(Math.PI / 4 + latitude * Math.PI / 360)) * 180 / Math.PI; }

        static double Distance(Vector ground) { return Far + ground.Y * Math.Cos(Steep) - Land * Math.Sin(Steep); }

        /// <summary>Whether a place lies before the camera and not behind it.</summary>
        public static bool IsBefore(Vector ground) { return Distance(ground) > 1; }

        public static Point See(Vector ground)
        {
            double near = Zoom / Distance(ground);
            return Round(new Point(Middle.X + ground.X * near, Middle.Y - (ground.Y * Math.Sin(Steep) + Land * Math.Cos(Steep)) * near));
        }

        /// <summary>The place on the ground that is seen at a point of the map.</summary>
        public static Vector Under(Point seen)
        {
            double up = Middle.Y - seen.Y;
            double away = (up * (Far - Land * Math.Sin(Steep)) - Zoom * Land * Math.Cos(Steep)) / (Zoom * Math.Sin(Steep) - up * Math.Cos(Steep));
            return new Vector((seen.X - Middle.X) * Distance(new Vector(0, away)) / Zoom, away);
        }

        /// <summary>In which direction of the map a place lies, however far away it is.</summary>
        public static Vector Towards(Vector ground) { return new Vector(ground.X, -ground.Y * Math.Sin(Steep)); }

        /// <summary>The map is drawn in tenths of a px.</summary>
        public static Point Round(Point p) { return new Point(Math.Round(p.X, 1), Math.Round(p.Y, 1)); }
    }
}
