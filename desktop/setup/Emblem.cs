using System.Windows;
using System.Windows.Controls;
using Skippr.Presentation.Instruments;
using Skippr.Presentation.Steel;

namespace Skippr.Setup
{
    enum Look { Waiting, Working, Installed, Removed }

    /// <summary>The app's dial as a picture: still, turning while the installer works, blue when Skippr is there and grey when it is gone.</summary>
    class Emblem : Canvas
    {
        const string White = "#F1F3F9", Lit = "#3350FF", Dark = "#14161D", Rest = "#3B3F4B";
        const double Letter = 62;
        readonly Lights ticks = new Lights(60, i => i % 15 == 0 ? new Rect(124.8, 12, 2.4, 14) : new Rect(124.8, 15, 2.4, 9), Rest);
        readonly Ring outer = new Ring(94, 1.5, 2.6), inner = new Ring(87, 3, -1.6);
        readonly Knob knob = new Knob();
        readonly Lettering letter = new Lettering { Text = "S", Height = Letter };

        public Emblem()
        {
            Width = Height = 2 * Dial.Middle.X;
            SetLeft(letter, Dial.Middle.X - Letters.Places("S")[1] * Letter / 200);
            SetTop(letter, Dial.Middle.Y - Letter / 2);
            foreach (UIElement part in new UIElement[] { new Etching(DrawScrews), Dial.Disc(Metal.Well(Dial.Around(125)), 125), Dial.Disc(Draw.Paint("#06070B"), 118), ticks, outer, inner, knob, letter }) Children.Add(part);
        }

        static void DrawScrews(System.Windows.Media.DrawingContext c)
        {
            c.Screw(18, 18, 45);
            c.Screw(234, 18, -45);
            c.Screw(18, 234, -45);
            c.Screw(234, 234, 45);
        }

        public void Show(Look look)
        {
            bool working = look == Look.Working, there = look == Look.Installed;
            string ring = there ? Lit : White;
            double share = there ? 1 : working ? 0.55 : 0;
            ticks.Show(i => there ? Lit : working ? White : Rest, working ? 0.024 : 0);
            outer.Show(share, ring, working);
            inner.Show(share, ring, working);
            knob.Show("", there ? "#1A1AF5" : null, Dark, look == Look.Removed);
            letter.Fill = Draw.Paint(there ? White : Dark);
        }
    }
}
