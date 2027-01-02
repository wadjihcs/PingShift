using System;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The five rings. They draw themselves, turn, and tip over one after the other until all of them lie flat in one line.</summary>
    static class Rings
    {
        const int Steps = 96;
        /// <summary>How far away the eye is. A nearer part of a tipped ring is larger.</summary>
        const double Eye = 900;

        class Ring
        {
            public double Radius, Width, Light, Turn, Flip;
            public Pen Front;
        }

        static readonly Ring[] All = { Make(178, 1, 0.35, 1, 1), Make(166, 3.5, 0.95, -1, -1), Make(152, 1, 0.3, 0.7, 1), Make(92, 3.5, 0.8, 1, -1), Make(80, 1, 0.4, -1.2, 1) };

        static Ring Make(double radius, double width, double light, double turn, double flip)
        {
            return new Ring { Radius = radius, Width = width, Light = light, Turn = turn, Flip = flip, Front = Ink.Line(Ink.White, width, light) };
        }

        public static void Draw(DrawingContext c, Moment now)
        {
            double grow = (0.22 + 0.6 * now.Lag.Progress) * (1 - now.Burst) + now.Burst;
            for (int i = 0; i < All.Length; i++)
            {
                double drawn = Curves.Cut(1.3 * grow - 0.075 * i * (1 - now.Burst));
                if (drawn > 0) Draw(c, All[i], All[i].Turn * now.Angle - Math.PI / 2 + i, drawn, Curves.Both(Curves.Cut(1.24 * now.Tip - 0.06 * i)));
            }
        }

        static void Draw(DrawingContext c, Ring ring, double from, double drawn, double tipped)
        {
            double length = Math.Sign(ring.Turn) * drawn * (0.88 + 0.12 * tipped) * Math.PI * 2, over = tipped * Math.PI / 2, around = ring.Flip * tipped * Math.PI;
            double cosOver = Math.Cos(over), sinOver = Math.Sin(over), cosAround = Math.Cos(around), sinAround = Math.Sin(around);
            var front = new StreamGeometry();
            var back = new StreamGeometry();
            using (StreamGeometryContext f = front.Open())
            using (StreamGeometryContext b = back.Open())
            {
                StreamGeometryContext open = null;
                var last = new Point();
                double lastDepth = 0;
                for (int n = 0; n <= Steps; n++)
                {
                    double angle = from + length * n / Steps, x = ring.Radius * Math.Cos(angle), y = ring.Radius * Math.Sin(angle), side = -x * sinAround;
                    double depth = y * sinOver + side * cosOver, near = Eye / (Eye - depth);
                    var point = new Point(x * cosAround * near, (y * cosOver - side * sinOver) * near);
                    if (n > 0)
                    {
                        StreamGeometryContext to = lastDepth + depth < -2 ? b : f;
                        if (to != open) to.BeginFigure(last, false, false);
                        to.LineTo(point, true, true);
                        open = to;
                    }
                    last = point;
                    lastDepth = depth;
                }
            }
            c.DrawGeometry(null, ring.Front, front.Frozen());
            if (tipped > 0) c.DrawGeometry(null, Ink.Line(Ink.White, ring.Width, ring.Light * (1 - 0.55 * Math.Min(1, 4 * tipped))), back.Frozen());
        }
    }
}
