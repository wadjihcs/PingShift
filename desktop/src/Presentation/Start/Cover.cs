using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace Skippr.Presentation.Start
{
    /// <summary>What lies over the window while the animation plays. It takes every click, also where the door is open already.</summary>
    class Cover : FrameworkElement
    {
        Visual picture;
        bool shut;

        public Cover()
        {
            Width = Door.Size.Width;
            Height = Door.Size.Height;
            ClipToBounds = true;
            Cursor = Cursors.Hand;
            Visibility = Visibility.Collapsed;
            WindowChrome.SetIsHitTestVisibleInChrome(this, true);       // a click on the title bar counts too
        }

        /// <summary>Where the animation appears.</summary>
        public Visual Picture
        {
            set
            {
                if (picture != null) RemoveVisualChild(picture);
                picture = value;
                if (picture != null) AddVisualChild(picture);
            }
        }

        /// <summary>Whether it hides the window by itself, which it does until the animation has its first picture.</summary>
        public bool Shut
        {
            set
            {
                shut = value;
                InvalidateVisual();
            }
        }

        protected override int VisualChildrenCount { get { return picture == null ? 0 : 1; } }
        protected override Visual GetVisualChild(int index) { return picture; }

        protected override void OnRender(DrawingContext c)
        {
            if (shut) Door.Shut(c);
            else c.DrawRectangle(Brushes.Transparent, null, new Rect(Door.Size));
        }
    }
}
