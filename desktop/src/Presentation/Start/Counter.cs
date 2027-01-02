using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>What is in and around the rings: twenty squares, one for each route, the two arcs, and the number or the I in the middle.</summary>
    class Counter
    {
        const int Routes = 20;
        const double Arc = 124;
        readonly Glyphs glyphs;
        readonly bool counts;
        readonly Drawing installing;

        public Counter(Glyphs glyphs, bool counts, FontFamily font)
        {
            this.glyphs = glyphs;
            this.counts = counts;
            var words = new DrawingGroup();
            using (DrawingContext c = words.Open()) c.Words(font, "Installing", 0, 284, 18, false, Ink.Fill(Ink.Silver), 0);
            installing = words.Frozen();
        }

        public void Draw(DrawingContext c, Moment now)
        {
            if (now.Flat <= 0) return;
            double spread = Curves.Out(new Span(0, 0.25).At(now.Time));
            Squares(c, now, spread);
            Marks(c, now, spread);
            Arcs(c, now);
            Middle(c, now);
            if (!counts) return;
            c.PushOpacity(now.Flat);
            c.DrawDrawing(installing);
            c.Pop();
        }

        // At the kick they shoot outwards one after the other, turn blue, and draw a line behind them.
        static void Squares(DrawingContext c, Moment now, double spread)
        {
            double far = Math.Sin(Math.PI * Math.Sqrt(now.Kick)), radius = 198 + 24 * (1 - spread) + 30 * (1 - now.Flat) + 34 * far;
            Brush lit = Ink.Fill(now.Blue ? Ink.Lit : Ink.White, now.Flat), rest = Ink.Fill(Ink.Rest, now.Flat);
            Pen streak = Ink.Line(Ink.Lit, 3, now.Flat);
            for (int i = 0; i < Routes; i++)
            {
                Vector away = Direction(2 * Math.PI * i / Routes - Math.PI / 2 + 0.1 * now.Angle);
                bool on = now.Blue ? now.Burst > i / 22.0 : now.Share >= (i + 1) / (double)Routes;
                double half = (on ? 3.6 : 2.4) * spread;
                var middle = new Point() + away * radius;
                c.DrawRectangle(on ? lit : rest, null, new Rect(middle.X - half, middle.Y - half, 2 * half, 2 * half));
                if (now.Blue && on && far > 0.02) c.DrawLine(streak, middle - away * (74 * far), middle);
            }
        }

        static void Marks(DrawingContext c, Moment now, double spread)
        {
            Pen thin = Ink.Line(Ink.White, 1, 0.5 * now.Flat);
            for (int i = 0; i < 4; i++)
            {
                Vector along = Direction(Math.PI / 4 + i * Math.PI / 2 + 0.3 * now.Angle);
                c.DrawLine(thin, new Point() + along * 106, new Point() + along * (106 + 34 * spread));
            }
        }

        // The normal route is white and dashed, as on the map. Skippr's is a solid blue one.
        void Arcs(DrawingContext c, Moment now)
        {
            if (now.Burst < 1)
            {
                var dashed = new Pen(Ink.Fill(Ink.White, now.Flat * (1 - now.Burst)), 5) { DashStyle = new DashStyle(new[] { 11 / 5.0, 8 / 5.0 }, 0), DashCap = PenLineCap.Flat };
                c.DrawGeometry(null, dashed.Frozen(), Round(counts ? 0.23 * now.Lag.Progress + 0.05 : 0.5 * now.Lag.Progress));
            }
            if (now.Blue) c.DrawGeometry(null, Ink.Line(Ink.Lit, 6 + 8 * (1 - now.Burst), now.Flat), Round(now.Share));
        }

        /// <summary>A part of the circle, clockwise from the top.</summary>
        static Geometry Round(double share)
        {
            var g = new StreamGeometry();
            int steps = Math.Max(2, (int)Math.Ceiling(share * 2 * Math.PI * 40));
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(0, -Arc), false, false);
                for (int i = 1; i <= steps; i++) c.LineTo(new Point() + Direction(2 * Math.PI * share * i / steps - Math.PI / 2) * Arc, true, true);
            }
            return g.Frozen();
        }

        static Vector Direction(double angle) { return new Vector(Math.Cos(angle), Math.Sin(angle)); }

        // It falls flat together with the rings.
        void Middle(DrawingContext c, Moment now)
        {
            string text = counts ? Garbled(Math.Floor(100 * now.Share + 0.5).ToString("0"), now.Lag) : "I";
            double size = counts ? 0.56 : 0.62, x = -glyphs.Width(text) / 2;
            c.PushTransform(new ScaleTransform(size, size * now.Flat * Curves.Out(new Span(0, 0.12).At(now.Time))));
            foreach (char letter in text)
            {
                c.PushTransform(new TranslateTransform(x, -50));
                c.DrawGeometry(Ink.WhiteFill, null, glyphs[letter]);
                c.Pop();
                x += glyphs.Step(letter);
            }
            c.Pop();
        }

        // While it hangs, some digits are wrong ones.
        static string Garbled(string number, Lag lag)
        {
            if (!lag.Hangs) return number;
            return new string(number.Select((digit, i) => Tearing.Chance(lag.Seed + 0.66, i) > 0.7 ? (char)('0' + (int)(Tearing.Chance(lag.Seed + 0.77, i) * 10)) : digit).ToArray());
        }
    }
}
