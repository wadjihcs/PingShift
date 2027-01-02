using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Skippr.Domain;
using Skippr.Presentation.Pages;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Tests.Fast
{
    /// <summary>What the Routes page shows and says.</summary>
    public static class RoutesTests
    {
        static readonly Access Brussels = new Access(new RelayServer("203.0.113.7", "Brussels"), null), Nowhere = new Access(new RelayServer("203.0.113.7", ""), null);

        static PathStatus Paths(double?[] all, params double?[] used) { return new PathStatus { All = all.ToList(), InUse = used.ToList() }; }

        static string Say(IEnumerable<Route> routes) { return string.Join(" ", routes.Select(r => (r.Time == null ? "none" : r.Time.Value.ToString("0")) + (r.Used ? "*" : "") + (r.Google ? "G" : ""))); }

        static Status On(PathStatus paths) { return new Status { Access = Brussels, State = RelayState.On, TurnedOn = true, Paths = paths }; }

        static string Say(Status s)
        {
            RouteWords w = RouteWords.Of(s);
            return w.Heading + " | " + w.Text + " | " + w.Foot;
        }

        public static void TheRoutesInUseAreFoundByTheirTimesAndNotByTheirPlace()
        {
            Expect.Same("61* 61 84 121* none", Say(Route.Sorted(Paths(new double?[] { 84, null, 61, 121, 61 }, 121, 61))));
            Expect.Same("61* 84 none", Say(Route.Sorted(Paths(new double?[] { null, 84, 61 }, 61, null))), "with one that doesn't answer in use");
        }

        public static void RoutesThroughGoogleAreMarkedWhenTheyAreUsed()
        {
            PathStatus paths = Paths(Enumerable.Range(0, 20).Select(i => (double?)(200 - i)).ToArray(), 181, 182);
            Expect.Same(0, Route.Sorted(paths).Count(r => r.Google), "marked without the detour");
            paths.Detours = new[] { true, true };
            Expect.Same("181*G 182*G 183G 184G 185 186", Say(Route.Sorted(paths).Take(6)));
            paths = Paths(Enumerable.Repeat((double?)80, 20).ToArray(), 80, 80);
            paths.Detours = new[] { false, true };
            Expect.Same("80*,80*G", string.Join(",", Route.Sorted(paths).Where(r => r.Used).Select(r => Say(new[] { r }))), "with the same time on all of them");
        }

        public static void TheSlowestRouteFitsIntoTheChart()
        {
            Func<double, string> scale = highest => new RouteScale(highest).Top + ": " + string.Join(" ", new RouteScale(highest).Lines);
            Expect.SameList(new[] { "180: 0 50 100 150", "180: 0 50 100 150", "200: 0 50 100 150 200", "350: 0 100 200 300", "1200: 0 500 1000" }, new[] { scale(0), scale(180), scale(181), scale(343), scale(1200) });
        }

        public static void TheNumbersUnderTheBarsNeverTouch()
        {
            List<Route> routes = Enumerable.Range(0, 20).Select(i => new Route { Time = i < 12 ? 100 + i : i < 18 ? 150 + i : (double?)null, Used = i == 6 || i == 8 }).ToList();
            double[] centres = routes.Select((r, i) => i * 31.0).ToArray(), widths = routes.Select(r => r.Time == null ? 66.0 : 24).ToArray();
            foreach (int pointed in Enumerable.Range(-1, 21))
            {
                int[] chosen = RouteNumbers.Choose(routes, centres, widths, pointed).OrderBy(i => i).ToArray();
                for (int i = 1; i < chosen.Length; i++)
                    Expect.True(centres[chosen[i]] - centres[chosen[i - 1]] > (widths[chosen[i]] + widths[chosen[i - 1]]) / 2, "room between " + chosen[i - 1] + " and " + chosen[i]);
                Expect.True(pointed < 0 || chosen.Contains(pointed), "the bar under the mouse has its number: " + pointed);
                if (pointed < 0) Expect.SameList(new[] { 0, 6, 8, 12, 17 }, chosen, "without the mouse: the fastest, the ones in use, the largest jump and the slowest");
            }
        }

        public static void EachStateSaysWhatIsTrue()
        {
            PathStatus measured = Paths(new double?[] { 84, null, 79 }, 79, 84), silent = Paths(new double?[] { null, null }, null, null);
            Expect.Same("3 routes to the Skippr server in Brussels | The two blue ones carry your game. When another one gets faster, Skippr changes to it by itself. | Your game takes 79 ms to Brussels. 1 route doesn't answer right now.", Say(On(measured)));
            Status s = On(measured);
            s.Access = Nowhere;
            s.Message = "Your match isn't using Skippr yet.";
            s.Silent = true;
            Expect.Same("3 routes to the Skippr server | Your match isn't using Skippr yet | The fastest one takes 79 ms to the Skippr server. 1 route doesn't answer right now.", Say(s), "without a city and without traffic");
            Expect.Same("The Skippr server doesn't answer", RouteWords.Of(On(silent)).Heading);
            Expect.Same("Ready for your next match", RouteWords.Of(new Status { Access = Brussels, State = RelayState.Standby, TurnedOn = true }).Heading);
            Expect.Same("Measuring the routes", RouteWords.Of(new Status { Access = Brussels, State = RelayState.Starting }).Heading);
            Expect.Same("Turn Skippr on. It measures them during your next match.", RouteWords.Of(new Status { Access = Brussels }).Foot);
            Expect.Same("ShadowPing is on. Close it to use Skippr.", RouteWords.Of(new Status { Access = Brussels, Other = "ShadowPing" }).Foot);
            Expect.Same("No server is built in", RouteWords.Of(new Status { Access = new Access(new RelayServer("", ""), null) }).Heading);
            Expect.Same("This PC has no key yet", RouteWords.Of(new Status { Access = new Access(new RelayServer("203.0.113.7", ""), "none", true) }).Heading);
            Expect.Same("Your key doesn't work", RouteWords.Of(new Status { Access = new Access(new RelayServer("203.0.113.7", ""), "damaged") }).Heading);
        }

        public static void ThePingOfTheMatchOnlyCountsIfItCameThroughSkippr()
        {
            Status s = On(Paths(new double?[] { 79, 80 }, 79, 80));
            s.Live = true;
            s.Match = new MatchReadings(DateTime.UtcNow, new[] { new Sample { Ping = 89, Sent = 300 } });
            s.Carried = new bool?[] { true };
            Expect.Same("Your game takes 79 ms to Brussels and 89 ms all the way to the match server", RouteWords.Of(s).Foot);
            s.Carried = new bool?[] { false };
            Expect.Same("Your game takes 79 ms to Brussels", RouteWords.Of(s).Foot);
        }
    }

    /// <summary>What the lag test makes of its results.</summary>
    public static class TestAnswerTests
    {
        static readonly Finding Good = new Finding(Grade.Good, "Good", "9 ms", "0 %"), Slow = new Finding(Grade.Bad, "Slow", "90 ms", "12 %"), Crowded = new Finding(Grade.Fair, "Only 7 of 16 are fast", "43 to 129 ms", "6 %"),
            NoPings = new Finding(Grade.Fair, "It doesn't answer pings", loss: "100 %"), Nothing = new Finding(Grade.Bad, "Nothing answers", loss: "100 %"), NotTested = new Finding(Grade.None, "Turn Skippr on to test it");

        static readonly Status Off = new Status { Access = new Access(new RelayServer("203.0.113.7", ""), null) };

        static string Of(params Finding[] found)
        {
            TestAnswer a = TestAnswer.Of(found, Off);
            return a.Heading + ": " + string.Join(" ", a.Faults);
        }

        public static void TheSlowPlaceNearestToThePcComesFirst()
        {
            Expect.SameList(new[] { "Your Wi-Fi or router slows you down: 0", "Your provider slows you down: 1", "The links abroad slow you down: 2", "The way to the Skippr server is slow: 3" },
                new[] { Of(Slow, Good, Good, NotTested), Of(Good, Slow, Good, NotTested), Of(Good, Good, Crowded, NotTested), Of(Good, Good, Good, Slow) });
            Expect.SameList(new[] { "Your Wi-Fi or router slows you down: 0 1 2", "Your provider slows you down: 1 2 3" }, new[] { Of(Slow, Slow, Crowded, NotTested), Of(Good, Slow, Slow, Nothing) }, "with several slow places");
        }

        public static void WhatIgnoresPingsOrWasNotTestedIsNoFault()
        {
            Expect.SameList(Enumerable.Repeat("Nothing slows you down right now: ", 4), new[] { Of(Good, Good, Good, Good), Of(Good, NoPings, Good, NotTested), Of(NoPings, NoPings, Good, Good), Of(Nothing, NoPings, Good, NotTested) });
        }

        public static void NoInternetIsNotBlamedOnOnePlace()
        {
            Expect.SameList(new[] { "Nothing answers: 0 2", "Nothing abroad answers: 2", "The Skippr server doesn't answer: 3" }, new[] { Of(Nothing, NoPings, Nothing, NotTested), Of(Good, NoPings, Nothing, NotTested), Of(Good, Good, Good, Nothing) });
        }

        public static void TheAdviceFitsWhatSkipprDoesRightNow()
        {
            Func<Status, string> help = s => { s.Access = s.Access ?? Off.Access; return TestAnswer.Of(new[] { Good, Good, Crowded, NotTested }, s).Text; };
            Expect.SameList(new[] { "Turn Skippr on. It picks the fastest ones.", "Skippr is on and uses the fastest ones", "Skippr is on. It takes over in a match when it is clearly faster.", "Skippr can help with that. Close ShadowPing to use it." },
                new[] { help(new Status()), help(new Status { State = RelayState.On, TurnedOn = true }), help(new Status { State = RelayState.Standby, TurnedOn = true }), help(new Status { Other = "ShadowPing" }) });
            Expect.True(!help(new Status { Access = new Access(new RelayServer("", ""), null) }).Contains("Turn Skippr on"), "nobody is told to turn on what has no server");
        }
    }
}

