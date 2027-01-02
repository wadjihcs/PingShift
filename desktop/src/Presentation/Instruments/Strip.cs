using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Skippr.Presentation.Steel;
using Skippr.UseCases;

namespace Skippr.Presentation.Instruments
{
    /// <summary>A bar for each of League's readings in the last five minutes, the newest last. Blue ones went through Skippr.</summary>
    class Strip : Canvas
    {
        const double Left = 397, Foot = 672, Apart = 6.3, Wide = 4.3, High = 46, Usual = 150, Step = 50;
        const double Seconds = 0.5, Delay = 0.008;
        static readonly Point[] Hole = Draw.Corners(392, 618, 584, 618, 590, 624, 590, 672, 584, 678, 392, 678, 386, 672, 386, 624);
        static readonly DependencyProperty TimeProperty = DependencyProperty.Register("Time", typeof(double), typeof(Strip), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        Tuple<double, bool>[] bars = new Tuple<double, bool>[0];

        public Strip() { Children.Add(new Etching(c => c.Edges(Metal.Inset(Hole, -3), new Bevel(3, "#14161B", "#787E8D", true)))); }

        public void Show(Status s)
        {
            string words = Say(s);
            ToolTip = words;
            AutomationProperties.SetName(this, words);
            Tuple<double, bool>[] now = s.Match == null ? new Tuple<double, bool>[0] : s.Match.Samples.Select((x, i) => Tuple.Create(x.Ping, s.Carried[i] == true)).ToArray();
            if (now.SequenceEqual(bars)) return;
            // The first ones grow. Later a new one comes every ten seconds, beside a game, and is just there.
            if (bars.Length == 0) BeginAnimation(TimeProperty, new DoubleAnimation(0, Seconds + Overview.Readings * Delay, TimeSpan.FromSeconds(Seconds + Overview.Readings * Delay)));
            bars = now;
            InvalidateVisual();
        }

        /// <summary>What it shows, for a screen reader and for who wonders what the colours mean.</summary>
        static string Say(Status s)
        {
            if (s.Match == null) return "Your ping during a match shows here";
            string text = "Your ping, " + Wording.Span(s).ToLowerInvariant() + ": " + Wording.Range(s.Match);
            int carried = s.Carried.Count(c => c == true);
            return carried == 0 ? text : text + ". " + (carried == s.Carried.Length ? "It all" : "The blue part") + " went through Skippr.";
        }

        protected override AutomationPeer OnCreateAutomationPeer() { return new FrameworkElementAutomationPeer(this); }

        protected override void OnRender(DrawingContext c)
        {
            c.DrawGeometry(Draw.Paint("#06070B"), null, Draw.Polygon(Hole));
            double top = bars.Length == 0 ? Usual : Math.Max(Usual, Math.Ceiling(bars.Max(b => b.Item1) / Step) * Step), time = (double)GetValue(TimeProperty);
            for (int i = 0; i < bars.Length; i++)
            {
                double grown = Motion.Out.Ease(Math.Max(0, Math.Min(1, (time - i * Delay) / Seconds))), high = Math.Max(1, High * bars[i].Item1 / top) * grown;
                c.DrawRectangle(Draw.Paint(bars[i].Item2 ? "#3350FF" : "#C4C8D2"), null, new Rect(Left + i * Apart, Foot - high, Wide, high));
            }
        }
    }
}
