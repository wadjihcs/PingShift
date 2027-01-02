using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Start
{
    /// <summary>A strip of a torn picture: where it is, how far it slipped to the side, and by its chance (0 to 1) what else happens to it.</summary>
    struct Strip
    {
        public double Top, Height, Moved, Chance;
    }

    /// <summary>Tears pictures the way a bad connection does: strips slip sideways and solid blocks cover parts. The same seed always gives the same pieces.</summary>
    static class Tearing
    {
        static readonly double[] Heights = { 10, 20, 30, 50, 70, 100 }, BlockWidths = { 20, 40, 40, 60, 100 }, BlockHeights = { 10, 10, 10, 10, 20 };

        /// <summary>A number from 0 to 1 that looks random.</summary>
        public static double Chance(double seed, double which)
        {
            double x = Math.Sin(seed * 127.1 + which * 311.7) * 43758.5453;
            return x - Math.Floor(x);
        }

        static double Pick(double[] from, double seed, double which) { return from[(int)(Chance(seed, which) * from.Length)]; }

        /// <summary>A step to either side, as large as force at most, in whole units.</summary>
        static double Jump(double seed, double which, double force, double unit) { return Math.Floor((Chance(seed, which) * 2 - 1) * force / unit + 0.5); }

        public static IEnumerable<Strip> Strips(double seed, double force, double top, double height)
        {
            double still = force > 200 ? 0.22 : 0.32, y = 0;
            for (int i = 0; y < height; i++)
            {
                double chance = Chance(seed + 0.37, i), tall = Math.Min(height - y, Pick(Heights, seed, i));
                yield return new Strip { Top = top + y, Height = tall, Chance = chance, Moved = chance < still ? 0 : Jump(seed + 0.71, i, force, 5) * 5 };
                y += tall;
            }
        }

        /// <summary>Solid blocks on a grid of 20 by 10.</summary>
        public static void Blocks(this DrawingContext c, double seed, double force, Rect area, params Brush[] colours)
        {
            for (int i = 0; i < force / 20; i++)
            {
                double x = Math.Floor(Chance(seed + 0.43, i) * area.Width / 20) * 20, y = Math.Floor(Chance(seed + 0.59, i) * area.Height / 10) * 10;
                Brush colour = colours[(int)(Chance(seed + 0.17, i) * colours.Length)];
                c.DrawRectangle(colour, null, new Rect(area.X + x, area.Y + y, Pick(BlockWidths, seed + 0.83, i), Pick(BlockHeights, seed + 0.91, i)));
            }
        }

        /// <summary>Puts a picture down in strips. Some of them are smeared: a narrow column of the picture is pulled wide.</summary>
        public static void Torn(this DrawingContext c, Drawing picture, Lag lag, Size size)
        {
            const double Wide = 660, Column = 5;
            double left = (size.Width - Wide) / 2;
            // While it hangs, the whole picture also jumps up or down at times.
            double roll = lag.Hangs && Chance(lag.Seed, 0.5) > 0.6 ? Jump(lag.Seed, 0.7, lag.Force, 70) * 10 : 0;
            foreach (Strip s in Strips(lag.Seed, lag.Force, 0, size.Height))
            {
                bool smeared = s.Chance > 0.9;
                double scale = smeared ? Wide / Column : 1, from = smeared ? size.Width / 2 - 200 + Chance(lag.Seed, s.Top) * 400 : 0, to = s.Moved + (smeared ? left : 0);
                c.PushClip(new RectangleGeometry(new Rect(to, s.Top + roll, smeared ? Wide : size.Width, s.Height)));
                c.PushTransform(new MatrixTransform(scale, 0, 0, 1, to - from * scale, roll));
                c.DrawDrawing(picture);
                c.Pop();
                c.Pop();
            }
        }
    }
}