namespace Skippr.Tests.Window
{
    /// <summary>The pages Games, Test and Settings, as the user sees them.</summary>
    public static class PagesTests
    {
        class Finder : IGameFinder { public Func<List<Game>> Of; public List<Game> Find() { return Of(); } }
        class Choices : IPreferences { public bool Tray { get; set; } public bool Notify { get; set; } public double Normal { get; set; } public bool Greeted { get; set; } public int Evenings { get; set; } public DateTime? LastLook { get; set; } }

        class Startup : IAutoStart
        {
            bool on;
            public bool Allowed;
            public bool On { get { return on; } set { if (Allowed) on = value; } }
        }

        static readonly Finding Good = new Finding(Grade.Good, "Good", "9 ms", "0 %"), Crowded = new Finding(Grade.Fair, "Only 7 of 16 are fast", "43 to 129 ms", "6 %"), NotOn = new Finding(Grade.None, "Turn Skippr on to test it");

        static List<string> Words(FrameworkElement view) { return Screen.All<TextBlock>(view).Select(t => t.Text).Where(t => t != "").ToList(); }

        static void Has(FrameworkElement view, string text) { Expect.True(Words(view).Contains(text), "the page says '" + text + "', not only: " + string.Join(" | ", Words(view))); }

        // What stands next to the title isn't part of the page's content.
        static T Beside<T>(FrameworkElement view) { return (T)view.Tag; }

