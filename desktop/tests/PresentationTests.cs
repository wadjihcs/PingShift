using System;
using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.Presentation;
using Skippr.UseCases;

namespace Skippr.Tests.Fast
{
    public static class WordingTests
    {
        static readonly Access Ready = Some.Access(), Bare = Some.Access("");

        static string Say(Status s) { return string.Join(" | ", Wording.Title(s), Wording.Line(s), Wording.Action(s) + (Wording.CanPress(s) ? "" : " (off)"), Wording.Way(s)); }

        public static void EveryStateHasItsWords()
        {
            Expect.Same("Skippr is off | No server is built in. Install Skippr again. | Turn on Skippr (off) | On your normal route", Say(new Status { Access = Bare }));
            Expect.Same("Skippr is off | Your key doesn't work. Open Routes for help. | Turn on Skippr (off) | On your normal route", Say(new Status { Access = Some.Access(keyError: "C:\\a long path") }));
            Expect.Same("Skippr is off | Turn it on for a lower ping in League | Turn on Skippr | On your normal route", Say(new Status { Access = Ready }));
            Expect.Same("Skippr is off | ShadowPing is on. Close it to use Skippr. | Turn on Skippr (off) | Through ShadowPing", Say(new Status { Access = Ready, Other = "ShadowPing" }));
            Expect.Same("Connecting | Finding the fastest routes | Cancel connecting | On your normal route", Say(new Status { Access = Ready, State = RelayState.Starting }));
            Expect.Same("Skippr is on | Ready for your next match | Turn off Skippr | On your normal route", Say(new Status { Access = Ready, State = RelayState.Standby, TurnedOn = true }));
            Expect.Same("Skippr is on | On your normal route | Turn off Skippr | On your normal route", Say(new Status { Access = Ready, State = RelayState.Standby, TurnedOn = true, Live = true }));
            Expect.Same("Skippr is on | Changing your route | Turn off Skippr (off) | On your normal route", Say(new Status { Access = Ready, State = RelayState.Starting, TurnedOn = true }));
            Expect.Same("Skippr is on | Your game uses the two fastest routes | Turn off Skippr | With Skippr", Say(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Paths = Some.Paths(31, 61) }));
            var detoured = new PathStatus { InUse = new List<double?> { 83, 31 }, All = new List<double?> { 83, 31 }, Detours = new[] { true, false } };
            Expect.Same("Google's network is faster right now, so your game uses it", Wording.Line(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Paths = detoured }));
            Expect.Same("Skippr has a problem | why | Turn off Skippr | The Skippr server doesn't answer", Say(new Status { Access = Ready, State = RelayState.NoReply, TurnedOn = true, Message = "why." }));
            Expect.Same("Turning off | Your normal route comes back | Turn off Skippr (off) | On your normal route", Say(new Status { Access = Ready, State = RelayState.Stopping }));
        }

        public static void ThePingSaysWhatItIsAndHowMuchWasWon()
        {
            Func<Status, string> ping = s => Wording.PingTitle(s) + " | " + (Wording.Ping(s) == null ? "none" : Wording.Ms(Wording.Ping(s).Value)) + " | " + Wording.PingNote(s);
            MatchReadings match = Some.Match(DateTime.UtcNow, 30, i => 89);
            Expect.Same("Your ping | none | It shows during a match", ping(new Status { Access = Ready, HasLog = true }));
            Expect.Same("Your ping | none | League wasn't found on this PC", ping(new Status { Access = Ready }));
            Func<bool?, bool?[]> made = carried => Enumerable.Repeat(carried, 30).ToArray();
            Expect.Same("Your ping right now | 89 ms | On your normal route", ping(new Status { Access = Ready, Match = match, Carried = made(false), Live = true }));
            Func<double, bool?, string> by = (normal, carried) => Wording.PingNote(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Match = match, Carried = made(carried), Live = true, Normal = normal });
            Func<double, string> won = normal => by(normal, true);
            Expect.SameList(new[] { "40 ms faster", "4 ms slower than normal", "As fast as normal", "With Skippr" }, new[] { won(129), won(85), won(89.4), won(0) });
            // League measures every ten seconds, so right after a change its newest reading says nothing about the new way.
            Expect.SameList(new[] { "Your route just changed", "40 ms faster" }, new[] { by(129, false), by(129, null) });
            Expect.Same("Your route just changed", Wording.PingNote(new Status { Access = Ready, State = RelayState.Standby, TurnedOn = true, Match = match, Carried = made(true), Live = true }));
            // What the picture shows has to fit what the text says.
            Expect.Same("Your ping | none | No answer right now", ping(new Status { Access = Ready, State = RelayState.NoReply, TurnedOn = true, Match = match, Carried = made(true), Live = true }));
            Expect.Same("Your ping right now | 89 ms | On your normal route", ping(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Silent = true, Match = match, Carried = made(false), Live = true, Normal = 129 }), "nothing reaches the match through Skippr");
            Func<bool?, string> after = carried => ping(new Status { Access = Ready, Match = match, Carried = made(carried) });
            Expect.SameList(new[] { "Your last match | 89 ms | With Skippr", "Your last match | 89 ms | On your normal route", "Your last match | 89 ms | " }, new[] { after(true), after(false), after(null) });
            var mixed = new Status { Access = Ready, Match = match, Carried = Enumerable.Range(0, 30).Select(i => (bool?)(i > 12)).ToArray() };
            Expect.Same("Partly with Skippr", Wording.PingNote(mixed));
        }

        public static void NumbersAreShortAndSmallOnesExact()
        {
            Func<int, bool, string> span = (count, live) => Wording.Span(new Status { Live = live, Match = Some.Match(DateTime.UtcNow, count, i => 50) });
            Expect.SameList(new[] { "Last minute", "Last 2 minutes", "Last 5 minutes", "Last match" }, new[] { span(1, true), span(12, true), span(30, true), span(30, false) });
            Expect.SameList(new[] { "81 to 85 ms", "50 ms" }, new[] { Wording.Range(Some.Match(DateTime.UtcNow, 5, i => 80 + i)), Wording.Range(Some.Match(DateTime.UtcNow, 5, i => 50)) });
            // Every reading covers 300 packets.
            Func<double, string> lost = percent => Wording.Lost(Some.Match(DateTime.UtcNow, 10, i => 50, 2, i => percent * 3));
            Expect.SameList(new[] { "0 %", "0.03 %", "0.1 %", "2.5 %", "12 %" }, new[] { lost(0), lost(0.03), lost(0.1), lost(2.5), lost(12) });
        }
    }
}
