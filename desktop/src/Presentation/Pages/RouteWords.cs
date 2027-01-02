using System;
using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Pages
{
    /// <summary>What the Routes page says in each state. All numbers in it were measured.</summary>
    class RouteWords
    {
        public readonly string Heading, Text, Foot;

        RouteWords(string heading, string text, string foot = "")
        {
            Heading = heading;
            Text = text;
            Foot = foot;
        }

        public static RouteWords Of(Status s)
        {
            if (!s.Access.Server.Exists) return new RouteWords("No server is built in", "Install Skippr again. It comes with the address of its server.");
            if (s.Access.KeyMissing)
                return new RouteWords("This PC has no key yet", "Start the installer again and paste your key. You get it from whoever runs the Skippr server. Without it, your game keeps its normal route.");
            if (s.Access.KeyError != null)
                return new RouteWords("Your key doesn't work", "Restart Skippr. If that doesn't help, remove it together with its key, and install it again with a new key for the Skippr server.", s.Access.KeyError);
            bool connecting = s.State == RelayState.Starting;
            if (!s.TurnedOn && !connecting) return Off(s);
            if (s.Paths != null && s.Paths.All.Any(ms => ms != null)) return Measured(s);
            if (connecting) return Measuring();
            if (s.State == RelayState.NoReply || s.NoAnswer || (s.State == RelayState.On && s.Paths != null && s.Paths.All.Count > 0)) return Silent(s);
            if (s.Other != null) return new RouteWords(s.Other + " carries your game", "Skippr measures nothing while " + s.Other + " is on. Close it to use Skippr.");
            return s.Live ? Measuring() : new RouteWords("Ready for your next match",
                "The routes are only measured during a match. Skippr then uses the two fastest if they beat your normal route.");
        }

        static RouteWords Off(Status s)
        {
            return new RouteWords("Some routes are faster than others", "Your provider picks one for your game, and it can be a crowded one. Skippr measures up to 20 routes and uses the two fastest.",
                s.Other != null ? s.Other + " is on. Close it to use Skippr." : s.Live ? "Turn Skippr on to measure them" : "Turn Skippr on. It measures them during your next match.");
        }

        static RouteWords Measuring() { return new RouteWords("Measuring the routes", "Skippr sends small packets over each of them and picks the two fastest. That takes a moment."); }

        static RouteWords Silent(Status s)
        {
            string none = s.Paths == null || s.Paths.All.Count < 2 ? "None of the routes gets an answer. " : "None of the " + s.Paths.All.Count + " routes gets an answer. ";
            return new RouteWords("The Skippr server doesn't answer", none + (s.State == RelayState.NoReply ? "Turn Skippr off to play on your normal route."
                : s.State == RelayState.On ? "If it stays that way, Skippr turns itself off and your normal route comes back." : "Your game keeps its normal route meanwhile."));
        }

        static RouteWords Measured(Status s)
        {
            List<Route> all = Route.Sorted(s.Paths);
            string city = s.Access.Server.City;
            return new RouteWords(Count(all.Count, "route") + " to the Skippr server" + (city == "" ? "" : " in " + city), InUse(s, all), Times(s, all, city == "" ? "the Skippr server" : city));
        }

        static string InUse(Status s, List<Route> all)
        {
            int used = all.Count(r => r.Used);
            if (s.State == RelayState.NoReply) return "Skippr has a problem. Turn it off to play on your normal route.";
            if (used == 0) return "Skippr is picking the fastest ones right now.";
            if (s.State != RelayState.On)
                return (s.Live ? "Your game is on its normal route. " : "Your next match begins on its normal route. ") + "Skippr takes over when " + (used == 1 ? "the blue one is" : "the two blue ones are") + " clearly faster.";
            if (!s.Carries) return Wording.Line(s);
            string carry = used == 1 ? "The blue one carries your game" : "The two blue ones carry your game";
            if (!s.Paths.Detoured) return used == all.Count ? carry : carry + ". When another one gets faster, Skippr changes to it by itself.";
            return carry + ", now through Google because that is faster." + (all.Any(r => r.Google && r.Time != null) ? " A white square marks Google's routes." : "");
        }

        static string Times(Status s, List<Route> all, string place)
        {
            bool on = s.Carries && s.Paths.Fastest != null;
            double path = on ? s.Paths.Fastest.Value : all[0].Time.Value;
            string times = (on ? "Your game takes " : "The fastest one takes ") + Wording.Ms(path) + " to " + place;
            // League measures the whole way, but only its readings through Skippr belong to this route.
            if (on && s.Live && s.Carried.Last() == true && s.Match.Last.Ping >= path) times += " and " + Wording.Ms(s.Match.Last.Ping) + " all the way to the match server";
            int silent = all.Count(r => r.Time == null);
            return silent == 0 ? times : times + ". " + Count(silent, "route") + (silent == 1 ? " doesn't" : " don't") + " answer right now.";
        }

        static string Count(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }
    }
}
