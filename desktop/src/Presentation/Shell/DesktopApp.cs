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
        readonly IPreferences preferences;
        readonly IPrompt prompt;
        readonly INotifier notifier;
        readonly MainWindow window;
        readonly MiniWindow mini;
        readonly TrayIcon tray;
        bool leaving, toldTray, greeted;

        public DesktopApp(Overview overview, RelaySwitch relaySwitch, IPreferences preferences, IPrompt prompt, INotifier notifier, MainWindow window, MiniWindow mini, TrayIcon tray)
        {
            this.overview = overview;
            this.relaySwitch = relaySwitch;
            this.preferences = preferences;
            this.prompt = prompt;
            this.notifier = notifier;
            this.window = window;
            this.mini = mini;
            this.tray = tray;
            relaySwitch.Changed += Draw;
            window.PowerPressed += Press;
            window.Window.Closing += OnClosing;
            mini.PowerPressed += Press;
            mini.OpenPressed += Open;
            mini.QuitPressed += Quit;
            tray.Clicked += Open;
            tray.RightClicked += mini.Open;
            Draw();
        }

        /// <summary>Starts the refresh, and picks up Skippr if it was left on.</summary>
        public async void Run()
        {
            tray.Show();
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
            if (!greeted) window.Greet(!preferences.Greeted);
            window.Open();
            if (!greeted) preferences.Greeted = true;
            greeted = true;
            Refresh();
        }

        async void Refresh() { if (await overview.Refresh(window.IsSeen)) Draw(); }

        void Draw()
        {
            Status now = overview.Now;
            window.Draw(now);
            mini.Draw(now);
            tray.Draw(now);
        }

        // The dial, or the button of the small window.
        async void Press() { if (Wording.CanPress(overview.Now)) await relaySwitch.Press(); }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (leaving) return;
            e.Cancel = true;
            if (!preferences.Tray) { Quit(); return; }
            window.Window.Hide();
            if (!toldTray) notifier.Tell(Product.Name + " is still running", "Its icon is next to the clock. Right-click it to quit.");
            toldTray = true;
        }

        /// <summary>Closes the app, after turning Skippr off if the user agrees.</summary>
        async void Quit()
        {
            await Task.Yield();                          // a window cannot be closed again from inside its closing event
            if (relaySwitch.State.IsWaiting()) return;
            if (relaySwitch.State != RelayState.Off && ((relaySwitch.State.Carries() && !prompt.Ask(Product.Name + " is on. Turn it off and quit?", "Turn off and quit", "Keep it on")) || !await relaySwitch.TurnOff(false))) return;
            leaving = true;
            Application.Current.Shutdown();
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
