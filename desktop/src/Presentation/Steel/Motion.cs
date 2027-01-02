using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Skippr.Presentation.Steel
{
    /// <summary>How things move. Every movement of the window uses one of these three curves.</summary>
    public static class Motion
    {
        /// <summary>Out: fast at first, for what arrives. Move: slow at both ends, for what crosses the screen. Ease: for colours.</summary>
        public static readonly IEasingFunction Out = new Curve(0.16, 1, 0.3, 1), Move = new Curve(0.45, 0, 0.15, 1), Ease = new Curve(0.25, 0.1, 0.25, 1);

        /// <summary>Brings a number from what it is now to "to".</summary>
        public static void Glide(this IAnimatable what, DependencyProperty number, double to, double seconds, IEasingFunction curve, double delay = 0)
        {
            what.BeginAnimation(number, new DoubleAnimation(to, Time(seconds)) { EasingFunction = curve, BeginTime = TimeSpan.FromSeconds(delay) });
        }

        /// <summary>Lets a brush change its colour. It must not be frozen.</summary>
        public static void Tint(this SolidColorBrush brush, string hex, double seconds, double delay = 0)
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Draw.Colour(hex), Time(seconds)) { EasingFunction = Ease, BeginTime = TimeSpan.FromSeconds(delay) });
        }

        static Duration Time(double seconds) { return new Duration(TimeSpan.FromSeconds(seconds)); }
    }

    /// <summary>A movement that goes on until it is stopped. What moved then stays where it is.</summary>
    class Endless
    {
        readonly Animatable what;
        readonly DependencyProperty number;
        AnimationClock clock;

        public Endless(Animatable what, DependencyProperty number)
        {
            this.what = what;
            this.number = number;
        }

        public bool Runs { get { return clock != null; } }

        /// <summary>way: one round of it, or null to stop.</summary>
        public void Run(DoubleAnimation way)
        {
            object now = what.GetValue(number);
            // A clock that is only taken off goes on ticking until Windows tidies up the memory, so it is stopped too.
            if (Runs) clock.Controller.Stop();
            if (way != null) way.RepeatBehavior = RepeatBehavior.Forever;
            clock = way == null ? null : way.CreateClock();
            what.ApplyAnimationClock(number, clock);
            what.SetValue(number, now);
        }
    }

    /// <summary>A curve like CSS' cubic-bezier, which WPF only offers for key frames.</summary>
    class Curve : EasingFunctionBase
    {
        readonly KeySpline spline;

        public Curve(double x1, double y1, double x2, double y2) : this(new KeySpline(x1, y1, x2, y2)) { }

        Curve(KeySpline spline)
        {
            this.spline = spline;
            EasingMode = EasingMode.EaseIn;         // takes the curve as it is
        }

        protected override double EaseInCore(double time) { return spline.GetSplineProgress(time); }
        protected override Freezable CreateInstanceCore() { return new Curve(spline); }
    }
}
