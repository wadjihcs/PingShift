using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Instruments
{
    /// <summary>A ring around the knob. While Skippr connects a part of it turns, and when it is on the ring is closed.</summary>
    class Ring : FrameworkElement
    {
        static readonly DependencyProperty ShareProperty = DependencyProperty.Register("Share", typeof(double), typeof(Ring), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        readonly double radius, round;
        readonly SolidColorBrush brush = new SolidColorBrush(Draw.Colour("#4A4E5B"));
        readonly Pen line;
        readonly RotateTransform turn = new RotateTransform(0, Dial.Middle.X, Dial.Middle.Y);
        bool turning;

        /// <summary>round: how many seconds it takes to turn once. Below 0 it turns anticlockwise.</summary>
        public Ring(double radius, double width, double round)
        {
            this.radius = radius;
            this.round = round;
            line = new Pen(brush, width);
            RenderTransform = turn;
            Opacity = 0;
            IsHitTestVisible = false;
        }

        /// <summary>share: how much of the circle there is, from 0 to 1.</summary>
        public void Show(double share, string colour, bool turns)
        {
            this.Glide(ShareProperty, share, 0.7, Motion.Move);
            this.Glide(OpacityProperty, share > 0 ? 1 : 0, 0.25, Motion.Ease);
            brush.Tint(colour, 0.3);
            if (turns == turning) return;
            turning = turns;
            // It goes on from where it is, and it stops there, too.
            double now = turn.Angle;
            turn.BeginAnimation(RotateTransform.AngleProperty, turns ? new DoubleAnimation(now, now + 360 * Math.Sign(round), TimeSpan.FromSeconds(Math.Abs(round))) { RepeatBehavior = RepeatBehavior.Forever } : null);
            turn.Angle = now;
        }

        protected override void OnRender(DrawingContext c)
        {
            double share = (double)GetValue(ShareProperty), end = share * 2 * Math.PI;
            if (share >= 0.9999) c.DrawEllipse(null, line, Dial.Middle, radius, radius);
            if (share <= 0.0001 || share >= 0.9999) return;
            var arc = new StreamGeometry();
            using (StreamGeometryContext g = arc.Open())
            {
                g.BeginFigure(Dial.Middle + new Vector(0, -radius), false, false);
                g.ArcTo(Dial.Middle + new Vector(Math.Sin(end), -Math.Cos(end)) * radius, new Size(radius, radius), 0, share > 0.5, SweepDirection.Clockwise, true, false);
            }
            c.DrawGeometry(null, line, arc.Frozen());
        }
    }
}
