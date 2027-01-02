using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Skippr.Presentation.Home
{
    /// <summary>The name of a place in two lines. Its first baseline starts at a point, or ends there if it is on the left.</summary>
    class Name
    {
        /// <summary>From the first baseline to the second.</summary>
        public const double Line = 17;
        public readonly Point At;
        public readonly bool Left;
        public readonly Rect Box;

        Name(Point mark, double x, double y, double width)
        {
            At = mark + new Vector(x, y);
            Left = x < 0;
            Box = new Rect(At.X - (Left ? width : 0), At.Y - 12, width, 33);
        }

        /// <summary>Beside its mark, below it and above it. "reach" is how far the mark goes to each side.</summary>
        public static Name[] Around(Point mark, double width, double reach)
        {
            double below = reach + 20, above = -reach - 25;
            return new[]
            {
                new Name(mark, 22, 0, width), new Name(mark, -22, 0, width), new Name(mark, -4, below, width), new Name(mark, 4, below, width),
                new Name(mark, 4, above, width), new Name(mark, -4, above, width),
                new Name(mark, 22, -14, width), new Name(mark, -22, -14, width), new Name(mark, 22, 12, width), new Name(mark, -22, 12, width)
            };
        }
    }

    /// <summary>A small time beside a road. It is centred on a point of its baseline and leans with the road.</summary>
    class Caption
    {
        // Wide enough for three digits.
        const double Width = 40, Below = 19.8, Above = 14, Height = 9;
        public readonly Point At;
        public readonly double Angle;
        /// <summary>What it covers.</summary>
        public readonly Rect[] Boxes;

        Caption(Road road, double at, bool above)
        {
            int i = road.After(at);
            Vector along = road.Corners[i] - road.Corners[i - 1];
            along.Normalize();
            if (along.X < -0.01) along = -along;            // so that the words don't stand on their heads
            bool upright = System.Math.Abs(along.X) < 0.01;
            if (upright) along = new Vector(1, 0);
            Vector down = new Vector(-along.Y, along.X);
            // Beside a road that runs up or down, the words stay level.
            Vector aside = upright ? new Vector((above ? -1 : 1) * (Width / 2 + 8), Height / 2) : down * (above ? -Above : Below);
            At = Camera.Round(road.Spot(at) + aside);
            Angle = Vector.AngleBetween(new Vector(1, 0), along);
            Point middle = At - down * (Height / 2);
            Boxes = Angle == 0 ? new[] { new Rect(At.X - Width / 2, At.Y - Height, Width, Height) }
                : new[] { -15.0, -5, 5, 15 }.Select(far => middle + along * far).Select(p => new Rect(p.X - Height / 2, p.Y - Height / 2, Height, Height)).ToArray();
        }

        public int Faults(Room room) { return Boxes.Sum(b => room.Faults(b)); }

        /// <summary>On both sides of a road, at these distances from its start.</summary>
        public static IEnumerable<Caption> Beside(Road road, IEnumerable<double> places, bool above)
        {
            return places.SelectMany(at => new[] { new Caption(road, at, above), new Caption(road, at, !above) });
        }
    }
}
