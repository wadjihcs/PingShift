using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Instruments
{
    /// <summary>Small marks around the dial that can light up one after the other. Only their colours change, so they are drawn once.</summary>
    class Lights : FrameworkElement
    {
        readonly Geometry[] marks;
        readonly SolidColorBrush[] brushes;
        readonly string[] shown;

        /// <summary>mark: what the mark with this number looks like at 12 o'clock. They are spread evenly, clockwise.</summary>
        public Lights(int count, Func<int, Rect> mark, string colour)
        {
            marks = Enumerable.Range(0, count).Select(i => (Geometry)new RectangleGeometry(mark(i), 0, 0, new RotateTransform(i * 360.0 / count, Dial.Middle.X, Dial.Middle.Y)).Frozen()).ToArray();
            brushes = marks.Select(m => new SolidColorBrush(Draw.Colour(colour))).ToArray();
            shown = marks.Select(m => colour).ToArray();
            IsHitTestVisible = false;
        }

        /// <summary>colour: of the mark with this number. apart: how many seconds later each next one begins.</summary>
        public void Show(Func<int, string> colour, double apart)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                string now = colour(i);
                if (now == shown[i]) continue;
                shown[i] = now;
                brushes[i].Tint(now, 0.2, i * apart);
            }
        }

        protected override void OnRender(DrawingContext c) { for (int i = 0; i < marks.Length; i++) c.DrawGeometry(brushes[i], null, marks[i]); }
    }
}