        static Status Now(bool on) { return new Status { Access = new Access(new RelayServer("203.0.113.7", ""), null), TurnedOn = on, State = on ? RelayState.On : RelayState.Off }; }

        static TestPage Test(params Func<Task<Finding>>[] steps) { return Test(new FakeClipboard(), steps); }

        static TestPage Test(FakeClipboard clipboard, params Func<Task<Finding>>[] steps)
        {
            var diagnosis = new Diagnosis(null, null, null);
            for (int i = 0; i < steps.Length; i++) diagnosis.Steps[i] = new DiagnosisStep(diagnosis.Steps[i].Name, steps[i]);
            var page = new TestPage(Screen.Theme, diagnosis, new Report(new FakeClock(), "Skippr 9.8.7"), clipboard);
            page.Draw(Now(false));
            return page;
        }

        static Func<Task<Finding>> Gives(Finding f) { return () => Task.FromResult(f); }

        public static void TheTestShowsWhereItIsAndCantBeStartedTwice()
        {
            var wait = new TaskCompletionSource<Finding>();
            TestPage page = Test(Gives(Good), () => wait.Task, Gives(Crowded), Gives(NotOn));
            var run = Beside<Button>(page.View);
            Task test = page.Run();
            Expect.True(!run.IsEnabled, "the button is off while it runs");
            Expect.SameList(new[] { "Good", "Measuring", "Waiting", "Waiting" }, Words(page.View).Where(w => w == "Good" || w == "Measuring" || w == "Waiting"), "the rows");
            page.Draw(Now(false));
            Has(page.View, "Looking for the slow part");
            wait.SetResult(Good);
            Screen.Wait(test);
            Expect.True(run.IsEnabled, "the button works again");
            Has(page.View, "The links abroad slow you down");
        }

