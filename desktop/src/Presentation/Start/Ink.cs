using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The colours of the animation. Another thread than the window's draws it, so it can't use the window's store of brushes.</summary>
    static class Ink
    {
        public static readonly Color White = Draw.Colour("#F1F3F9"), Silver = Draw.Colour("#C4C8D2"), Rest = Draw.Colour("#5B6070"), Lit = Draw.Colour("#3350FF");
        public static readonly Brush WhiteFill = Fill(White), LitFill = Fill(Lit), Black = Fill(Draw.Colour("#06070B")), Dark = Fill(Draw.Colour("#14161D")), Page = Fill(Draw.Colour("#0D0E13")),
            Grey = Fill(Draw.Colour("#8E939F")), Gun = Fill(Draw.Colour("#3A3E4B"));

        public static Brush Fill(Color colour, double opacity = 1) { return new SolidColorBrush(colour) { Opacity = opacity }.Frozen(); }
        public static Pen Line(Color colour, double width, double opacity = 1) { return new Pen(Fill(colour, opacity), width).Frozen(); }
    }
}
