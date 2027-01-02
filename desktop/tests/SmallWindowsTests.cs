using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Skippr.Domain;
using Skippr.Presentation;
using Skippr.Presentation.Shell;
using Skippr.Presentation.Steel;
using Skippr.Presentation.Tray;
using Skippr.UseCases;

namespace Skippr.Tests.Fast
{
    public static class TrayIconTests
    {
        public static void ItSaysTheStateAndThePing()
        {
            MatchReadings match = Some.Match(DateTime.UtcNow, 30, i => 89);
            Func<RelayState, bool, bool, string> hint = (state, on, live) => TrayIcon.Hint(new Status { Access = Some.Access(), State = state, TurnedOn = on, Match = match, Live = live });
            Expect.Same("Skippr is on, 89 ms", hint(RelayState.On, true, true));
            Expect.Same("Skippr is off, no match running", hint(RelayState.Off, false, false), "the ping of an old match isn't the ping now");
            Expect.Same("Skippr has a problem, no answer", hint(RelayState.NoReply, true, true));
            Expect.Same("Skippr: connecting, 89 ms", hint(RelayState.Starting, false, true));
            foreach (RelayState state in Enum.GetValues(typeof(RelayState))) Expect.True(hint(state, false, false).Length < 64, "Windows takes the text for " + state);
        }
    }
}

namespace Skippr.Tests.Window
{
    public static class SmallWindowsTests
    {
        static T Part<T>(System.Windows.Window inside, string name) where T : FrameworkElement { return Screen.All<T>(inside).Single(e => e.Name == name); }

        // Like a real click, which also does what IsCancel stands for.
        static void Click(Button button) { typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(button, null); }

        static List<System.Windows.Window> Shown { get { return Application.Current.Windows.Cast<System.Windows.Window>().Where(w => w.IsVisible).ToList(); } }

        /// <summary>The newest open window. It is moved off the screen, so that nobody at this PC answers it.</summary>
        static System.Windows.Window Newest()
        {
            System.Windows.Window newest = Shown.Last();
            newest.Left = -10000;
            return newest;
        }

        /// <summary>Draws the small window and the messages to pictures.</summary>
        public static void ThePicturesOfThem()
        {
            Action<string, System.Windows.Window> shoot = (name, w) =>
            {
                w.Left = -10000;
                Screen.Wait(Task.Delay(700));
                var all = (FrameworkElement)w.Content;
                Expect.True(all.ActualWidth > 200 && all.ActualHeight > 70, name + " is there");
                Screen.Shoot(name, all);
            };
            var mini = new MiniWindow(Screen.Theme);
            mini.Window.ShowActivated = false;
            mini.Draw(With(RelayState.Off, false));
            mini.Window.Show();
            shoot("small-1-off", mini.Window);
            mini.Draw(With(RelayState.On, true));
            shoot("small-2-on", mini.Window);
            mini.Window.Hide();
            var messages = new[] { new[] { "Skippr is still running", "To quit, right-click its icon by the clock." }, new[] { "League of Legends is open", "Turn Skippr on before champion select." }, new[] { "Skippr was turned off", "The Skippr server stopped answering. Your normal route is back." } };
            var toasts = new Toasts(Screen.Theme, new FakeLeague());
            for (int i = 0; i < messages.Length; i++)
            {
                toasts.Tell(messages[i][0], messages[i][1]);
                shoot("small-" + (i + 3) + "-message", Newest());
            }
            Newest().Close();
        }

        static Status With(RelayState state, bool on, bool live = true) { return new Status { Access = Some.Access(), State = state, TurnedOn = on, Live = live, Normal = 129, Match = Some.Match(DateTime.UtcNow, 30, i => 89), Carried = new bool?[30] }; }

        public static void TheSmallWindowIsBlueOnlyWhileTheMatchGoesThroughSkippr()
        {
            var mini = new MiniWindow(Screen.Theme);
            Func<Status, string> look = s =>
            {
                mini.Draw(s);
                Screen.Wait(Task.Delay(600));
                Color display = ((SolidColorBrush)Part<PlateBox>(mini.Window, "Display").Fill).Color;
                return (display.B > 200 ? "blue" : "black") + (Part<BackPlate>(mini.Window, "Back").On ? ", on" : ", off");
            };
            Expect.Same("black, off", look(With(RelayState.Off, false)));
            Expect.Same("blue, on", look(With(RelayState.On, true)));
            Expect.Same("black, on", look(With(RelayState.Standby, true)), "on, but still on the normal route");
            Status silent = With(RelayState.On, true);
            silent.Silent = true;
            Expect.Same("black, on", look(silent), "on, but nothing reaches the match");
            Expect.Same("black, off", look(With(RelayState.NoReply, true)), "a server that doesn't answer");
        }

