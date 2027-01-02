using System;

namespace Skippr.Presentation.Start
{
    /// <summary>Where the rings and the number are at one moment.</summary>
    class Moment
    {
        public readonly double Time, Kick, Burst, Angle, Tip, Flat, Scale;
        /// <summary>How far the loading seems to be, from 0 to 1.</summary>
        public readonly double Share;
        /// <summary>Whether Skippr has taken over.</summary>
        public readonly bool Blue;
        public readonly Lag Lag;

        public Moment(Plan plan, double time)
        {
            Time = time;
            Lag = plan.LagAt(time);
            Blue = time >= plan.Kick.From;
            Kick = plan.Kick.At(time);
            Burst = Curves.Out(Kick);
            Angle = 2.4 * Lag.Progress + (Blue ? 4.2 * Burst + 1.1 * (time - plan.Kick.From) : 0);
            Tip = plan.Tip.At(time);
            Flat = Math.Max(0, 1 - 2 * Curves.Both(Curves.Cut(1.24 * Tip - 0.18)));
            Scale = 1.12 * (Blue ? 0.93 + 0.07 * Burst + 0.07 * Math.Sin(Math.PI * Kick) * (1 - Kick) : 0.93);
            Share = 0.23 * Lag.Progress + (1 - 0.23 * Lag.Progress) * Burst;
        }
    }
}
