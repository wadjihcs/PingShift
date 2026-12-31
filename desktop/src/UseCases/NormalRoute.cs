using System;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>Keeps the average of the current match over the normal route, to compare the relay with.</summary>
    public class NormalRoute
    {
        readonly IPreferences preferences;
        DateTime? since;                    // since when League has used the normal route, as far as the app saw

        public NormalRoute(IPreferences preferences) { this.preferences = preferences; }

        public double Average { get { return preferences.Normal; } }

        /// <summary>
        /// The average of its last minute, which is what the relay has to beat. Null until the game has been on it for a minute.
        /// </summary>
        public double? Now { get; private set; }

        /// <summary>"unaided" is whether nothing carries the game but the provider.</summary>
        public void Look(MatchReadings match, bool unaided, DateTime now)
        {
            if (match == null || !match.IsLive(now) || !unaided) { since = null; Now = null; return; }
            if (since == null) since = now;
            int seen = Math.Min(match.Samples.Count, (int)((now - since.Value).TotalSeconds / 10));
            if (seen < 6) return;                           // older readings may come from another route
            Now = match.Average(6);
            double average = match.Average(seen);
            if (Math.Abs(average - preferences.Normal) >= 0.5) preferences.Normal = average;
        }
    }
}
