using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.Games;
using Skippr.Infrastructure.League;
using Skippr.Infrastructure.Relay;
using Skippr.Presentation;
using Skippr.Presentation.Dashboard;
using Skippr.Presentation.Pages;
using Skippr.Presentation.Shell;
using Skippr.Presentation.Tray;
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
            Expect.Same("Skippr is off | Your key doesn't work. The page Routes says more. | Turn on Skippr (off) | On your normal route", Say(new Status { Access = Some.Access(keyError: "C:\\a long path") }));
            Expect.Same("Skippr is off | Turn it on for a lower ping in League | Turn on Skippr | On your normal route", Say(new Status { Access = Ready }));
            Expect.Same("Skippr is off | ShadowPing is on. Close it to use Skippr. | Turn on Skippr | Through ShadowPing", Say(new Status { Access = Ready, Other = "ShadowPing" }));
            Expect.Same("Connecting | Finding the fastest routes | Cancel connecting | On your normal route", Say(new Status { Access = Ready, State = RelayState.Starting }));
            Expect.Same("Skippr is on | Ready for your next match | Turn off Skippr | On your normal route", Say(new Status { Access = Ready, State = RelayState.Standby, TurnedOn = true }));
            Expect.Same("Skippr is on | On your normal route | Turn off Skippr | On your normal route", Say(new Status { Access = Ready, State = RelayState.Standby, TurnedOn = true, Live = true }));
            Expect.Same("Skippr is on | Changing your route | Turn off Skippr (off) | On your normal route", Say(new Status { Access = Ready, State = RelayState.Starting, TurnedOn = true }));
            Expect.Same("Skippr is on | Your game uses the two fastest routes | Turn off Skippr | With Skippr", Say(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Paths = Some.Paths(31, 61) }));
            var detoured = new PathStatus { InUse = new List<double?> { 83, 31 }, All = new List<double?> { 83, 31 }, Detoured = true };
            Expect.Same("Your game goes through Google now, because that is faster", Wording.Line(new Status { Access = Ready, State = RelayState.On, TurnedOn = true, Paths = detoured }));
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
            Func<bool?, string> after = carried => ping(new Status { Access = Ready, Match = match, Carried = made(carried) });
            Expect.SameList(new[] { "Your last match | 89 ms | With Skippr", "Your last match | 89 ms | On your normal route", "Your last match | 89 ms | Average of its end" }, new[] { after(true), after(false), after(null) });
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

namespace Skippr.Tests.Window
{
    /// <summary>The real pages with nothing real behind them. Nothing opens on the screen.</summary>
    class Screen
    {
        static Theme theme;

        /// <summary>The look, which can only be made once.</summary>
        public static Theme Theme { get { if (theme == null) new Screen(); return theme; } }

        static readonly EmbeddedAssets Assets = new EmbeddedAssets();
        public readonly FakePc Pc = new FakePc();
        public readonly FakeAutoStart AutoStart = new FakeAutoStart();
        public readonly DashboardPage Dashboard;
        public readonly GamesPage Games;
        public readonly RelayPage Relay;
        public readonly DiagnosticsPage Diagnostics;
        public readonly SettingsPage Settings;
        public readonly MainWindow Main;
        public readonly MiniWindow Mini;
        readonly Border picture;

        public Screen()
        {
            if (Application.Current == null)
            {
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                theme = new Theme(Assets, Run.App);
            }
            Dashboard = new DashboardPage(theme, Assets);
            Games = new GamesPage(theme, new GameFinder(new RiotGames(), new SteamGames()));
            Relay = new RelayPage(theme);
            Diagnostics = new DiagnosticsPage(theme, new Diagnosis(new FakeProbe(), Pc.Switch, Pc.Connection));
            Settings = new SettingsPage(theme, Pc.Preferences, AutoStart);
            Main = new MainWindow(theme, Dashboard, Games, Relay, Diagnostics, Settings);
            Mini = new MiniWindow(theme);
            // A window that isn't open can't be drawn, so its content is.
            picture = Inside(Main.Window);
        }

        /// <summary>What is in a window, with the window's own look.</summary>
        public static Border Inside(System.Windows.Window window)
        {
            var content = (UIElement)window.Content;
            window.Content = null;
            var inside = new Border { Child = content, Background = window.Background, UseLayoutRounding = true };
            TextElement.SetForeground(inside, window.Foreground);
            TextElement.SetFontFamily(inside, window.FontFamily);
            TextElement.SetFontSize(inside, 14);
            return inside;
        }

        public static void Wait(Task task)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            while (!task.IsCompleted && DateTime.UtcNow < end) Dispatcher.CurrentDispatcher.Invoke(() => Thread.Sleep(5), DispatcherPriority.Background);
            task.Wait(0);
            Expect.True(task.IsCompleted, "it ended in time");
        }

        public void Shoot(string name) { Shoot(name, picture, 1050, 680); }

