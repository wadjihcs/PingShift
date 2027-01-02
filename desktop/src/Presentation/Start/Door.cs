using System.Linq;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The black ground and the line across it. The line grows out of the flat rings, gets a step, and then the ground opens along it.</summary>
    class Door
    {
        /// <summary>The height of the line, and how far each half moves.</summary>
        public const double Level = 350, Way = 400;
        public static readonly Size Size = new Size(1120, 716);
        static readonly Rect Whole = new Rect(Size);
        static readonly Point[] Step = Steel.Draw.Corners(-20, 0, 330, 0, 352, -22, 768, -22, 790, 0, 1140, 0);
        static readonly Geometry Body = Steel.Draw.Polygon(Steel.Draw.Corners(30, 0, 356, 0, 370, 14, 1090, 14, 1120, 44, 1120, 566, 1106, 580, 1106, 672, 1080, 698, 64, 698, 0, 634, 0, 30));
        static readonly Pen Edge = Ink.Line(Ink.Lit, 4);
        readonly Plan plan;

        public Door(Plan plan) { this.plan = plan; }

        /// <summary>How far each half has moved.</summary>
        public double Gap(double time) { return Way * Curves.Both(plan.Open.At(time)); }

        /// <summary>How much of the line's step is there, from 0 to 1.</summary>
        public double Bend(double time) { return Curves.Both(new Span(plan.Open.From - 0.3, plan.Open.From).At(time)); }

        /// <summary>Covers the window. The corners outside the machine get the colour behind it, so nothing of the window shows before the door is there.</summary>
        public void Ground(DrawingContext c, double time)
        {
            double gap = Gap(time);
            if (gap == 0) { Shut(c); return; }
            Geometry above = Half(Level - gap, -20 - Way), below = Half(Level + gap, Size.Height + 20 + Way);
            c.PushClip(new RectangleGeometry(Whole));
            Halves(c, Ink.Page, above, below);
            c.PushClip(Body);
            Halves(c, Ink.Black, above, below);
            c.Pop();
            c.Pop();
        }

        /// <summary>The ground while the door is shut.</summary>
        public static void Shut(DrawingContext c)
        {
            c.DrawRectangle(Ink.Page, null, Whole);
            c.DrawGeometry(Ink.Black, null, Body);
        }

        static void Halves(DrawingContext c, Brush colour, Geometry above, Geometry below)
        {
            c.DrawGeometry(colour, null, above);
            c.DrawGeometry(colour, null, below);
        }

        static Geometry Half(double edge, double end) { return Steel.Draw.Polygon(Moved(edge).Concat(new[] { new Point(Step.Last().X, end), new Point(Step[0].X, end) }).ToList()); }

        /// <summary>The opening between the two halves.</summary>
        public Geometry Opening(double time) { return Steel.Draw.Polygon(Moved(Level - Gap(time)).Concat(Moved(Level + Gap(time)).Reverse()).ToList()); }

        static Point[] Moved(double y, double bend = 1) { return Step.Select(p => new Point(p.X, y + p.Y * bend)).ToArray(); }

        public void Line(DrawingContext c, double time)
        {
            double grown = plan.Line.At(time), gap = Gap(time), bend = Bend(time);
            if (grown == 0) return;
            if (gap > 0)
            {
                c.PushClip(Body);
                foreach (double y in new[] { Level - gap, Level + gap }) c.DrawGeometry(null, Edge, Open(Moved(y)));
                c.Pop();
                return;
            }
            var pen = new Pen(Ink.Fill(Metal.Mix(Ink.White, Ink.Lit, grown)), 2 + 2 * grown).Frozen();
            // It starts as wide as the largest ring.
            double half = 178 * 1.12 + (620 - 178 * 1.12) * grown * grown * (3 - 2 * grown), middle = Size.Width / 2;
            if (bend > 0) c.DrawGeometry(null, pen, Open(Moved(Level, bend)));
            else c.DrawLine(pen, new Point(middle - half, Level), new Point(middle + half, Level));
        }

        static Geometry Open(Point[] line)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(line[0], false, false);
                c.PolyLineTo(line.Skip(1).ToList(), true, false);
            }
            return g.Frozen();
        }
    }
}
