using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>The line that fills the room behind a page's title. It starts with a square and ends with ticks.</summary>
    public class TitleLine : FrameworkElement
    {
        const int Ticks = 11;
        const double Gap = 6;
        static readonly Brush Square = Draw.Paint("#6B7080"), Long = Draw.Paint("#3A3E4B"), Tick = Draw.Paint("#565B69");

        public TitleLine() { Height = 9; }

        protected override void OnRender(DrawingContext c)
        {
            double end = ActualWidth - Ticks * Gap + Gap - 1;
            if (end < 20) return;
            c.DrawRectangle(Square, null, new Rect(0, 2, 5, 5));
            c.DrawRectangle(Long, null, new Rect(5, 4, end - 11, 1));
            for (int i = 0; i < Ticks; i++) c.DrawRectangle(Tick, null, new Rect(end + i * Gap, 0, 1, 9));
        }
    }

    /// <summary>The silver part of a switch, which slides.</summary>
    public class SwitchThumb : FrameworkElement
    {
        static readonly Point[] Shape = Draw.Corners(5, 0, 34, 0, 34, 23, 29, 28, 0, 28, 0, 5);

        public SwitchThumb()
        {
            Width = 34;
            Height = 28;
        }

        protected override void OnRender(DrawingContext c)
        {
            c.DrawGeometry(Metal.Silver(new Rect(0, 0, Width, Height)), null, Draw.Polygon(Shape));
            c.Edges(Shape, new Bevel(2, "#5C616D", "#FCFDFF"));
        }
    }

    /// <summary>Four short lines beside something that can be moved.</summary>
    public class Grip : FrameworkElement
    {
        public Grip()
        {
            Width = 13;
            Height = 19;
        }

        protected override void OnRender(DrawingContext c) { for (int i = 0; i < 4; i++) c.DrawRectangle(Draw.Paint("#565B69"), null, new Rect(0, i * 6, 13, 1)); }
    }
}
