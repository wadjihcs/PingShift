using System;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The name. Every letter shoots up out of the line, higher than it is, two hits tear it, and when the door opens it flies to its place on the silver plate.</summary>
    class Name
    {
        /// <summary>Its size on the line, and its size, left edge and foot on the plate.</summary>
        const double Large = 1.9, Small = 0.34, Left = 36, Foot = 70;
        static readonly Geometry Plate = Steel.Draw.Polygon(Steel.Draw.Corners(34, 10, 340, 10, 354, 24, 354, 186, 370, 202, 370, 330, 354, 346, 354, 688, 68, 688, 10, 630, 10, 34));
        /// <summary>The part of the plate that the name ends in.</summary>
        static readonly Rect Inner = new Rect(34, 24, 306, 162);
        readonly Glyphs glyphs;
        readonly Plan plan;
        readonly Door door;
        readonly double width;

        public Name(Glyphs glyphs, Plan plan, Door door)
        {
            this.glyphs = glyphs;
            this.plan = plan;
            this.door = door;
            width = glyphs.Width(Glyphs.Name);
        }

        public void Draw(DrawingContext c, double time)
        {
            if (time <= plan.Rise.From) return;
            double hit = Hit(plan.Hit.At(time));
            Rect box = Box(time);
            // At the end it looks exactly like the plate's own name, so nobody sees when that one takes over.
            bool there = Inner.Contains(box) && box.Top > Door.Level - door.Gap(time);
            if (hit > 0) Torn(c, time, hit);
            else Word(c, time, box, there ? Ink.Dark : Ink.WhiteFill);
            if (there || time <= plan.Open.From) return;
            // White would not be seen on the silver plate, so the part of the name that is over it is dark.
            c.PushClip(Plate);
            c.PushClip(door.Opening(time));
            Word(c, time, box, Ink.Dark);
            c.Pop();
            c.Pop();
        }

        // How hard the name is torn: a hard hit that gets weaker, a moment of calm, and a second smaller one before it holds.
        static double Hit(double over)
        {
            if (over <= 0 || over >= 0.9) return 0;
            return over < 0.5 ? 170 * (1 - over) : over < 0.64 ? 0 : 60 * (1 - over) + 12;
        }

        // Where the name stands until the door opens.
        double Ground(double time) { return Door.Level - 2 - 36 * door.Bend(time); }

        // Where the finished name is: on the line, on its way, or on the plate.
        Rect Box(double time)
        {
            double fly = Curves.Both(new Span(plan.Open.From - 0.02, plan.Open.To).At(time)), size = Large + (Small - Large) * fly;
            double start = (Door.Size.Width - width * Large) / 2, foot = Ground(time) + (Foot - Ground(time)) * fly;
            return new Rect(start + (Left - start) * fly, foot - 100 * size, width * size, 100 * size);
        }

        void Word(DrawingContext c, double time, Rect box, Brush colour)
        {
            double size = box.Height / 100, x = box.X;
            for (int i = 0; i < Glyphs.Name.Length; i++)
            {
                char letter = Glyphs.Name[i];
                double up = Curves.Cut((plan.Rise.At(time) - 0.056 * i) / 0.72), tall = size * Curves.Out(up) * (1 + 0.7 * Math.Sin(Math.PI * up) * (1 - up));
                if (tall > 0)
                {
                    c.PushTransform(new MatrixTransform(size, 0, 0, tall, x, box.Bottom - 100 * tall));
                    c.DrawGeometry(colour, null, glyphs[letter]);
                    c.Pop();
                }
                x += glyphs.Step(letter) * size;
            }
        }

        void Torn(DrawingContext c, double time, double hit)
        {
            const double Height = 250;
            double seed = 3 + Math.Floor((time - plan.Hit.From) / 0.042), top = Math.Floor(Ground(time) + 0.5) - Height, middle = Door.Size.Width / 2;
            foreach (Strip s in Tearing.Strips(seed, hit, top, Height))
            {
                double stretch = s.Chance > 0.78 ? 1 + Tearing.Chance(seed + 0.3, s.Top) * hit / 220 : 1;
                // The strips overlap a little, or thin lines would show between them.
                c.PushClip(new RectangleGeometry(new Rect(0, s.Top, Door.Size.Width, s.Height + 0.6)));
                c.PushTransform(new MatrixTransform(stretch, 0, 0, 1, middle + s.Moved - middle * stretch, 0));
                Word(c, time, Box(time), s.Moved != 0 && s.Chance > 0.74 && s.Height < 60 ? Ink.LitFill : Ink.WhiteFill);
                c.Pop();
                c.Pop();
            }
            c.Blocks(seed + 0.31, 0.45 * hit, new Rect(60, top, 960, 240), Ink.WhiteFill, Ink.LitFill, Ink.Black, Ink.Black);
        }
    }
}
