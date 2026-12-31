using System;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation
{
    /// <summary>What the app says in each state. The window, the tray and the small window all take their words from here.</summary>
    public static class Wording
    {
        const string NoServer = "No server yet", NoMatch = "No match running";

        public static string Badge(Status s) { return s.Live ? "League of Legends, in a match" : NoMatch; }
        public static string Match(Status s) { return s.Live ? "Match running" : NoMatch; }

        public static string State(Status s)
        {
            switch (s.State)
            {
                case RelayState.Starting: return "Connecting";
                case RelayState.Stopping: return "Disconnecting";
                case RelayState.Standby: return s.Live ? "Normal route" : "Ready";
                case RelayState.On: return "Connected";
                case RelayState.NoReply: return "Server not answering";
                default: return s.Blocked ? s.Other + " is on" : s.Ready ? "Connect" : NoServer;
            }
        }

        public static string Why(Status s)
        {
            return s.Message ?? (s.State == RelayState.On ? "Your game uses the fastest routes."
                : s.State == RelayState.Standby ? "Your next match gets the faster way, relay or normal."
                : s.Blocked ? (s.Ready ? "Turn it off to use your own relay." : "It carries your game right now.")
                : s.Ready ? "Every match then gets the faster way, relay or normal." : "The button works once a server is added.");
        }

        /// <summary>What the power button does. "missing" is what it says without a server.</summary>
        public static string Switch(Status s, string missing = NoServer) { return s.State.IsTurnedOn() ? "Turn off relay" : s.Ready ? "Turn on relay" : missing; }

        public static string Route(Status s) { return s.State.Carries() ? "Your relay" : s.Blocked ? s.Other : "Normal"; }

        public static string RouteNote(Status s)
        {
            if (s.State == RelayState.NoReply) return "No route answers";
            if (s.State != RelayState.On) return s.Blocked ? "Its server's place on the map is a guess" : "Your provider picks the route";
            string[] times = s.Paths == null ? new string[0] : s.Paths.Answers.Select(x => x.ToString("0")).ToArray();
            return times.Length == 0 ? "Measuring the routes" : "Routes at " + string.Join(" and ", times) + " ms" + (s.Paths.Detoured ? ", through Google" : "");
        }

        /// <summary>The way the game takes, in one sentence.</summary>
        public static string Way(Status s)
        {
            return s.State == RelayState.On ? "The relay is on" : s.State == RelayState.NoReply ? "Your server isn't answering" : s.Other != null ? "Through " + s.Other : "On your normal route";
        }

        public static string Ping(Status s) { return s.Match.Last.Ping.ToString("0") + " ms"; }

        /// <summary>The time these readings cover.</summary>
        public static string Span(Status s)
        {
            int minutes = Math.Max(1, (int)Math.Round(s.Match.Samples.Count / 6.0));
            return !s.Live ? "last match" : minutes == 1 ? "last minute" : "last " + minutes + " min";
        }
    }
}
