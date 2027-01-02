using System;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation
{
    /// <summary>What the app says in each state. The window, the tray and the small window all take their words from here.</summary>
    public static class Wording
    {
        const string NormalRoute = "On your normal route", NoServer = "No server is built in. Install " + Product.Name + " again", BadKey = "Your key doesn't work. Open Routes for help", NoKey = "This PC has no key yet. Open Routes for help";

        /// <summary>The state in a few words.</summary>
        public static string Title(Status s)
        {
            return s.State == RelayState.NoReply ? Product.Name + " has a problem" : s.TurnedOn ? Product.Name + " is on"
                : s.State == RelayState.Starting ? "Connecting" : s.State == RelayState.Stopping ? "Turning off" : Product.Name + " is off";
        }

        /// <summary>What there is to say about the state. It is at most two lines under the dial.</summary>
        public static string Line(Status s) { return Plain(s.Message ?? Usual(s)); }

        static string Usual(Status s)
        {
            switch (s.State)
            {
                case RelayState.Starting: return s.TurnedOn ? "Changing your route" : "Finding the fastest routes";
                case RelayState.Stopping: return "Your normal route comes back";
                case RelayState.Standby: return s.Live ? NormalRoute : "Ready for your next match";
                case RelayState.On: return s.Paths != null && s.Paths.Detoured ? "Google's network is faster right now, so your game uses it" : "Your game uses the two fastest routes";
                default: return s.Access.KeyMissing ? NoKey : s.Access.KeyError != null ? BadKey : !s.Ready ? NoServer : s.Blocked ? s.Other + " is on. Close it to use " + Product.Name : "Turn it on for a lower ping in League";
            }
        }

        /// <summary>One sentence alone is a label, and labels have no full stop.</summary>
        public static string Plain(string text) { return text.Contains(". ") ? text.TrimEnd('.') + "." : text.TrimEnd('.'); }

        /// <summary>The word on the dial.</summary>
        public static string Button(Status s) { return s.TurnedOn || s.State == RelayState.Stopping ? "Turn off" : s.State == RelayState.Starting ? "Cancel" : "Turn on"; }

        /// <summary>The same for a menu or a screen reader.</summary>
        public static string Action(Status s) { return Button(s) + (Button(s) == "Cancel" ? " connecting" : " " + Product.Name); }

        /// <summary>Whether pressing the button does something.</summary>
        public static bool CanPress(Status s) { return s.Ready && !s.Blocked && s.State != RelayState.Stopping && !(s.TurnedOn && s.State == RelayState.Starting); }

        /// <summary>The way the game takes.</summary>
        public static string Way(Status s)
        {
            return s.Carries ? "With " + Product.Name : s.State == RelayState.NoReply ? "The Skippr server doesn't answer" : s.Other != null ? "Through " + s.Other : NormalRoute;
        }

        // The last reading says nothing any more while the server doesn't answer.
        static bool IsLost(Status s) { return s.Live && s.State == RelayState.NoReply; }

        public static string PingTitle(Status s) { return s.Match == null || IsLost(s) ? "Your ping" : s.Live ? "Your ping right now" : "Your last match"; }

        /// <summary>The ping the window shows, or null if there is none. After a match it is the average of its end.</summary>
        public static double? Ping(Status s) { return s.Match == null || IsLost(s) ? (double?)null : s.Live ? s.Match.Last.Ping : s.Match.Average(s.Match.Samples.Count); }

        /// <summary>What there is to say about that ping.</summary>
        public static string PingNote(Status s)
        {
            if (s.Match == null) return s.HasLog ? "It shows during a match" : "League wasn't found on this PC";
            if (!s.Live) return s.Carried.All(c => c == true) ? "With " + Product.Name : s.Carried.Any(c => c == true) ? "Partly with " + Product.Name : s.Carried.All(c => c == false) ? NormalRoute : "";
            if (IsLost(s)) return "No answer right now";
            if (!s.IsCurrent) return "Your route just changed";
            if (!s.Carries || s.Normal == 0) return Way(s);
            double won = Math.Round(s.Normal) - Math.Round(s.Match.Last.Ping);
            return won == 0 ? "As fast as normal" : Ms(Math.Abs(won)) + (won > 0 ? " faster" : " slower than normal");
        }

        /// <summary>The time that the readings cover.</summary>
        public static string Span(Status s)
        {
            int minutes = s.Match == null ? 5 : Math.Max(1, (int)Math.Round(s.Match.Samples.Count / 6.0));
            return s.Match != null && !s.Live ? "Last match" : minutes == 1 ? "Last minute" : "Last " + minutes + " minutes";
        }

        /// <summary>From the lowest ping to the highest.</summary>
        public static string Range(MatchReadings m)
        {
            double low = Math.Round(m.Samples.Min(x => x.Ping)), high = Math.Round(m.Samples.Max(x => x.Ping));
            return low == high ? Ms(low) : low + " to " + Ms(high);
        }

        public static string Jitter(MatchReadings m) { return Ms(m.Samples.Average(x => x.Jitter)); }

        /// <summary>A small share gets more digits, because there 0.03 % and 0.1 % are far apart.</summary>
        public static string Lost(MatchReadings m) { return (m.LossPercent < 0.005 ? "0" : m.LossPercent.ToString(m.LossPercent < 0.1 ? "0.00" : m.LossPercent < 10 ? "0.#" : "0", System.Globalization.CultureInfo.InvariantCulture)) + " %"; }

        public static string Ms(double time) { return time.ToString("0") + " ms"; }
    }
}
