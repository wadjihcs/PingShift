using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Skippr.Domain;
using Skippr.Presentation.Pages;
using Skippr.UseCases;

namespace Skippr.Tests.Fast
{
    /// <summary>What a friend sends when something is wrong.</summary>
    public static class ReportTests
    {
        static readonly string[] Places = { "Your router", "Your provider", "Links abroad", "Skippr server" };
        static readonly Finding[] Found = { new Finding(Grade.Good, "Good", "3 ms", "0 %"), new Finding(Grade.Fair, "It doesn't answer pings", loss: "100 %"), new Finding(Grade.Bad, "Only 3 of 16 are fast", "43 to 129 ms", "6 %"), null };

        static Report Of(FakeClock clock = null) { return new Report(clock ?? new FakeClock(), "Skippr 9.8.7, Windows build 26300"); }

        static Status Playing()
        {
            return new Status
            {
                Access = Some.Access(), State = RelayState.On, TurnedOn = true, HasLog = true, Live = true, Normal = 129, Match = Some.Match(DateTime.UtcNow, 4, i => 110 - 10 * i, 2, i => i == 1 ? 3 : 0),
                Carried = new bool?[] { null, false, true, true }, Paths = new PathStatus { InUse = new List<double?> { 40, 45 }, All = Enumerable.Repeat((double?)60, 15).Concat(new double?[] { 45, 40, null }).ToList(), Detours = new[] { true, false } }
            };
        }

        public static void ItSaysWhatAHelperNeedsToKnow()
        {
            string said = Of().Of(Playing(), Of().Test("The links abroad slow you down", Places, Found));
            string expected = @"Skippr 9.8.7, Windows build 26300, TIME
Skippr is on. Google's network is faster right now, so your game uses it
Your ping right now: 70 ms, 59 ms faster
Your usual ping without Skippr: 129 ms
Test at CLOCK: The links abroad slow you down
Your router: 3 ms, 0 % lost, Good
Your provider: –, 100 % lost, It doesn't answer pings
Links abroad: 43 to 129 ms, 6 % lost, Only 3 of 16 are fast
Skippr server: not tested
Routes in use: 40g 45
Other routes: 60 60 60 60 60 60 60 60 60 60 60 60 60 60 60 – (g = through Google)
Last ping readings: 100 90 80s 70s (s = with Skippr)
Jitter 2 ms, 0.3 % lost";
            string same = Regex.Replace(Regex.Replace(said, @"\d{4}-\d\d-\d\d \d\d:\d\d [+-]\d\d:\d\d", "TIME"), @"Test at \d\d:\d\d:", "Test at CLOCK:");
            Expect.Same(expected.Replace("\r\n", "\n"), same.Replace("\r\n", "\n"));
        }

        public static void ItAlsoWorksWithoutAMatchOrAServer()
        {
            string said = Of().Of(new Status { Access = new Access(new RelayServer("203.0.113.7", "Madrid"), "none", true) }, "Test");
            Expect.SameList(new[] { "Skippr is off. This PC has no key yet. Open Routes for help.", "Your ping: League wasn't found on this PC", "Test" }, said.Replace("\r\n", "\n").Split('\n').Skip(1));
        }

        public static void ItGivesNothingPrivateAway()
        {
            Status s = Playing();
            s.Access = new Access(new RelayServer("203.0.113.7:51900", "Madrid", "https://my-base.example.app/"), @"C:\Users\Ali Ben\AppData\keys.txt is damaged");
            foreach (string message in new[] { @"Access to C:\Users\Ali Ben\AppData\Skippr\relay.key was denied", "No answer from 203.0.113.7", "https://my-base.example.app/x?y=1 can't be reached", @"D:/Games/Ali Ben/x" })
            {
                s.Message = message;
                string said = Of().Of(s, Of().Test(message, Places, Found));
                foreach (string secret in new[] { "Ali", "Ben", "Users", "203.0", "113.7", "my-base", "51900", "Madrid" }) Expect.True(!said.Contains(secret), "'" + secret + "' is in the report: " + said);
                Expect.True(said.Contains("Your router: 3 ms") && said.Contains("80s 70s"), "the rest is still there");
            }
        }

        // Discord takes 2000 characters.
        public static void ItFitsIntoOneChatMessage()
        {
            Status s = Playing();
            s.Match = Some.Match(DateTime.UtcNow, 200, i => 1234);
            s.Carried = Enumerable.Repeat((bool?)true, 200).ToArray();
            s.Paths.All = Enumerable.Repeat((double?)1234, 20).ToList();
            s.Message = new string('x', 300);
            string said = Of().Of(s, Of().Test(new string('y', 100), Places, Enumerable.Repeat(new Finding(Grade.Bad, new string('z', 60), "1234 to 1234 ms", "100 %"), 4).ToArray()));
            Expect.True(said.Length < 2000, "its length is " + said.Length);
            Expect.Same(30, Regex.Matches(said, "1234s").Count, "readings");
        }

        public static void TheTimeIsTheOneOnThisPcsClock()
        {
            var clock = new FakeClock();
            string said = Of(clock).Of(Playing(), "");
            string time = Regex.Match(said, @"\d{4}-\d\d-\d\d \d\d:\d\d [+-]\d\d:\d\d").Value;
            Expect.Same(clock.Now, DateTimeOffset.ParseExact(time, "yyyy-MM-dd HH:mm zzz", System.Globalization.CultureInfo.InvariantCulture).UtcDateTime);
        }
    }
}
