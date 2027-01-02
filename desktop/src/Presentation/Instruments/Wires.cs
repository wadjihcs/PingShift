using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The lines that are cut into the silver, from the dial to the screen and to the display. Blue runs through them where Skippr works.</summary>
    class Wires : Canvas
    {
        const string Dark = "#2A2D36", Blue = "#1A1AF5", ToDisplay = "M56 268H45L30 283V462L52 484", ToScreen = "M309 258H358";
        readonly Path screen = Current(ToScreen, 49), display = Current(ToDisplay, 242.4);
        readonly SolidColorBrush pins = new SolidColorBrush(Draw.Colour(Dark));
        bool on, carrying;

        public Wires()
        {
            Children.Add(new Etching(c =>
            {
                foreach (string line in new[] { ToDisplay, ToScreen, "M57 244H42L23 263V596", "M309 250H334L344 240H358", "M309 266H334L344 276H358" }) c.Groove(Draw.Shape(line));
                c.DrawRectangle(Draw.Paint(Dark), null, new Rect(19.5, 596, 7, 7));
            }));
            Children.Add(screen);
            Children.Add(display);
            Children.Add(new Etching(c => { for (int i = 0; i < 3; i++) c.DrawRectangle(pins, null, new Rect(357, 236 + 18 * i, 8, 8)); }));
        }

        /// <summary>works: blue from the dial to the screen. carries: blue from the dial to the display.</summary>
        public void Show(bool works, bool carries)
        {
            if (works != on)
            {
                Run(screen, works);
                pins.Tint(works ? Blue : Dark, 0.3, 0.3);
            }
            if (carries != carrying) Run(display, carries);
            on = works;
            carrying = carries;
        }

        // A line that draws itself is one dash as long as the line, which is pushed out of the gap before it. Dashes count in line widths.
        static Path Current(string line, double length)
        {
            double dash = length / 3;
            return new Path { Data = Draw.Shape(line), Stroke = Draw.Paint(Blue), StrokeThickness = 3, StrokeDashArray = new DoubleCollection { dash, dash + 1 }, StrokeDashOffset = dash + 0.5, IsHitTestVisible = false };
        }

        static void Run(Path line, bool full) { line.Glide(Shape.StrokeDashOffsetProperty, full ? 0 : line.StrokeDashArray[0] + 0.5, 0.5, Motion.Move); }
    }
}