        public static void ATestThatBreaksCanBeRunAgain()
        {
            bool broken = true;
            TestPage page = Test(Gives(Good), () => { if (broken) throw new InvalidOperationException("no network"); return Task.FromResult(Good); }, Gives(Good), Gives(Good));
            Screen.Wait(page.Run());
            Has(page.View, "The test didn't finish");
            Expect.True(Beside<Button>(page.View).IsEnabled, "the button works again");
            broken = false;
            Screen.Wait(page.Run());
            Has(page.View, "Nothing slows you down right now");
        }

        public static void TheResultStaysButItsAdviceFollowsSkippr()
        {
            TestPage page = Test(Gives(Good), Gives(Good), Gives(Crowded), Gives(NotOn));
            Screen.Wait(page.Run());
            Has(page.View, "Turn Skippr on. It picks the fastest ones.");
            page.Draw(Now(true));
            Has(page.View, "43 to 129 ms");
            Has(page.View, "Skippr is on and uses the fastest ones");
            Expect.True(!Words(page.View).Contains("Turn Skippr on to test it"), "it doesn't ask for what is done already");
        }

        public static void TheReportCanBeCopiedAfterTheTest()
        {
            var clipboard = new FakeClipboard();
            var wait = new TaskCompletionSource<Finding>();
            bool again = false;
            TestPage page = Test(clipboard, Gives(Good), Gives(Good), () => again ? wait.Task : Task.FromResult(Crowded), Gives(NotOn));
            Button copy = Screen.All<Button>(page.View).Single();
            Action press = () => copy.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Expect.Same(Visibility.Collapsed, copy.Visibility, "there is nothing to copy yet");
            Screen.Wait(page.Run());
            Expect.Same("Visible Copy report", copy.Visibility + " " + copy.Content);
            page.Draw(Now(true));
            press();
            Expect.Same("Copied", copy.Content);
            foreach (string part in new[] { "Skippr 9.8.7", "Skippr is on.", "The links abroad slow you down", "Links abroad: 43 to 129 ms, 6 % lost, Only 7 of 16 are fast", "Skippr server: Turn Skippr on to test it" })
                Expect.True(clipboard.Text.Contains(part), "'" + part + "' is missing in: " + clipboard.Text);
            clipboard.Busy = true;
            press();
            Expect.Same("Couldn't copy", copy.Content, "another program keeps the clipboard");
            Screen.Pass(2.3);
            Expect.Same("Copy report", copy.Content, "ready for the next time");
            again = true;
            Task second = page.Run();
            Expect.Same(Visibility.Collapsed, copy.Visibility, "the old result is gone, and the new one isn't there yet");
            wait.SetResult(Good);
            Screen.Wait(second);
            Expect.Same(Visibility.Visible, copy.Visibility);
        }

