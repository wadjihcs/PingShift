using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The silver knob in the dial, with the word that says what a press does. While Skippr is on, a lid covers it.</summary>
    class Knob : Canvas
    {
        const double Lid = 71, Silver = 66;
        readonly SolidColorBrush ring = new SolidColorBrush(Draw.Colour("#1A1AF5")), cover = new SolidColorBrush(Draw.Colour("#1A1AF5")), ink = new SolidColorBrush(Draw.Colour("#14161D"));
        readonly Etching lid, shine;
        readonly ScaleTransform push = new ScaleTransform(1, 1, Dial.Middle.X, Dial.Middle.Y);
        readonly TextBlock word;

        public Knob()
        {
            RenderTransform = push;
            word = new TextBlock { Width = 2 * Dial.Middle.X, TextAlignment = TextAlignment.Center, FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = ink };
            SetTop(word, 115.1);
            Children.Add(Dial.Disc(Metal.Rim(Dial.Around(75)), 75));
            Children.Add(Dial.Disc(ring, Lid));
            Children.Add(Dial.Disc(Metal.Silver(Dial.Around(Silver)), Silver));
            Children.Add(Dial.Disc(Metal.Grain, Silver));
            Children.Add(lid = Dial.Disc(cover, Lid));
            Children.Add(shine = Dial.Disc(Brushes.White, Lid));
            Children.Add(new Etching(DrawLines));
            Children.Add(word);
            lid.Opacity = shine.Opacity = 0;
        }

        static void DrawLines(DrawingContext c)
        {
            Pen line = Draw.Line("#000000", 1, 0.2);
            c.DrawEllipse(null, line, Dial.Middle, 58, 58);
            foreach (Vector way in new[] { 45.0, 135, 225, 315 }.Select(Dial.Way)) c.DrawLine(line, Dial.Middle + way * 58, Dial.Middle + way * 67);
            c.DrawGeometry(Draw.Paint("#000000", 0.3), null, Draw.Shape("M121 56h10l-5 6z"));
        }

        /// <summary>colour: of the lid, or null if it is open. idle: a press does nothing now.</summary>
        public void Show(string text, string colour, string letters, bool idle)
        {
            word.Text = text;
            ink.Tint(letters, 0.2);
            if (colour != null) cover.Tint(colour, 0.25);
            // Under the lid it has the same colour, or it would shine through at the edge.
            ring.Tint(idle ? "#6B7080" : colour ?? "#1A1AF5", 0.25);
            lid.Glide(OpacityProperty, colour == null ? 0 : 1, 0.25, Motion.Ease);
        }

        /// <summary>It gives way under the finger.</summary>
        public bool Pressed
        {
            set
            {
                push.Glide(ScaleTransform.ScaleXProperty, value ? 0.965 : 1, 0.14, Motion.Out);
                push.Glide(ScaleTransform.ScaleYProperty, value ? 0.965 : 1, 0.14, Motion.Out);
            }
        }

        /// <summary>A little more light while the mouse is on it. It turns Skippr's blue into the one that buttons have under the mouse.</summary>
        public bool Hovered { set { shine.Glide(OpacityProperty, value ? 0.12 : 0, 0.15, Motion.Ease); } }
    }
}
