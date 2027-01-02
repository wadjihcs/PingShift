using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>How one place of the lag test stands. Worst is the one that the answer is about.</summary>
    enum Stop { Waiting, Measuring, Done, Slow, Worst }

    /// <summary>The stops of the lag test with the line between them, and the line from the worst one to the answer.</summary>
    class TestTrack : FrameworkElement
    {
        /// <summary>How high the row of one place is.</summary>
        public const double Row = 58;
        const double Size = 20, Large = 1.35, Middle = 10, Answer = 288;
        static readonly Pen Lead = Draw.Line("#C4C8D2", 1.5);
        Stop[] stops = new Stop[0];

        public TestTrack()
        {
            HorizontalAlignment = HorizontalAlignment.Left;
            IsHitTestVisible = false;
        }

        /// <summary>One stop for each place.</summary>
        public Stop[] Stops
        {
            set
            {
                if (stops.SequenceEqual(value)) return;
                stops = value;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext c)
        {
            for (int i = 1; i < stops.Length; i++) c.DrawRectangle(Draw.Paint("#4A4E5B"), null, new Rect(Middle - 2, i * Row - 20, 4, 40));
            int worst = Array.IndexOf(stops, Stop.Worst);
            double y = worst * Row + Row / 2;
            if (worst >= 0) c.DrawGeometry(null, Lead, Draw.Shape("M-2 {0}H-9L-19 {1}V{2}L-9 {3}H0", y, y + 10, Answer - 10, Answer));
            for (int i = 0; i < stops.Length; i++) One(c, stops[i], i * Row + Row / 2);
        }

        static void One(DrawingContext c, Stop stop, double y)
        {
            double half = (stop == Stop.Worst ? Large : 1) * Size / 2, hole = half * 0.3;
            string colour = stop == Stop.Waiting ? "#4A4E5B" : stop == Stop.Done ? "#6B7080" : "#F1F3F9";
            c.DrawGeometry(Draw.Paint(colour), null, Draw.Cut(new Rect(Middle - half, y - half, 2 * half, 2 * half), half * 0.4));
            c.DrawRectangle(Draw.Paint("#06070B"), null, new Rect(Middle - hole, y - hole, 2 * hole, 2 * hole));
        }
    }
}
