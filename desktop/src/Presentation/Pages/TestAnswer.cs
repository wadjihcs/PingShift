using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Pages
{
    /// <summary>What the lag test found out, and what can be done about it.</summary>
    class TestAnswer
    {
        // The places in the order of the test, from the PC outwards.
        const int Router = 0, Provider = 1, Abroad = 2, Server = 3;
        static readonly string Unknown = new Finding(Grade.None, "").Ping;

        public static readonly TestAnswer Before = new TestAnswer("Four places can slow you down", "The test checks each of them, from your home to the server"),
            Running = new TestAnswer("Looking for the slow part", "This takes a few seconds"), Failed = new TestAnswer("The test didn't finish", "Run it again in a moment");

        public readonly string Heading, Text;
        /// <summary>The places that are slow or down, the one nearest to the PC first.</summary>
        public readonly int[] Faults;

        TestAnswer(string heading, string text, params int[] faults)
        {
            Heading = heading;
            Text = text;
            Faults = faults;
        }

        /// <summary>found: one result for each place.</summary>
        public static TestAnswer Of(IList<Finding> found, Status s)
        {
            int[] faults = Enumerable.Range(0, found.Count).Where(i => IsFault(found, i)).ToArray();
            if (Silent(found[Router]) && Silent(found[Provider]) && Silent(found[Abroad]))
                return new TestAnswer("Nothing answers", "Your PC seems to be offline. Check your Wi-Fi or your cable.", new[] { Router }.Union(faults).ToArray());
            if (faults.Length == 0) return new TestAnswer("Nothing slows you down right now", AllGood(found));
            switch (faults[0])
            {
                case Router: return Silent(found[Router]) ? new TestAnswer("Your router wasn't found", "Check your Wi-Fi or your cable", faults) : new TestAnswer("Your Wi-Fi or router slows you down",
                    faults.Length == 1 ? "Move closer or use a cable" : "Move closer or use a cable. Then test again, because the rest suffers from it.", faults);
                case Provider: return new TestAnswer("Your provider slows you down",
                    (faults.Length == 1 ? "All your traffic goes through there." : "The rest suffers from it.") + " Ask your provider if it stays that way.", faults);
                case Abroad: return Silent(found[Abroad]) ? new TestAnswer("Nothing abroad answers", "Restart your router. If that doesn't help, ask your provider.", faults)
                    : new TestAnswer("The links abroad slow you down", Help(faults.Contains(Server) && Silent(found[Server]), s), faults);
                default: return Silent(found[Server]) ? new TestAnswer("The Skippr server doesn't answer", s.State.Carries() ? "Turn Skippr off to play on your normal route" : "Your game keeps its normal route until it answers again", faults)
                    : new TestAnswer("The way to the Skippr server is slow", "Skippr compares it with your normal route and uses the faster one", faults);
            }
        }

        /// <summary>It was tested, but nothing came back.</summary>
        static bool Silent(Finding f) { return f.Grade != Grade.None && f.Ping == Unknown; }

        // Many routers and providers ignore pings. That alone is no fault, nor is a router that can't be found while the internet works.
        static bool IsFault(IList<Finding> found, int place)
        {
            Finding f = found[place];
            if (place == Router && Silent(f) && !Silent(found[Abroad])) return false;
            return f.Grade == Grade.Bad || (f.Grade == Grade.Fair && !Silent(f));
        }

        static string AllGood(IList<Finding> found)
        {
            bool router = Silent(found[Router]), provider = Silent(found[Provider]);
            if (router || provider) return (router && provider ? "Your router and your provider" : router ? "Your router" : "Your provider") + " can't be tested, but what comes after is fast";
            return found[Server].Grade == Grade.None ? "Your router, your provider and the links abroad are fast" : "All four places are fast";
        }

        // Slow links abroad are what Skippr is made for.
        static string Help(bool down, Status s)
        {
            if (!s.Ready) return "Some of them are crowded. Each match can get a better or a worse one.";
            if (s.Other != null) return "Skippr can help with that. Close " + s.Other + " to use it.";
            if (down || s.State == RelayState.NoReply) return "Skippr helps with exactly that, but its server doesn't answer right now";
            if (s.State == RelayState.On) return "Skippr is on and uses the fastest ones";
            return s.TurnedOn || s.State == RelayState.Starting ? "Skippr is on. It takes over in a match when it is clearly faster." : "Turn Skippr on. It picks the fastest ones.";
        }
    }
}
