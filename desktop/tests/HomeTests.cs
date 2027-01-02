using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Skippr.Domain;
using Skippr.Presentation;
using Skippr.Presentation.Home;
using Skippr.UseCases;

namespace Skippr.Tests.Fast
{
    /// <summary>Which numbers the map shows, and which route it says the match takes.</summary>
    public static class RouteStateTests
    {
        // A match whose newest reading is this ping. through: whether that reading was made through Skippr.
        static Status In(RelayState state, double ping = 0, bool through = false)
        {
            return new Status
            {
                State = state, TurnedOn = state.IsTurnedOn(), Access = Some.Access(city: "Brussels"), Normal = 129, Live = ping > 0,
                Match = ping > 0 ? Some.Match(DateTime.UtcNow, 2, i => ping) : null, Carried = ping > 0 ? new bool?[] { null, through } : null,
                Paths = state.IsTurnedOn() ? Some.Paths(79, 80) : null
            };
        }

        static Status With(Status s, Action<Status> change)
        {
            change(s);
            return s;
        }

        // The chip on the normal route, in brackets if it only says what is usual, the one on Skippr's route, and the two small times.
        static string Numbers(Status s)
        {
            var r = new RouteState(s);
            string normal = r.NormalChip != null && r.Usual ? "(" + r.NormalChip + ")" : r.NormalChip;
            return string.Join(" | ", new[] { normal, r.SkipprChip, r.First, r.Last }.Select(x => x ?? "-"));
        }

        public static void OnlyMeasuredNumbersAreOnTheMap()
        {
            Expect.Same("129 ms | - | - | -", Numbers(In(RelayState.Off, 129)), "off");
            Expect.Same("- | - | - | -", Numbers(In(RelayState.Off)), "off without a match");
            Expect.Same("- | - | - | -", Numbers(In(RelayState.Standby)), "ready");
            Expect.Same("(129 ms) | 89 ms | 79 ms | 10 ms", Numbers(In(RelayState.On, 89, true)), "carrying");
            Expect.Same("- | 89 ms | 79 ms | 10 ms", Numbers(With(In(RelayState.On, 89, true), s => s.Normal = 0)), "carrying, and the normal route was never measured");
            Expect.Same("(129 ms) | 89 ms | - | -", Numbers(With(In(RelayState.On, 89, true), s => s.Paths = Some.Paths(null, null))), "carrying, and no route has answered yet");
            Expect.Same("(129 ms) | 79 ms | 79 ms | -", Numbers(In(RelayState.On, 79, true)), "nothing is left for the last part");
            Expect.Same("- | - | - | -", Numbers(In(RelayState.NoReply, 89, true)), "no answer");
            Expect.Same("Through ShadowPing | - | - | -", Numbers(With(In(RelayState.Off, 80), s => s.Other = "ShadowPing")), "another program");
        }

        public static void AReadingFromTheOldWayIsNotShownOnTheNewOne()
        {
            Status on = In(RelayState.On, 129, false), back = In(RelayState.Standby, 89, true);
            Expect.Same("(129 ms) | - | 79 ms | -", Numbers(on), "just changed to Skippr");
            Expect.Same("(129 ms) | - | - | -", Numbers(back), "just changed back");
            Expect.True(!new RouteState(on).Spoken.Contains("ping") && !new RouteState(back).Spoken.Contains("ping"), "no ping is read out either");
        }

        public static void AMatchThatGoesPastSkipprIsOnTheNormalRoute()
        {
            Action<Status> silent = s => s.Silent = true;
            // Whatever the readings say about their way: while nothing comes through Skippr, League measures the normal route.
            foreach (bool through in new[] { true, false })
            {
                Status s = With(In(RelayState.On, 131, through), silent);
                var r = new RouteState(s);
                Expect.Same("131 ms | - | - | -", Numbers(s), "the numbers");
                Expect.True(r.Normal && !r.Dimmed && !r.Carries && r.Ready, "Skippr's route waits, and the match takes the normal one");
                Expect.Same("Map: your match goes from your PC over your normal route to the match server, with a ping of 131 ms", r.Spoken);
            }
        }

        public static void TheBlueRouteIsThereWhileSkipprIsOnAndRunsOnlyWhileItCarries()
        {
            Func<Status, string> look = s => { var r = new RouteState(s); return (r.Carries ? "carries" : r.Ready ? "waits" : "gone") + (r.Normal ? ", normal route" : ""); };
            Expect.Same("carries", look(In(RelayState.On, 89, true)));
            Expect.Same("waits", look(In(RelayState.On)), "on without a match");
            Expect.Same("waits, normal route", look(In(RelayState.Standby, 129)));
            Expect.Same("gone, normal route", look(With(In(RelayState.Standby, 129), s => s.NoAnswer = true)), "while the server is silent");
            Expect.Same("waits, normal route", look(With(In(RelayState.Starting, 129), s => s.TurnedOn = true)), "while the match changes its way");
            Expect.Same("gone, normal route", look(In(RelayState.Starting, 129)), "the first time it connects");
            Expect.Same("gone", look(In(RelayState.NoReply, 89, true)), "no answer");
            Expect.Same("gone", look(With(In(RelayState.Off, 80), s => s.Other = "ShadowPing")), "another program carries the match");
        }
    }

