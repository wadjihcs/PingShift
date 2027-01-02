using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Skippr.Domain;
using Skippr.Presentation.Tray;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>Connects the window and the tray with what the app can do, and keeps them up to date.</summary>
    public class DesktopApp
    {
        readonly Overview overview;
        readonly RelaySwitch relaySwitch;
        readonly Updates updates;
        readonly IPreferences preferences;
        readonly IPrompt prompt;
        readonly INotifier notifier;
        readonly MainWindow window;
        readonly MiniWindow mini;
        readonly TrayIcon tray;
        bool started, leaving, quitting, toldTray, greeted;

        /// <summary>The app is done, and Skippr is off.</summary>
        public event Action Ended = delegate { };

        public DesktopApp(Overview overview, RelaySwitch relaySwitch, Updates updates, IPreferences preferences, IPrompt prompt, INotifier notifier, MainWindow window, MiniWindow mini, TrayIcon tray)
        {
            this.overview = overview;
            this.relaySwitch = relaySwitch;
            this.updates = updates;
            this.preferences = preferences;
            this.prompt = prompt;
            this.notifier = notifier;
            this.window = window;
            this.mini = mini;
            this.tray = tray;
            relaySwitch.Changed += Draw;
            window.PowerPressed += async () => await Press();
            window.Window.Closing += OnClosing;
            mini.PowerPressed += PressFromTray;
            mini.OpenPressed += Open;
            mini.QuitPressed += Quit;
            tray.Clicked += Open;
            tray.RightClicked += () => { mini.Open(); Refresh(); };
            Draw();
        }

        /// <summary>Starts the refresh, and picks up Skippr if it was left on. open: whether the window opens too. Once Skippr has ended, nothing starts.</summary>
        public async void Run(bool open)
        {
            if (await updates.StillEnded())
            {
                if (open) updates.SayGoodbye();
                Ended();
                return;
            }
            started = true;
            tray.Show();
            if (open) Open();
            Task resumed = relaySwitch.Resume();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (o, e) => Refresh();
            timer.Start();
            Refresh();
            await resumed;
        }

        /// <summary>Shows the window. The first time it begins with the start animation.</summary>
        public void Open()
        {
            if (!started) return;
            if (!greeted) window.Greet(!preferences.Greeted);
            window.Open();
            if (!greeted) preferences.Greeted = true;
            greeted = true;
            Refresh();
        }

        async void Refresh()
        {
            if (await overview.Refresh(window.IsSeen || mini.Window.IsVisible)) Draw();
            if (await updates.Look(window.IsSeen, relaySwitch.TurnedOn)) EndForGood();
        }

        // Skippr's maker ended it while it runs. If Windows doesn't turn it off now, it does so when the relay ends with the app.
        async void EndForGood()
        {
            if (quitting || leaving) return;
            leaving = true;
            await TurnedOff(false);
            window.Window.Hide();
            updates.SayGoodbye();
            Ended();
        }

        void Draw()
        {
            Status now = overview.Now;
            window.Draw(now);
            mini.Draw(now);
            tray.Draw(now);
        }

        // The dial, or the button of the small window.
        async Task Press() { if (Wording.CanPress(overview.Now)) await relaySwitch.Press(); }

        // The small window is gone by then, so it can't say why Skippr didn't turn on.
        async void PressFromTray()
        {
            bool off = relaySwitch.State == RelayState.Off;
            await Press();
            Status now = overview.Now;
            if (off && now.State == RelayState.Off && !window.IsSeen && (now.Message ?? now.Other) != null) notifier.Tell(Wording.Title(now), Wording.Line(now));
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (leaving) return;
            e.Cancel = true;
            if (!preferences.Tray) { Quit(); return; }
            window.Window.Hide();
            if (!toldTray) notifier.Tell(Product.Name + " is still running", "To quit, right-click its icon by the clock.");
            toldTray = true;
        }

        /// <summary>Ends the app, after turning Skippr off if the user agrees.</summary>
        async void Quit()
        {
            if (quitting) return;
            quitting = true;
            await Task.Yield();                          // a window cannot be closed again from inside its closing event
            leaving = await TurnedOff(true);
            quitting = false;
            if (leaving) Ended();
        }

        async Task<bool> TurnedOff(bool ask)
        {
            // Connecting can be given up. Changing the route can't, but it soon ends.
            if (relaySwitch.State == RelayState.Starting && !relaySwitch.TurnedOn) await relaySwitch.Press();
            while (relaySwitch.State.IsWaiting()) await Task.Delay(100);
            if (relaySwitch.State == RelayState.Off) return true;
            return (!ask || !relaySwitch.State.Carries() || prompt.Ask(Product.Name + " is on. Turn it off and quit?", "Turn off and quit", "Keep it on")) && await relaySwitch.TurnOff(false);
        }

        /// <summary>Tidies up when the app ends or Windows shuts down. Windows brings the normal route back when the relay ends.</summary>
        public void Leave()
        {
            leaving = true;
            relaySwitch.Abandon();
            tray.Dispose();
        }
    }
}
