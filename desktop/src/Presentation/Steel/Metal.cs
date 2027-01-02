using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Skippr.Presentation.Steel
{
    /// <summary>How a plate's edge catches the light, which comes from the top left.</summary>
    public struct Bevel
    {
        public double Wide;
        public Color Dark, Light;
        /// <summary>A hole has its bright edges where a plate has the dark ones.</summary>
        public bool Sunken;

        public Bevel(double wide, string dark, string light, bool sunken = false)
        {
            Wide = wide;
            Dark = Draw.Colour(dark);
            Light = Draw.Colour(light);
            Sunken = sunken;
        }
    }

    /// <summary>The material of the window: plates with slanted edges, cut from silver or dark steel, and what is engraved in them.</summary>
    public static class Metal
    {
        const int Tile = 128;
        static readonly Brush Outline = Draw.Paint("#050609");
        static readonly Pen OutlineLine = Draw.Line("#050609", 2), GrooveDark = Draw.Line("#3A3E49", 1.2), GrooveLight = Draw.Line("#FFFFFF", 1, 0.55);

        /// <summary>The roughness of the metal. It lies over a plate's colour.</summary>
        public static readonly Brush Grain = MakeGrain();

        public static Brush Silver(Rect box) { return Slope(box, 0.25, 1, "#DADDE5", 0.55, "#BDC1CC", "#A4A9B5"); }
        public static Brush Gun(Rect box) { return Slope(box, 0, 1, "#363943", 0.5, "#2A2C35", "#1D1F26"); }
        public static Brush Tray(Rect box) { return Slope(box, 0, 1, "#4C515E", 0.5, "#40444F", "#33363F"); }
        /// <summary>The edge of something round that is sunk in.</summary>
        public static Brush Well(Rect box) { return Slope(box, 1, 1, "#5A5F6C", 0.5, "#A4A9B5", "#F3F5FA"); }
        /// <summary>The edge of something round that stands out.</summary>
        public static Brush Rim(Rect box) { return Slope(box, 1, 1, "#FAFBFE", 0.5, "#B2B7C2", "#5E636F"); }

        /// <summary>A gradient from the box's top left to the part of it that x and y say. Its stripes lean with the box, as on a stretched picture.</summary>
        public static Brush Slope(Rect box, double x, double y, string from, double half, string middle, string to)
        {
            double square = x * x + y * y;
            var along = new Vector(x / box.Width / square, y / box.Height / square);
            var slope = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = box.TopLeft, EndPoint = box.TopLeft + along / along.LengthSquared };
            slope.GradientStops.Add(new GradientStop(Draw.Colour(from), 0));
            slope.GradientStops.Add(new GradientStop(Draw.Colour(middle), half));
            slope.GradientStops.Add(new GradientStop(Draw.Colour(to), 1));
            return slope.Frozen();
        }

        /// <summary>The corners moved inwards, or outwards if "by" is below 0. They have to go round clockwise.</summary>
        public static Point[] Inset(IList<Point> corners, double by)
        {
            int n = corners.Count;
            return corners.Select((b, i) =>
            {
                Vector into = Inwards(corners[(i + n - 1) % n], b), away = Inwards(b, corners[(i + 1) % n]);
                return b + (into + away) * (by / (1 + into * away));
            }).ToArray();
        }

        static Vector Inwards(Point a, Point b)
        {
            Vector d = b - a;
            d.Normalize();
            return new Vector(-d.Y, d.X);
        }

        /// <summary>A whole plate: its outline, its surface, the slanted edges and the grain.</summary>
        public static void Plate(this DrawingContext c, IList<Point> corners, Func<Rect, Brush> surface, Bevel edge)
        {
            Geometry shape = Draw.Polygon(corners);
            c.DrawGeometry(Outline, OutlineLine, shape);
            c.DrawGeometry(surface(shape.Bounds), null, shape);
            c.Edges(corners, edge);
            c.DrawGeometry(Grain, null, Draw.Polygon(Inset(corners, edge.Wide)));
        }

        /// <summary>The slanted edges inside a shape. Each one has the brightness that its direction gives it.</summary>
        public static void Edges(this DrawingContext c, IList<Point> corners, Bevel edge)
        {
            Point[] inner = Inset(corners, edge.Wide);
            for (int i = 0; i < corners.Count; i++)
            {
                int next = (i + 1) % corners.Count;
                Vector along = corners[next] - corners[i];
                double lit = (along.X * 0.89 - along.Y * 0.45) / along.Length * (edge.Sunken ? -1 : 1);
                Brush colour = new SolidColorBrush(Mix(edge.Dark, edge.Light, (lit + 1) / 2)).Frozen();
                // The thin line closes the gap that would show between two edges.
                c.DrawGeometry(colour, new Pen(colour, 0.4).Frozen(), Draw.Polygon(new[] { corners[i], corners[next], inner[next], inner[i] }));
            }
        }

        public static Color Mix(Color a, Color b, double share)
        {
            Func<byte, byte, byte> mix = (x, y) => (byte)Math.Round(x + (y - x) * share);
            return Color.FromRgb(mix(a.R, b.R), mix(a.G, b.G), mix(a.B, b.B));
        }

        /// <summary>A line that is cut into the silver.</summary>
        public static void Groove(this DrawingContext c, Geometry line)
        {
            c.PushTransform(new TranslateTransform(0.8, 1.2));
            c.DrawGeometry(null, GrooveLight, line);
            c.Pop();
            c.DrawGeometry(null, GrooveDark, line);
        }

        public static void Screw(this DrawingContext c, double x, double y, double turned)
        {
            var middle = new Point();
            c.PushTransform(new TranslateTransform(x, y));
            c.PushTransform(new RotateTransform(turned));
            c.DrawEllipse(Well(new Rect(-9.5, -9.5, 19, 19)), null, middle, 9.5, 9.5);
            c.DrawEllipse(Draw.Paint("#14161D"), null, middle, 8, 8);
            c.DrawEllipse(Rim(new Rect(-6.5, -6.5, 13, 13)), null, middle, 6.5, 6.5);
            c.DrawLine(Draw.Line("#14161D", 2.2), new Point(-4.5, 0), new Point(4.5, 0));
            c.Pop();
            c.Pop();
        }

        // Black and white dots, all of them faint. The same seed gives the same metal each time.
        static Brush MakeGrain()
        {
            var chance = new Random(7);
            var pixels = new byte[Tile * Tile * 4];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double spread = Math.Sqrt(-2 * Math.Log(1 - chance.NextDouble())) * Math.Cos(2 * Math.PI * chance.NextDouble()) * 0.055;
                byte strength = (byte)(Math.Min(0.16, Math.Abs(spread)) * 255), light = chance.Next(2) == 0 ? (byte)0 : strength;
                pixels[i] = pixels[i + 1] = pixels[i + 2] = light;      // in this format a colour is already multiplied with its strength
                pixels[i + 3] = strength;
            }
            BitmapSource tile = BitmapSource.Create(Tile, Tile, 96, 96, PixelFormats.Pbgra32, null, pixels, Tile * 4).Frozen();
            return new ImageBrush(tile) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, Tile, Tile) }.Frozen();
        }
    }
}
