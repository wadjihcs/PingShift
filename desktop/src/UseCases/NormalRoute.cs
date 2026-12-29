using System;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.UseCases
{
    /// <summary>Keeps the average of the current match over the normal route, to compare the relay with.</summary>
    public class NormalRoute
    {
        readonly IPreferences preferences;
        DateTime? since;                    // since when League has used the normal route, as far as the app saw

        public NormalRoute(IPreferences preferences) { this.preferences = preferences; }

        public double Average { get { return preferences.Normal; } }

        /// <summary>"unaided" is whether nothing carries the game but the provider.</summary>
        public void Look(MatchReadings match, bool unaided, DateTime now)
        {
            if (match == null || !match.IsLive(now) || !unaided) { since = null; return; }
            if (since == null) since = now;
            int seen = Math.Min(match.Samples.Count, (int)((now - since.Value).TotalSeconds / 10));
            if (seen < 6) return;                           // older readings may come from another route
            double average = match.Average(seen);
            if (Math.Abs(average - preferences.Normal) >= 0.5) preferences.Normal = average;
        }
    }
}