        public static void TheSmallWindowOffersWhatCanBeDone()
        {
            var mini = new MiniWindow(Screen.Theme);
            var pressed = new List<string>();
            mini.PowerPressed += () => pressed.Add("power");
            mini.OpenPressed += () => pressed.Add("open");
            mini.QuitPressed += () => pressed.Add("quit");
            var power = Part<Button>(mini.Window, "Power");
            Func<Status, string> says = s =>
            {
                mini.Draw(s);
                return power.Content + (power.IsEnabled ? "" : ", not now");
            };
            Expect.Same("Turn on Skippr", says(With(RelayState.Off, false)));
            Expect.Same("Cancel connecting", says(With(RelayState.Starting, false)));
            Expect.Same("Turn off Skippr, not now", says(With(RelayState.Stopping, false)));
            Expect.Same("Turn on Skippr, not now", says(new Status { Access = Some.Access("") }), "without a server");
            Status other = With(RelayState.Off, false);
            other.Other = "ShadowPing";
            Expect.Same("Turn on Skippr, not now", says(other), "while another program is on");
            foreach (string name in new[] { "Power", "Open", "Quit" }) Click(Part<Button>(mini.Window, name));
            Expect.SameList(new[] { "power", "open", "quit" }, pressed);
        }

        public static void TheSmallWindowComesBackWhereverItWas()
        {
            System.Windows.Window w = new MiniWindow(Screen.Theme).Window;
            w.ShowActivated = false;
            w.Show();
            w.Left = -10000;
            w.Close();
            Expect.True(!w.IsVisible, "closing it only hides it");
            w.Show();
            double left = w.Left;
            w.Hide();
            Expect.True(left > 0, "it is in the corner again");
        }

        public static void AMessageStaysAwayFromAMatch()
        {
            var league = new FakeLeague { InMatch = true };
            var toasts = new Toasts(Screen.Theme, league);
            int clicked = 0, before = Shown.Count;
            toasts.Clicked += () => clicked++;
            toasts.Tell("Title", "Text.");
            Expect.Same(before, Shown.Count, "windows during a match");
            league.InMatch = false;
            Screen.Wait(Task.Delay(3500));
            Expect.Same(before + 1, Shown.Count, "it is told after the match");
            Expect.Same("Title", Part<TextBlock>(Newest(), "Title").Text);
            toasts.Tell("Title", "Text.");
            toasts.Tell("Skippr was turned off", "Your normal route is back.");
            Expect.Same(before + 1, Shown.Count, "a new message takes the place of the last one");
            System.Windows.Window shown = Newest();
            Expect.True(!shown.IsActive, "it doesn't take the keyboard");
            Expect.Same("Your normal route is back", Part<TextBlock>(shown, "Text").Text);
            Click(Part<Button>(shown, "Open"));
            Expect.True(clicked == 1 && !shown.IsVisible, "a click opens the app and ends the message");
            toasts.Tell("Title", "Text.");
            Newest();
            league.InMatch = true;
            Screen.Wait(Task.Delay(1500));
            Expect.Same(before, Shown.Count, "a match that begins ends it");
        }

        public static void AQuestionChangesNothingUnlessTheUserSaysSo()
        {
            var prompt = new Prompt(Screen.Theme);
            const string Question = "Skippr is on. Turn it off and quit?";
            // The answer comes from inside the question's own window, which waits for it. Without an answer it is closed after a while.
            Func<Action<System.Windows.Window>, bool, bool> askOr = (answer, offer) =>
            {
                var late = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                late.Tick += (o, e) => Newest().Close();
                late.Start();
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => answer(Newest())), DispatcherPriority.Loaded);
                try { return offer ? prompt.Offer("Skippr 9.0.0 is ready. It installs in a few seconds.", "Update now", "Later") : prompt.Ask(Question, "Turn off and quit", "Keep it on"); }
                finally { late.Stop(); }
            };
            Func<Action<System.Windows.Window>, bool> ask = answer => askOr(answer, false);
            Expect.True(!ask(w =>
            {
                Expect.Same("Skippr is on | Turn it off and quit? | Turn off and quit | Keep it on", string.Join(" | ", Part<TextBlock>(w, "Title").Text, Part<TextBlock>(w, "Text").Text, Part<Button>(w, "Left").Content, Part<Button>(w, "Blue").Content));
                Expect.True(Part<Button>(w, "Blue").IsCancel && FocusManager.GetFocusedElement(w) == Part<Button>(w, "Blue"), "the safe answer is the one that Enter and Esc press");
                // This only runs during the second question if that one waits for an answer too.
                bool waits = false;
                Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() => waits = true), DispatcherPriority.Loaded);
                Expect.True(!prompt.Ask(Question, "Turn off and quit", "Keep it on") && !waits && w.IsVisible, "there is only one question at a time");
                Click(Part<Button>(w, "Blue"));
                Expect.True(!w.IsVisible, "the button closes it");
            }), "no");
            Expect.True(!ask(w => w.Close()), "closing it means no");
            Expect.True(ask(w => Click(Part<Button>(w, "Left"))), "yes");
            // A suggestion has its "yes" on the blue button, but Esc still changes nothing.
            Expect.True(askOr(w =>
            {
                Expect.Same("Skippr 9.0.0 is ready | It installs in a few seconds. | Later | Update now", string.Join(" | ", Part<TextBlock>(w, "Title").Text, Part<TextBlock>(w, "Text").Text, Part<Button>(w, "Left").Content, Part<Button>(w, "Blue").Content));
                Expect.True(Part<Button>(w, "Left").IsCancel && !Part<Button>(w, "Blue").IsCancel && FocusManager.GetFocusedElement(w) == Part<Button>(w, "Blue"), "Esc means later, and Enter means now");
                Click(Part<Button>(w, "Blue"));
            }, true), "an offer that is taken");
            Expect.True(!askOr(w => Click(Part<Button>(w, "Left")), true), "an offer for later");
        }
    }
}
