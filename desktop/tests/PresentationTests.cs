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
        static string Say(Status s) { return string.Join(" | ", Wording.State(s), Wording.Why(s), Wording.Switch(s), Wording.Route(s), Wording.RouteNote(s), Wording.Way(s)); }

        public static void EveryStateHasItsWords()
        {
            Access ready = Some.Access(), bare = Some.Access("");
            Expect.Same("No server yet | The button works once a server is added. | No server yet | Normal | Your provider picks the route | On your normal route", Say(new Status { Access = bare }));
            Expect.Same("Connect | Every match then gets the faster way, relay or normal. | Turn on relay | Normal | Your provider picks the route | On your normal route", Say(new Status { Access = ready }));
            Expect.Same("ShadowPing is on | It carries your game right now. | No server yet | ShadowPing | Its server's place on the map is a guess | Through ShadowPing", Say(new Status { Access = bare, Other = "ShadowPing" }));
            Expect.Same("ShadowPing is on | Turn it off to use your own relay. | Turn on relay | ShadowPing | Its server's place on the map is a guess | Through ShadowPing", Say(new Status { Access = ready, Other = "ShadowPing" }));
            Expect.Same("Connected | Your game uses the fastest routes. | Turn off relay | Your relay | Routes at 31 and 61 ms | The relay is on", Say(new Status { Access = ready, State = RelayState.On, Paths = Some.Paths(31, 61) }));
            Expect.Same("Connected | Your game uses the fastest routes. | Turn off relay | Your relay | Measuring the routes | The relay is on", Say(new Status { Access = ready, State = RelayState.On }));
            var detoured = new PathStatus { InUse = new List<double?> { 83, 31 }, All = new List<double?> { 83, 31 }, Detoured = true };
            Expect.Same("Routes at 83 and 31 ms, through Google", Wording.RouteNote(new Status { Access = ready, State = RelayState.On, Paths = detoured }));
            Expect.Same("Ready | Your next match gets the faster way, relay or normal. | Turn off relay | Normal | Your provider picks the route | On your normal route", Say(new Status { Access = ready, State = RelayState.Standby }));
            Expect.Same("Normal route | why | Turn off relay | Normal | Your provider picks the route | On your normal route", Say(new Status { Access = ready, State = RelayState.Standby, Live = true, Message = "why" }));
            Expect.Same("Server not answering | why | Turn off relay | Your relay | No route answers | Your server isn't answering", Say(new Status { Access = ready, State = RelayState.NoReply, Message = "why" }));
            Expect.Same("Connecting", Wording.State(new Status { Access = ready, State = RelayState.Starting }));
            Expect.Same("Disconnecting", Wording.State(new Status { Access = ready, State = RelayState.Stopping }));
        }

        public static void TheTimeSpanFitsTheReadings()
        {
            Func<int, bool, string> span = (count, live) => Wording.Span(new Status { Live = live, Match = Some.Match(DateTime.UtcNow, count, i => 50) });
            Expect.SameList(new[] { "last minute", "last 2 min", "last 5 min", "last match" }, new[] { span(1, true), span(12, true), span(30, true), span(30, false) });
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