    /// <summary>Where the routes and their labels are.</summary>
    public static class MapPlanTests
    {
        static readonly string[] Cities = { "", "Brussels", "Madrid", "Marseille", "Paris", "Milan", "Frankfurt", "Zurich", "Amsterdam", "London", "Warsaw" };

        static Rect Around(Point p, double wide, double high) { return new Rect(p.X - wide / 2, p.Y - high / 2, wide, high); }

        static string Corners(Road r) { return string.Join(" ", r.Corners.Select(p => p.ToString(CultureInfo.InvariantCulture))); }

        public static void AlgeriaAndBrusselsAreAsInTheDesign()
        {
            Plan p = Plan.For(Places.Pc(new Country("DZ")), Places.Server("Brussels"), 60, 95, 90);
            Expect.Same("107,367.6 247.5,227.1 319.4,227.1 459.9,86.6 397.1,86.6 377.3,106.4", Corners(p.Skippr), "Skippr's route");
            Expect.Same("107,367.6 57,317.6 57,257.6 208.2,106.4 377.3,106.4", Corners(p.Normal), "the normal route");
        }

        public static void EveryLabelIsInsideTheMapAndCanBeRead()
        {
            foreach (string city in Cities)
                foreach (string country in new[] { "DZ", "TN", "MA", "EG", "FR", "ES", "DE", "IT", "PL", "US" })
                {
                    Plan p = Plan.For(Places.Pc(new Country(country)), Places.Server(city), 80, 99, 90);
                    string where = country + " to '" + city + "'";
                    var places = new[] { Around(p.Pc, 24, 24), Around(p.Server, 36, 36), Around(p.Match, 24, 24) };
                    var chips = new[] { p.SkipprChip, p.NormalChip(Plan.ChipWidth) }.Select(c => Around(c, Plan.ChipWidth, Plan.ChipHeight));
                    // A small time that leans is made of several boxes.
                    List<Rect[]> all = places.Concat(new[] { p.PcName.Box, p.ServerName.Box, p.MatchName.Box }).Concat(chips).Select(b => new[] { b })
                        .Concat(new[] { p.First, p.Last }.Where(c => c != null).Select(c => c.Boxes)).ToList();
                    Expect.True(all.Skip(3).All(l => l.All(new Rect(0, 0, 742, 526).Contains)), where + ": all labels are on the map");
                    for (int i = 0; i < all.Count; i++) Expect.True(!all.Skip(i + 1).Any(l => l.Any(b => all[i].Any(b.IntersectsWith))), where + ": nothing covers number " + i);
                }
        }

        public static void ACountryFarAwayIsAtTheEdgeOnItsSide()
        {
            Place west = Places.Pc(new Country("US")), south = Places.Pc(new Country("ZA"));
            Expect.Same("United States", west.Name);
            Expect.True(west.At.X < 60, "the United States are at the left");
            Expect.True(south.At.Y > 430, "South Africa is at the bottom");
            Expect.True(Places.Server("Atlantis").Name == null, "a city that isn't known gets no name");
        }
    }
}

namespace Skippr.Tests.Window
{
    /// <summary>The page with the map.</summary>
    public static class HomeTests
    {
        public static void TheDashesRunOnlyWhileThePageMayMove()
        {
            using (var s = new Screen())
            {
                IPage home = s.Pages[0];
                Func<bool> moves = () =>
                {
                    byte[] before = Screen.Dots(home.View);
                    Screen.Pass(0.1);
                    return !Screen.Dots(home.View).SequenceEqual(before);
                };
                foreach (string state in new[] { "on", "off" })
                {
                    s.Main.Draw(States.All[state]);
                    Screen.Pass(1.3);
                    Expect.True(!moves(), state + ": it stands still at first");
                    ((IMoves)home).Moving = true;
                    Expect.True(moves(), state + ": it moves");
                    ((IMoves)home).Moving = false;
                    Expect.True(!moves(), state + ": it stands still again");
                }
                ((IMoves)home).Moving = true;
                s.Main.Draw(States.All["ready"]);
                Screen.Pass(1.3);
                Expect.True(!moves(), "without a match nothing runs");
            }
        }
    }
}
