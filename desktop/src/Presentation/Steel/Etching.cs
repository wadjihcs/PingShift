using System;
using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>Something that is drawn by hand and then stays as it is.</summary>
    public class Etching : FrameworkElement
    {
        readonly Action<DrawingContext> draw;

        public Etching(Action<DrawingContext> draw)
        {
            this.draw = draw;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext c) { draw(c); }
    }
}
