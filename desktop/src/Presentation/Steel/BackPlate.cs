using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>The blue plate behind a small window. While Skippr is on it looks out at the right and the bottom, like the large window's.</summary>
    public class BackPlate : FrameworkElement
    {
        /// <summary>How far it looks out. The plate in front of it has to leave this room.</summary>
        public const double Out = 10;
        const double Hidden = -Out - 2, Cut = 30;
        readonly TranslateTransform place = new TranslateTransform(Hidden, Hidden);
        bool on;

        public BackPlate()
        {
            IsHitTestVisible = false;
            RenderTransform = place;
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (value == on) return;
                on = value;
                place.Glide(TranslateTransform.XProperty, on ? 0 : Hidden, 0.5, Motion.Out);
                place.Glide(TranslateTransform.YProperty, on ? 0 : Hidden, 0.5, Motion.Out);
            }
        }

        protected override void OnRender(DrawingContext c)
        {
            double w = ActualWidth, h = ActualHeight, left = w * 0.5, top = h * 0.72;
            c.DrawGeometry(Draw.Paint("#1A1AF5"), null, Draw.Polygon(Draw.Corners(w - Out - 2, top, w, top + Out + 2, w, h - Cut, w - Cut, h, left + Out + 2, h, left, h - Out - 2)));
        }
    }
}
