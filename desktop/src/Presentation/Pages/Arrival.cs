using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>How the content of a page comes in when the page is opened: one piece after the other, from a little to the side or from below.</summary>
    static class Arrival
    {
        const double Seconds = 0.32;

        /// <summary>x and y: where each piece starts, seen from its place. step: how much later each one comes than the one before.</summary>
        public static void Come(this IEnumerable<UIElement> pieces, double x, double y, double delay, double step)
        {
            foreach (UIElement piece in pieces)
            {
                var way = new TranslateTransform(x, y);
                piece.RenderTransform = way;
                piece.BeginAnimation(UIElement.OpacityProperty, null);      // the end of the last arrival would still hold it
                piece.Opacity = 0;
                piece.Glide(UIElement.OpacityProperty, 1, Seconds, Motion.Out, delay);
                way.Glide(TranslateTransform.XProperty, 0, Seconds, Motion.Out, delay);
                way.Glide(TranslateTransform.YProperty, 0, Seconds, Motion.Out, delay);
                delay += step;
            }
        }

        /// <summary>The rows of a page come from the side that the page came from.</summary>
        public static void ComeAsRows(this IEnumerable<UIElement> rows, bool forward) { rows.Come(forward ? 36 : -36, 0, 0.19, 0.035); }
    }
}
