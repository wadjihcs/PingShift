using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Home
{
    /// <summary>The signs on the map: marks for places, labels on the routes and rings around the PC.</summary>
    static class Signs
    {
        const string Ground = "#06070B";
        static readonly Pen Edge = Draw.Line(Ground, 4), ChipEdge = Draw.Line(Ground, 3), Bend = Draw.Line("#9CA1AF", 1.5), BlueBend = Draw.Line("#1A1AF5", 2), Aimed = Draw.Line("#3350FF", 2);
        static readonly Brush Black = Draw.Paint(Ground), White = Draw.Paint("#F1F3F9"), Silver = Draw.Paint("#C4C8D2");

        /// <summary>A place: a plate with a dot in it.</summary>
        public static void Mark(this DrawingContext c, Point at, Brush plate, Brush dot)
        {
            Geometry shape = Draw.Shape("M{0} {1}h20l4 4v20h-20l-4 -4z", at.X - 12, at.Y - 12);
            c.DrawGeometry(null, Edge, shape);
            c.DrawGeometry(plate, null, shape);
            c.DrawRectangle(dot, null, Around(at, 8));
        }

        /// <summary>What a place is called, and where it is if that is known.</summary>
        public static void Title(this DrawingContext c, FontFamily font, Name name, string title, string place)
        {
            int side = name.Left ? 1 : -1;
            c.Words(font, title, name.At.X, name.At.Y, 16, true, White, side);
            if (place != null) c.Words(font, place, name.At.X, name.At.Y + Name.Line, 14, false, Silver, side);
        }

        /// <summary>How wide such a name is.</summary>
        public static double Width(FontFamily font, string title, string place)
        {
            return Math.Max(Draw.Measure(font, title, 16, true, White).Width, place == null ? 0 : Draw.Measure(font, place, 14, false, Silver).Width);
        }

        /// <summary>The small squares where a route bends.</summary>
        public static void Bends(this DrawingContext c, IEnumerable<Point> corners, bool blue)
        {
            foreach (Point p in corners) c.DrawRectangle(blue ? White : Black, blue ? BlueBend : Bend, Around(p, blue ? 8 : 7));
        }

        /// <summary>A label on a route. "where" gives its middle when it is this wide.</summary>
        public static void Chip(this DrawingContext c, FontFamily font, string words, Func<double, Point> where, Brush plate, Brush colour)
        {
            double width = Math.Max(Plan.ChipWidth, Math.Ceiling(Draw.Measure(font, words, 16, true, colour).Width) + 18);
            Point middle = where(width);
            Geometry shape = Draw.Shape("M{0} {1}h{2}l6 6v22h-{2}l-6 -6z", middle.X - width / 2, middle.Y - Plan.ChipHeight / 2, width - 6);
            c.DrawGeometry(null, ChipEdge, shape);
            c.DrawGeometry(plate, null, shape);
            c.Words(font, words, middle.X, middle.Y + 6, 16, true, colour, 0);
        }

        public static void Beside(this DrawingContext c, FontFamily font, string words, Caption where, Brush colour)
        {
            if (where == null) return;
            c.PushTransform(new RotateTransform(where.Angle, where.At.X, where.At.Y));
            c.Words(font, words, where.At.X, where.At.Y, 12, false, colour, 0);
            c.Pop();
        }

        /// <summary>Four corners around the server that carries the game.</summary>
        public static void Aim(this DrawingContext c, Point at)
        {
            foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 }) c.DrawGeometry(null, Aimed, Draw.Shape("M{0} {1}v{2}h{3}", at.X + x * 18, at.Y + y * 10, y * 8, x * -8));
        }

        /// <summary>Circles on the ground around a place. They show how the map lies.</summary>
        public static void Rings(this DrawingContext c, Point middle, Pen line)
        {
            Vector ground = Camera.Under(middle);
            foreach (int wide in new[] { 3, 6, 9, 12, 15, 18 })
                c.DrawGeometry(null, line, Draw.Polygon(Enumerable.Range(0, 120).Select(i => i * Math.PI / 60).Select(a => Camera.See(ground + wide * new Vector(Math.Cos(a), Math.Sin(a)))).ToArray()));
        }

        static Rect Around(Point p, double size) { return new Rect(p.X - size / 2, p.Y - size / 2, size, size); }
    }
}
