using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Skippr.Domain;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>The time of every route as a bar, from the fastest to the slowest. The ones in use are blue.</summary>
    class RouteChart : Canvas
    {
        const int Usual = 20;                   // how many empty tracks there are while nothing is measured
        const double Wide = 662, High = 196, Left = 46, Bar = 21, Spread = 40, Label = 80;
        readonly Theme theme;
        readonly List<RouteBar> bars = new List<RouteBar>();
        readonly List<TextBlock> numbers = new List<TextBlock>();
        List<Route> routes = new List<Route>();
        RouteScale scale;
        double pitch;
        int pointed = -1;

        public RouteChart(Theme theme)
        {
            this.theme = theme;
            Width = Wide;
            Height = 218;
            Background = Brushes.Transparent;   // the mouse counts between the bars too
            Show(routes);
        }

        /// <summary>Shows these routes, or empty tracks if there are none.</summary>
        public void Show(List<Route> measured)
        {
            bool came = routes.Count == 0;
            routes = measured;
            int count = measured.Count > 0 ? measured.Count : bars.Count > 0 ? bars.Count : Usual;
            if (count != bars.Count) Place(count);
            Scale(new RouteScale(measured.Max(r => r.Time) ?? 0));
            for (int i = 0; i < count; i++)
            {
                Route r = i < measured.Count ? measured[i] : new Route();
                bars[i].Show((r.Time ?? 0) / scale.Top, r.Used, i * 0.018);
                bars[i].Mark(i < measured.Count && r.Time == null, r.Google);
                // While the numbers fade away they stay what they were.
                if (i < measured.Count) numbers[i].Text = r.Time == null ? "No answer" : r.Time.Value.ToString("0");
            }
            Write(came ? 0.3 : 0);
        }

        /// <summary>All times in words, for a screen reader.</summary>
        public string InWords
        {
            get { return string.Join(", ", routes.Select(r => (r.Time == null ? "no answer" : Wording.Ms(r.Time.Value)) + (r.Used ? " in use" : "") + (r.Google ? " through Google" : ""))); }
        }

        void Place(int count)
        {
            Children.Clear();
            bars.Clear();
            numbers.Clear();
            pitch = Math.Min(Spread, (Wide - Left - Bar) / Math.Max(1, count - 1));
            for (int i = 0; i < count; i++)
            {
                var bar = new RouteBar(Math.Min(Bar, pitch * 0.67), High);
                var number = new Number { FontSize = 14, Width = Label, TextAlignment = TextAlignment.Center, Opacity = 0 };
                SetLeft(bar, Left + i * pitch);
                SetLeft(number, Left + i * pitch + bar.Width / 2 - Label / 2);
                SetTop(number, 200.5);
                bars.Add(bar);
                numbers.Add(number);
                Children.Add(bar);
                Children.Add(number);
            }
            scale = null;
        }

        void Scale(RouteScale next)
        {
            if (scale != null && scale.Top == next.Top) return;
            scale = next;
            double small = scale.Step / 5;
            Geometry ruler = Draw.Shape(string.Concat(Enumerable.Range(0, (int)Math.Ceiling(scale.Top / small)).Select(i => string.Format(Draw.Dot, "M0 {0}h5", High - 0.5 - i * small / scale.Top * High))));
            foreach (RouteBar bar in bars) bar.Ruler = ruler;
            InvalidateVisual();
        }

        // Writes the numbers that there is room for.
        void Write(double delay)
        {
            List<double> centres = bars.Select((b, i) => i * pitch).ToList(), widths = numbers.Select(n => Draw.Measure(theme.Text, n.Text, 14, false, Brushes.White).Width).ToList();
            HashSet<int> chosen = RouteNumbers.Choose(routes, centres, widths, pointed);
            for (int i = 0; i < numbers.Count; i++)
            {
                numbers[i].Foreground = theme.Paint(i == pointed ? Tone.White : Tone.Quiet);
                double to = chosen.Contains(i) ? 1 : 0;
                if (!to.Equals(numbers[i].Tag)) numbers[i].Glide(OpacityProperty, to, IsVisible ? 0.3 : 0, Motion.Ease, IsVisible && to == 1 ? delay : 0);
                numbers[i].Tag = to;
            }
        }

        /// <summary>A time under a bar. A screen reader skips it, because InWords has all of them, and a hidden one can be old.</summary>
        class Number : TextBlock
        {
            protected override AutomationPeer OnCreateAutomationPeer() { return null; }
        }

        void Point(int bar)
        {
            if (bar == pointed) return;
            pointed = bar;
            Write(0);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            double at = (e.GetPosition(this).X - Left) / pitch;
            Point(at >= 0 && at < routes.Count ? (int)at : -1);
        }

        protected override void OnMouseLeave(MouseEventArgs e) { Point(-1); }

        protected override AutomationPeer OnCreateAutomationPeer() { return new FrameworkElementAutomationPeer(this); }

        protected override void OnRender(DrawingContext c)
        {
            base.OnRender(c);
            foreach (double ms in scale.Lines)
            {
                double y = High - 1 - ms / scale.Top * High;
                c.DrawRectangle(theme.Paint(Tone.Gun), null, new Rect(43, y, Wide - 43, 1));
                c.Words(theme.Text, ms.ToString("0") + (ms == scale.Lines.Last() ? " ms" : ""), 0, y + 3, 12, false, theme.Paint(Tone.Quiet));
            }
        }
    }
}
