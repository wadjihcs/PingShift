using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>What everything drawn by hand needs: brushes, lines and shapes. All of them are frozen, so drawing them again costs little.</summary>
    public static class Draw
    {
        public static readonly CultureInfo Dot = CultureInfo.InvariantCulture;
        static readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();

        public static Color Colour(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        /// <summary>The brush for a colour like #1A1AF5. Only for the window's thread.</summary>
        public static Brush Paint(string hex, double opacity = 1)
        {
            Brush known;
            string name = opacity == 1 ? hex : hex + opacity.ToString(Dot);
            if (brushes.TryGetValue(name, out known)) return known;
            return brushes[name] = new SolidColorBrush(Colour(hex)) { Opacity = opacity }.Frozen();
        }

        public static Pen Line(string hex, double width = 1, double opacity = 1) { return new Pen(Paint(hex, opacity), width).Frozen(); }

        /// <summary>A shape in WPF's path language.</summary>
        public static Geometry Shape(string path) { return Geometry.Parse(path).Frozen(); }

        /// <summary>The same with numbers put in, for example "M{0} {1}h8".</summary>
        public static Geometry Shape(string path, params object[] numbers) { return Shape(string.Format(Dot, path, numbers)); }

        /// <summary>Points from their numbers: x, y, x, y and so on.</summary>
        public static Point[] Corners(params double[] numbers) { return Enumerable.Range(0, numbers.Length / 2).Select(i => new Point(numbers[2 * i], numbers[2 * i + 1])).ToArray(); }

        public static Geometry Polygon(IList<Point> corners)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(corners[0], true, true);
                c.PolyLineTo(corners.Skip(1).ToList(), true, false);
            }
            return g.Frozen();
        }

        /// <summary>The shape of buttons, cards and bars: a rectangle without its top left and bottom right corner.</summary>
        public static Geometry Cut(Rect r, double corner)
        {
            return Polygon(Corners(r.X + corner, r.Y, r.Right, r.Y, r.Right, r.Bottom - corner, r.Right - corner, r.Bottom, r.X, r.Bottom, r.X, r.Y + corner));
        }

        /// <summary>A row of ticks. Every fifth, or whatever "every" says, is long.</summary>
        public static Geometry Ticks(double x, double y, int count, double gap, double height, double tall, int every = 5)
        {
            return Shape(string.Concat(Enumerable.Range(0, count).Select(i => string.Format(Dot, "M{0} {1}v{2}", x + i * gap, y, i % every == 0 ? tall : height))));
        }

        /// <summary>A text whose baseline lies on y. side: -1 starts at x, 0 is centred on it and 1 ends there.</summary>
        public static void Words(this DrawingContext c, FontFamily font, string text, double x, double y, double size, bool strong, Brush colour, int side = -1)
        {
            FormattedText words = Measure(font, text, size, strong, colour);
            c.DrawText(words, new Point(x - (side + 1) * words.Width / 2, y - words.Baseline));
        }

        public static FormattedText Measure(FontFamily font, string text, double size, bool strong, Brush colour)
        {
            var face = new Typeface(font, FontStyles.Normal, strong ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            return new FormattedText(text, Dot, FlowDirection.LeftToRight, face, size, colour, 1.5);
        }

        public static T Frozen<T>(this T what) where T : Freezable
        {
            what.Freeze();
            return what;
        }
    }
}
