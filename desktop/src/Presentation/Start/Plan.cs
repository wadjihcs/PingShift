using System;

namespace Skippr.Presentation.Start
{
    /// <summary>The curves of the animation. Each one turns a share of the time, 0 to 1, into a share of the way.</summary>
    static class Curves
    {
        public static double Cut(double x) { return Math.Min(1, Math.Max(0, x)); }

        /// <summary>Fast at first, then it settles.</summary>
        public static double Out(double x) { return 1 - Math.Pow(1 - x, 3); }

        /// <summary>Slow at both ends.</summary>
        public static double Both(double x) { return x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(2 - 2 * x, 3) / 2; }
    }

    /// <summary>A part of the animation, from one second to another.</summary>
    struct Span
    {
        public readonly double From, To;

        public Span(double from, double to)
        {
            From = from;
            To = to;
        }

        /// <summary>How much of it is over, from 0 to 1.</summary>
        public double At(double time) { return Curves.Cut((time - From) / (To - From)); }
    }

    /// <summary>One piece of the lag: when it starts, its progress at the start and at the end, and how far it tears the picture. It hangs if both are the same.</summary>
    struct Jerk
    {
        public readonly double Start, From, To, Force;

        public Jerk(double start, double from, double to, double force)
        {
            Start = start;
            From = from;
            To = to;
            Force = force;
        }
    }

    /// <summary>What the lag does at one moment. The seed says which random pieces the picture is in.</summary>
    struct Lag
    {
        public double Progress, Force, Seed;
        public bool Hangs;
    }

    /// <summary>
    /// When what happens, in seconds. It tells what Skippr does: everything lags, Skippr kicks in, and the rest is there in a moment. The rings tip over into
    /// a line, the name rises out of it, and the line opens the window like a door.
    /// </summary>
    class Plan
    {
        /// <summary>How long each torn picture stays, and for how long a jump tears it.</summary>
        const double Still = 0.042, Torn = 0.095, LastTear = 0.045;

        /// <summary>After installing. A number counts to 100.</summary>
        public static readonly Plan Long = new Plan
        {
            Counts = true,
            Lags = new[]
            {
                new Jerk(0, 0.04, 0.24, 0), new Jerk(0.24, 0.1, 0.23, 85), new Jerk(0.41, 0.24, 0.24, 105), new Jerk(0.57, 0.48, 0.62, 105), new Jerk(0.77, 0.35, 0.49, 120), new Jerk(0.96, 0.5, 0.5, 140),
                new Jerk(1.14, 0.75, 0.89, 120), new Jerk(1.35, 0.55, 0.69, 135), new Jerk(1.53, 0.7, 0.7, 170), new Jerk(1.71, 0.93, 0.97, 150), new Jerk(1.82, 0.96, 0.96, 245)
            },
            Kick = new Span(2.05, 2.55), Tip = new Span(2.38, 3.2), Line = new Span(3.04, 3.38), Rise = new Span(3.28, 3.74), Hit = new Span(3.42, 3.77), Open = new Span(3.77, 4.43)
        };

        /// <summary>Every other time. The I of the logo stands in place of the number.</summary>
        public static readonly Plan Short = new Plan
        {
            Lags = new[] { new Jerk(0, 0.1, 0.4, 0), new Jerk(0.12, 0.21, 0.44, 100), new Jerk(0.245, 0.6, 0.7, 125), new Jerk(0.365, 0.7, 0.7, 220) },
            Kick = new Span(0.53, 0.91), Tip = new Span(0.71, 1.27), Line = new Span(1.15, 1.43), Rise = new Span(1.33, 1.73), Hit = new Span(1.44, 1.72), Open = new Span(1.72, 2.33)
        };

        public bool Counts { get; private set; }
        Jerk[] Lags { get; set; }
        /// <summary>Skippr takes over, and everything gets blue and quick.</summary>
        public Span Kick { get; private set; }
        /// <summary>The rings fall flat.</summary>
        public Span Tip { get; private set; }
        /// <summary>The line grows out of them.</summary>
        public Span Line { get; private set; }
        /// <summary>The name shoots up out of the line.</summary>
        public Span Rise { get; private set; }
        /// <summary>The name is hit twice.</summary>
        public Span Hit { get; private set; }
        /// <summary>The door opens, and the name flies to its place.</summary>
        public Span Open { get; private set; }

        /// <summary>One moment of each part, for drawing all that is heavy once before it begins.</summary>
        public double[] Samples { get { return new[] { Lags[2].Start + 0.01, Kick.From + 0.1, (Tip.From + Tip.To) / 2, Line.To - 0.02, Hit.From + 0.05, Open.From + 0.3 }; } }

        public Lag LagAt(double time)
        {
            int i = 0;
            while (i + 1 < Lags.Length && time >= Lags[i + 1].Start) i++;
            Jerk now = Lags[i];
            double end = i + 1 < Lags.Length ? Lags[i + 1].Start : Kick.From;
            bool lags = time < end, hangs = lags && now.From == now.To;
            // Skippr's start tears it one last time.
            bool torn = hangs || lags && time - now.Start < Torn || time >= Kick.From && time < Kick.From + LastTear;
            return new Lag
            {
                Progress = now.From + (now.To - now.From) * new Span(now.Start, end).At(time), Hangs = hangs, Force = torn ? now.Force : 0, Seed = i * 11 + Math.Floor((time - now.Start) / Still)
            };
        }
    }
}
