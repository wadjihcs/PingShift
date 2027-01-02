using System;
using System.Collections.Generic;

namespace Skippr.Presentation.Start
{
    /// <summary>The time of the animation. A slow picture makes the animation longer, but it never jumps.</summary>
    class StartClock
    {
        const double LongestStep = 0.05, Hurry = 4;
        readonly Plan plan;
        bool skipped;

        /// <summary>The second it is at.</summary>
        public double Time { get; private set; }

        public StartClock(Plan plan, bool onlyTheEnd = false)
        {
            this.plan = plan;
            if (onlyTheEnd) Time = plan.Open.From;
        }

        public bool Over { get { return Time >= plan.Open.To; } }

        /// <summary>Goes on by the real time since the last picture.</summary>
        public void Pass(double seconds)
        {
            double step = Math.Min(LongestStep, Math.Max(0, seconds));
            Time = skipped && Time < plan.Rise.From ? Math.Min(plan.Rise.From, Time + Hurry * step) : Math.Min(plan.Open.To, Time + step);
        }

        /// <summary>Leaves out the lag, and hurries until the name rises. The name and the door are always shown.</summary>
        public void Skip()
        {
            skipped = true;
            Time = Math.Max(Time, plan.Kick.From);
        }
    }

    /// <summary>
    /// What comes before the animation: each heavy moment is drawn once out of sight, because the first time takes longest. It is over when the window behind
    /// is drawn as well and pictures come quickly, so that nothing can hold up what follows.
    /// </summary>
    class WarmUp
    {
        const int Enough = 8;
        const double Quick = 0.034, Patience = 3;
        readonly Queue<double> heavy;
        double waited;
        int quick;

        public WarmUp(IEnumerable<double> heavy) { this.heavy = new Queue<double>(heavy); }

        /// <summary>The next moment to draw, or the first one when all have been drawn.</summary>
        public double Next() { return heavy.Count > 0 ? heavy.Dequeue() : 0; }

        /// <summary>Called for each picture with the time since the last one. Returns whether the animation can begin.</summary>
        public bool Pass(double seconds, bool windowIsDrawn)
        {
            waited += seconds;
            quick = windowIsDrawn && heavy.Count == 0 && seconds < Quick ? quick + 1 : 0;
            return quick >= Enough || waited >= Patience;
        }
    }
}
