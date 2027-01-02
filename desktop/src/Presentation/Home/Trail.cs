using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Home
{
    /// <summary>
    /// The line of a route. Its dashes run towards the match server. WPF only moves their start then, so nothing has to be drawn again.
    /// </summary>
    class Trail : FrameworkElement
    {
        /// <summary>How much of the route is there, from 0 to 1. It grows out of the PC.</summary>
        static readonly DependencyProperty ShareProperty = DependencyProperty.Register("Share", typeof(double), typeof(Trail), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly IEasingFunction Grow = new CubicEase { EasingMode = EasingMode.EaseOut };

        readonly double width, period, seconds;
        readonly PenLineJoin join;
        readonly Pen bed;
        readonly DashStyle dashes;
        readonly Endless run;
        Road road;
        Pen line;
        bool shown;

        /// <summary>on and off: how long a dash and a gap are. speed: in px a second. bed: what lies under the line, or null.</summary>
        public Trail(double width, double on, double off, double speed, PenLineJoin join, Pen bed)
        {
            this.width = width;
            this.join = join;
            this.bed = bed;
            period = (on + off) / width;        // WPF counts dashes in line widths
            seconds = (on + off) / speed;
            dashes = new DashStyle(new[] { on / width, off / width }, 0);
            run = new Endless(dashes, DashStyle.OffsetProperty);
            IsHitTestVisible = false;
        }

        public Road Road
        {
            set
            {
                road = value;
                InvalidateVisual();
            }
        }

        /// <summary>A line with dashes, or a whole one.</summary>
        public void Look(Brush colour, bool dashed)
        {
            if (line != null && line.Brush == colour && (line.DashStyle == dashes) == dashed) return;
            line = new Pen(colour, width) { LineJoin = join, MiterLimit = 4, DashCap = PenLineCap.Flat, DashStyle = dashed ? dashes : DashStyles.Solid };
            InvalidateVisual();
        }

        /// <summary>Lets the route grow from the PC, or shrink back to it.</summary>
        public void Show(bool there)
        {
            if (there == shown) return;
            shown = there;
            this.Glide(ShareProperty, there ? 1 : 0, there ? 0.8 : 0.35, Grow);
        }

        /// <summary>Whether the dashes run. They stop where they are and go on from there.</summary>
        public bool Running
        {
            set
            {
                if (value == run.Runs) return;
                double at = dashes.Offset % period;
                run.Run(value ? new DoubleAnimation(at, at - period, TimeSpan.FromSeconds(seconds)) : null);
            }
        }

        protected override void OnRender(DrawingContext c)
        {
            double share = (double)GetValue(ShareProperty);
            if (road == null || line == null || share <= 0) return;
            Geometry shape = Shape(share == 1 ? road : road.Part(0, share * road.Long));
            if (bed != null) c.DrawGeometry(null, bed, shape);
            c.DrawGeometry(null, line, shape);
        }

        static Geometry Shape(Road road)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(road.Corners[0], false, false);
                c.PolyLineTo(road.Corners.Skip(1).ToList(), true, false);
            }
            return g.Frozen();
        }
    }
}