        public static void Shoot(string name, FrameworkElement what, double width, double height)
        {
            what.Measure(new Size(width, height));
            what.Arrange(new Rect(0, 0, width, double.IsInfinity(height) ? what.DesiredSize.Height : height));
            what.UpdateLayout();
            var image = new RenderTargetBitmap((int)what.ActualWidth, (int)what.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(what);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            string folder = Directory.CreateDirectory(Path.Combine(Run.Folder, "pictures")).FullName;
            using (FileStream f = File.Create(Path.Combine(folder, name + ".png"))) png.Save(f);
        }

        /// <summary>All controls of a kind in a page.</summary>
        public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                var found = child as T;
                if (found != null) yield return found;
                var next = child as DependencyObject;
                if (next != null) foreach (T deeper in All<T>(next)) yield return deeper;
            }
        }
    }

    public static class WindowTests
    {
        static bool Shown(IPage page) { return page.View.Visibility == Visibility.Visible; }

        public static void TheMenuAndTheSearchOpenPages()
        {
            var s = new Screen();
            var pages = new IPage[] { s.Dashboard, s.Games, s.Relay, s.Diagnostics, s.Settings };
            Expect.SameList(new[] { true, false, false, false, false }, pages.Select(Shown), "at the start");
            var root = (DependencyObject)LogicalTreeHelper.GetParent(LogicalTreeHelper.GetParent(s.Dashboard.View));
            List<RadioButton> menu = Screen.All<RadioButton>(root).Where(b => b.GroupName == "Nav").ToList();
            Expect.SameList(new[] { "Dashboard", "Games", "Relay", "Diagnostics", "Settings" }, menu.Select(b => (string)b.Content));
            menu[3].IsChecked = true;
            Expect.SameList(new[] { false, false, false, true, false }, pages.Select(Shown), "after a click on Diagnostics");
            Screen.All<TextBox>(root).Single().Text = "dota";
            Expect.SameList(new[] { false, true, false, false, false }, pages.Select(Shown), "while searching");
        }

        public static void SwitchesChangeTheSettings()
        {
            var s = new Screen();
            List<CheckBox> all = Screen.All<CheckBox>(s.Settings.View).ToList();
            Expect.SameList(new bool?[] { false, true, true }, all.Select(c => c.IsChecked), "at the start");
            foreach (CheckBox c in all) { c.IsChecked = !c.IsChecked; c.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
            Expect.True(s.AutoStart.On && !s.Pc.Preferences.Notify && !s.Pc.Preferences.Tray, "every switch changed its own setting");
        }
    }

    /// <summary>Draws every page and state to pictures, to look at or to compare with older ones.</summary>
    public static class Pictures
    {
        static readonly DateTime Now = DateTime.UtcNow;
        static readonly MatchReadings Bad = Some.Match(Now, 30, i => 146 + i % 4 * 5, 22, i => i % 5 == 0 ? 9 : 0);
        static readonly MatchReadings Good = Some.Match(Now, 30, i => i < 12 ? 150 + i % 4 * 5 : 48 + i % 3, 2.4, i => i == 9 ? 3 : 0);
        static readonly PathStatus Paths = StatusLine.Parse("status in_use=31:0,61:2 all=61:0,31:0,307:2,61:0,245:9,214:0,92:0,61:0,348:0,92:0,61:0,-:100,205:0,285:0,248:0,37:0 open=1002 received=5000");
        static readonly PathStatus Dead = Some.Paths(Enumerable.Repeat<double?>(null, 16).ToArray());

        static void Draw(Screen s, Status status, string name)
        {
            status.HasLog = true;
            s.Main.Draw(status);
            s.Shoot(name);
        }

        public static void WithoutAServer()
        {
            var s = new Screen();
            Access bare = Some.Access("");
            MatchReadings real = new LeagueLog(Some.Riot, LeagueLog.FindFolder()).Read(30);
            Draw(s, new Status { Access = bare, Match = Bad, Live = true }, "1-new-lagging");
            if (real != null) Draw(s, new Status { Access = bare, Match = real, Live = true, Other = "ShadowPing" }, "2-shadowping-live");
            Draw(s, new Status { Access = bare }, "3-no-data");
            s.Main.Show(s.Relay);
            s.Shoot("4-relay-no-server");
            s.Main.Show(s.Diagnostics);
            s.Shoot("5-test-empty");
            for (int i = 0; i < 4; i++) s.Diagnostics.ShowWaiting(i);
            s.Shoot("6-test-running");
            s.Main.Show(s.Settings);
            s.Shoot("7-settings");
            Screen.Wait(s.Games.Load());
            s.Main.Show(s.Games);
            s.Shoot("8-games");
            Access ready = Some.Access();
            s.Main.Show(s.Dashboard);
            if (real == null) return;
            Draw(s, new Status { Access = ready, Normal = 146, Match = real }, "9-ready-last-match");
            Draw(s, new Status { Access = ready, Normal = 146, Match = real, Other = "ShadowPing" }, "10-blocked");
        }

        public static void WithAServer()
        {
            var s = new Screen();
            Access ready = Some.Access();
            Draw(s, new Status { Access = ready, Normal = 146, Match = Good, Live = true, State = RelayState.Starting, Message = "Finding the fastest routes." }, "11-connecting");
            var on = new Status { Access = ready, Normal = 146, Match = Good, Live = true, State = RelayState.On, Paths = Paths };
            Draw(s, on, "12-on");
            s.Mini.Draw(on);
            Screen.Shoot("13-tray", (FrameworkElement)s.Mini.Window.Content, 260, double.PositiveInfinity);
            s.Main.Show(s.Relay);
            s.Shoot("14-relay-on");
            s.Main.Show(s.Dashboard);
            s.Dashboard.World = true;
            s.Shoot("15-world");
            s.Dashboard.World = false;
            Draw(s, new Status { Access = ready, Normal = 146, Match = Bad, Live = true, State = RelayState.NoReply, Paths = Dead, Message = "If it doesn't come back, turn the relay off to play normally." }, "16-no-reply");
            Draw(s, new Status { Access = ready, Normal = 64, Match = Good, Live = true, State = RelayState.Standby, Paths = Paths, Message = "Your normal route takes 48 ms, and the relay would take 71." }, "18-standby");
            foreach (string city in new[] { "Marseille", "Paris", "Amsterdam" })
                Draw(s, new Status { Access = Some.Access(city: city), Normal = 146, Match = Good, Live = true, State = RelayState.On, Paths = Paths }, "17-" + city);
        }
    }
}
