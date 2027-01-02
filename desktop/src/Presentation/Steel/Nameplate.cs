using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>The top of a silver plate: the name, four slots, a ruler above them and an engraved line below.</summary>
    public class Nameplate : FrameworkElement
    {
        // All of it is measured for a name as high as on the large window.
        const double Usual = 34;
        static readonly Pen Edge = Draw.Line("#FFFFFF", 1, 0.7);

        /// <summary>How high the letters of the name are.</summary>
        public double Letter { get; set; }

        public Nameplate() { Letter = Usual; }

        double Scale { get { return Letter / Usual; } }

        protected override Size MeasureOverride(Size room) { return new Size(0, System.Math.Round(88 * Scale)); }

        protected override void OnRender(DrawingContext c)
        {
            double k = Scale, w = ActualWidth, side = 19 * k, top = 19 * k;
            if (w < 92 * k) return;         // for a moment while it opens, a window is that small
            c.Groove(Draw.Ticks(68 * k, 3, (int)((w - 92 * k) / 6) + 1, 6, 3, 5));
            Slots(c, w - 15 * k, top);
            c.Groove(Draw.Shape("M0 {0}H{1}l{2} {3}H{4}", 87 * k, System.Math.Round(w * 0.535), 18 * k, -18 * k, w));
            c.PushTransform(new MatrixTransform(Letter / 100, 0, 0, Letter / 100, side, top));
            c.Word("SKIPPR", Draw.Paint("#14161D"));
            c.Pop();
        }

        // The light comes from the left, so it falls on the right edge of each slot.
        void Slots(DrawingContext c, double right, double top)
        {
            double k = Scale, lean = 6.8 * k, wide = 8 * k, bottom = top + Letter;
            for (int i = 0; i < 4; i++)
            {
                double x = right - lean - wide - 16 * k * i;
                c.DrawGeometry(Draw.Paint("#2A2D36"), null, Draw.Polygon(Draw.Corners(x, bottom, x + lean, top, x + lean + wide, top, x + wide, bottom)));
                c.DrawLine(Edge, new Point(x + wide, bottom + 0.8), new Point(x + wide + lean, top + 0.8));
            }
        }
    }
}
