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
        readonly IPage setup;
        readonly MiniWindow mini;
        readonly TrayIcon tray;
        bool leaving, toldTray;

        /// <summary>setup: the page that says what is missing when the relay can't be turned on.</summary>
        public DesktopApp(Overview overview, RelaySwitch relaySwitch, IPreferences preferences, IPrompt prompt, INotifier notifier, MainWindow window, IPage setup, MiniWindow mini, TrayIcon tray)
        {
            this.overview = overview;
            this.relaySwitch = relaySwitch;
            this.preferences = preferences;
            this.prompt = prompt;
            this.notifier = notifier;
            this.window = window;
            this.setup = setup;
            this.mini = mini;
            this.tray = tray;
            relaySwitch.Changed += Draw;
            window.Window.Closing += OnClosing;
            mini.PowerPressed += Press;
            mini.OpenPressed += Open;
            mini.QuitPressed += Quit;
            tray.Clicked += Open;
            tray.RightClicked += mini.Open;
            Draw();
        }

        /// <summary>Starts the refresh, and picks up a relay that was left on.</summary>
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

        public void Open()
        {
            window.Open();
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

        /// <summary>The power button. Without a server it opens the page that says so.</summary>
        public async void Press()
        {
            if (relaySwitch.State != RelayState.Off || overview.Now.Ready) { await relaySwitch.Press(); return; }
            Open();
            window.Show(setup);
        }

        void OnClosing(object sender, CancelEventArgs e)
        {
            if (leaving) return;
            e.Cancel = true;
            if (!preferences.Tray) { Quit(); return; }
            window.Window.Hide();
            if (!toldTray) notifier.Tell(Product.Name + " is still running", "Its icon is next to the clock. Right-click it to quit.");
            toldTray = true;
        }

        /// <summary>Closes the app, after turning the relay off if the user agrees.</summary>
        async void Quit()
        {
            await Task.Yield();                          // a window cannot be closed again from inside its closing event
            if (relaySwitch.State.IsWaiting()) return;
            if (relaySwitch.State != RelayState.Off && ((relaySwitch.State.Carries() && !prompt.Ask("The relay is on. Turn it off and quit?")) || !await relaySwitch.TurnOff(false))) return;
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