        public static void ASwitchThatWindowsRefusesGoesBack()
        {
            var startup = new Startup();
            var choices = new Choices { Tray = true };
            var page = new SettingsPage(Screen.Theme, choices, startup);
            List<CheckBox> all = Screen.All<CheckBox>(page.View).ToList();
            Expect.SameList(new bool?[] { false, false, true }, all.Select(c => c.IsChecked), "at the start");
            Action<int> press = i => { all[i].IsChecked = all[i].IsChecked != true; all[i].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
            press(0);
            Expect.Same<bool?>(false, all[0].IsChecked, "the refused switch");
            Has(page.View, "Windows didn't allow this change");
            startup.Allowed = true;
            press(0);
            Expect.Same<bool?>(true, all[0].IsChecked, "the allowed switch");
            Expect.True(!Words(page.View).Contains("Windows didn't allow this change"), "the old message is gone");
            press(1);
            press(2);
            Expect.SameList(new[] { true, true, false }, new[] { startup.On, choices.Notify, choices.Tray }, "what was saved");
        }

        static GamesPage Games(Func<List<Game>> of)
        {
            var page = new GamesPage(Screen.Theme, new Finder { Of = of });
            Screen.Wait(page.Load());
            return page;
        }

        static string[] Shown(GamesPage page) { return Screen.All<GameCard>(page.View).Where(c => c.Visibility == Visibility.Visible && c.Game != null).Select(c => c.Game.Name).ToArray(); }

        public static void TheSearchFindsGamesByAnyPartOfTheirName()
        {
            GamesPage page = Games(() => new List<Game> { new Game { Name = "League of Legends", Supported = true, Installed = true }, new Game { Name = "Dota 2" }, new Game { Name = "Destiny 2", Installed = true } });
            Expect.SameList(new[] { "Works with Skippr", "Not added yet", "Not added yet" }, Words(page.View).Where(w => w.StartsWith("Works") || w.StartsWith("Not ")));
            Has(Games(() => new List<Game> { new Game { Name = "League of Legends", Supported = true } }).View, "Works with Skippr, not installed");
            var find = Beside<TextBox>(page.View);
            find.Text = " DE";
            Expect.SameList(new[] { "Destiny 2" }, Shown(page));
            find.Text = "legends";
            Expect.SameList(new[] { "League of Legends" }, Shown(page));
            find.Text = "chess";
            Expect.SameList(new string[0], Shown(page));
            Has(page.View, "No game with that name here");
            find.Text = "";
            Expect.Same(3, Shown(page).Length, "games after the search");
            Expect.True(!Words(page.View).Contains("No game with that name here"), "the message is gone");
        }

        public static void WithoutGamesThePageSaysWhy()
        {
            Has(Games(() => new List<Game>()).View, "No games were found on this PC");
            bool locked = true;
            GamesPage page = Games(() => { if (locked) throw new UnauthorizedAccessException(); return new List<Game> { new Game { Name = "Dota 2" } }; });
            Has(page.View, "Your games couldn't be read");
            locked = false;
            Screen.Wait(page.Load());
            Expect.SameList(new[] { "Dota 2" }, Shown(page), "after another try");
        }

        // Windows ties a picture to the thread that reads it, and the page reads them away from the window's.
        public static void PicturesAreReadAndBrokenOnesCostNothing()
        {
            string icon = Path.Combine(Run.Folder, "game.ico"), broken = Path.Combine(Run.Folder, "broken.jpg");
            File.WriteAllBytes(icon, Icon());
            File.WriteAllText(broken, "this is no picture");
            GamesPage page = Games(() => new List<Game> { new Game { Name = "With a picture", Art = icon, Icon = true }, new Game { Name = "Broken", Art = broken }, new Game { Name = "Gone", Art = broken + ".gone" } });
            Expect.SameList(new[] { "With a picture", "Broken", "Gone" }, Shown(page));
            Expect.SameList(new[] { 1, 2, 2 }, Screen.All<GameCard>(page.View).Select(c => Words(c).Count(w => w == c.Game.Name)), "how often each name stands there, because it replaces a missing picture");
        }

        // An icon file with one small picture in it.
        static byte[] Icon()
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(16, 16, 96, 96, PixelFormats.Bgra32, null, new byte[16 * 16 * 4], 64)));
            using (var picture = new MemoryStream())
            using (var file = new MemoryStream())
            {
                png.Save(picture);
                var to = new BinaryWriter(file);
                foreach (short head in new short[] { 0, 1, 1, 16 + 16 * 256, 0, 1, 32 }) to.Write(head);
                to.Write((int)picture.Length);
                to.Write(22);
                to.Write(picture.ToArray());
                return file.ToArray();
            }
        }
    }
}
