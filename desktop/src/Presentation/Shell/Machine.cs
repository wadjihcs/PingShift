using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Skippr.Presentation.Steel;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>The metal that the window consists of. Only the blue plates behind it move, when Skippr is turned on or off.</summary>
    class Machine : Canvas
    {
        public const double Wide = 1120, High = 716;
        /// <summary>Where the silver plate and the dark body end.</summary>
        static readonly Point[] Body = Outlines.Body, Face = Outlines.Face,
            Tray = Draw.Corners(374, 604, 592, 604, 608, 588, 1092, 588, 1094, 590, 1094, 662, 1070, 686, 382, 686, 366, 670, 366, 612),
            Glass = Draw.Corners(376, 62, 1082, 62, 1108, 88, 1108, 561, 1097, 572, 602, 572, 586, 588, 374, 588, 366, 580, 366, 351, 382, 335, 382, 197, 366, 181, 366, 72);
        static readonly Geometry Behind = Draw.Shape("M608 690H1076L1098 668V580H1106L1120 594V678L1086 712H630Z");

        /// <summary>The opening for the pages, and its shape from its own top left corner.</summary>
        public static readonly Rect Screen = Draw.Polygon(Glass).Bounds;
        public static readonly Geometry Opening = Draw.Polygon(Glass.Select(p => p - (Vector)Screen.TopLeft).ToArray());

        /// <summary>The window's outline while the blue plates are out. Without them it ends a little earlier, but a window that changes its shape would flicker.</summary>
        public static readonly Geometry Outline = new CombinedGeometry(GeometryCombineMode.Union, Draw.Polygon(Body), Behind).GetFlattenedPathGeometry().Frozen();

        readonly Etching name = new Etching(DrawName);
        readonly TranslateTransform plates = new TranslateTransform(-15, -15);
        bool on;

        public Machine(IAssets assets)
        {
            string barcode;
            using (var file = new StreamReader(assets.Open("barcode.txt"))) barcode = file.ReadToEnd();
            Width = Wide;
            Height = High;
            IsHitTestVisible = false;
            Children.Add(new Etching(c => c.DrawGeometry(Draw.Paint("#1A1AF5"), null, Behind)) { RenderTransform = plates });
            Children.Add(new Etching(DrawBody));
            var shadow = new Canvas { Clip = Draw.Polygon(Body), Opacity = 0.7 };
            shadow.Children.Add(new Etching(c => c.DrawGeometry(Brushes.Black, null, Draw.Polygon(Face)))
            {
                RenderTransform = new TranslateTransform(9, 7), Effect = new BlurEffect { Radius = 21, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality }
            });
            Children.Add(shadow);
            Children.Add(new Etching(DrawFace));
            Children.Add(name);
            Children.Add(new Etching(c => DrawDetails(c, barcode)));
        }

        /// <summary>Whether the blue plates look out behind the window.</summary>
        public bool On
        {
            set
            {
                if (value == on) return;
                on = value;
                plates.Glide(TranslateTransform.XProperty, on ? 0 : -15, 0.5, Motion.Out);
                plates.Glide(TranslateTransform.YProperty, on ? 0 : -15, 0.5, Motion.Out);
            }
        }

        /// <summary>Whether the plate shows its name. The start animation brings the name there, so until then the plate has none.</summary>
        public bool Named { set { name.Visibility = value ? Visibility.Visible : Visibility.Hidden; } }

        static void DrawBody(DrawingContext c)
        {
            c.Plate(Body, Metal.Gun, new Bevel(3, "#0E0F13", "#626775"));
            Point[] frame = Metal.Inset(Glass, -5);
            c.DrawGeometry(Draw.Paint("#06070B"), null, Draw.Polygon(frame));
            c.Edges(frame, new Bevel(5, "#08090C", "#5C616E", true));
            c.Plate(Tray, Metal.Tray, new Bevel(3, "#181A20", "#848A99"));
        }

        static void DrawFace(DrawingContext c)
        {
            c.Plate(Face, Metal.Silver, new Bevel(7, "#545965", "#FFFFFF"));
            c.Groove(Draw.Shape("M15 104H196L214 86H349"));
            c.Groove(Draw.Ticks(78, 20, 43, 6, 4, 7));
            Slots(c, 272, 16, 70, 34, 6.8, 8, "#2A2D36", Draw.Line("#FFFFFF", 1, 0.7), 0.8);
            c.Screw(74, 150, 45);
            c.Screw(290, 150, -45);
            c.Screw(74, 366, -45);
            c.Screw(290, 366, 45);
        }

        static void DrawName(DrawingContext c)
        {
            c.PushTransform(new MatrixTransform(0.34, 0, 0, 0.34, 36, 36));
            c.Word("SKIPPR", Draw.Paint("#14161D"));
            c.Pop();
        }

        static void DrawDetails(DrawingContext c, string barcode)
        {
            c.DrawGeometry(Draw.Paint("#6B7080"), null, Draw.Shape(barcode));
            Slots(c, 1032, 13, 660, 46, 9.2, 7, "#0B0C10", Draw.Line("#8A8F9C", 1, 0.6), 0);
            c.DrawGeometry(null, Draw.Line("#A4A9B5", 1, 0.8), Draw.Ticks(400, 609, 31, 5.97, 3, 6, 6));
            foreach (double x in new double[] { 766, 918 })
            {
                c.DrawLine(Draw.Line("#1D1F26"), new Point(x, 614), new Point(x, 662));
                c.DrawLine(Draw.Line("#8A8F9C", 1, 0.5), new Point(x + 1, 614), new Point(x + 1, 662));
                c.DrawRectangle(Draw.Paint("#1D1F26"), null, new Rect(x - 2, 660, 5, 5));
            }
            for (double x = 640; x < 1044; x += 12) c.DrawRectangle(Draw.Paint("#06070B"), null, new Rect(x, 690.5, 4, 4));
        }

        // Four slanted slots that stand on y. Light falls on the right edge of each.
        static void Slots(DrawingContext c, double x, double apart, double y, double high, double lean, double wide, string hole, Pen light, double lower)
        {
            for (int i = 0; i < 4; i++, x += apart)
            {
                c.DrawGeometry(Draw.Paint(hole), null, Draw.Polygon(Draw.Corners(x, y, x + lean, y - high, x + lean + wide, y - high, x + wide, y)));
                c.DrawLine(light, new Point(x + wide, y + lower), new Point(x + wide + lean, y + lower - high));
            }
        }
    }
}
