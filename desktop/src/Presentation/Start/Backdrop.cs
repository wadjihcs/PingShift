using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Start
{
    /// <summary>
    /// Keeps the window under the animation as one finished picture. Otherwise the graphics card would get the map and all the metal again for each picture of
    /// the animation, although they don't change: measured, that took 19 to 28 ms in place of 6.
    /// </summary>
    class Backdrop
    {
        readonly UIElement window;

        /// <summary>window: what lies under the animation, or null.</summary>
        public Backdrop(UIElement window) { this.window = window; }

        /// <summary>Only when the window has its size, because the picture needs exactly as many pixels.</summary>
        public void Keep()
        {
            PresentationSource source = window == null ? null : PresentationSource.FromVisual(window);
            if (source == null) return;
            double pixels = window.TransformToAncestor(source.RootVisual).TransformBounds(new Rect(0, 0, 1, 1)).Width * source.CompositionTarget.TransformToDevice.M11;
            // With these two, text looks the same in the picture as without it, so nobody sees when it is taken away.
            window.CacheMode = new BitmapCache(pixels) { EnableClearType = true, SnapsToDevicePixels = true };
        }

        public void Drop() { if (window != null) window.CacheMode = null; }
    }
}
