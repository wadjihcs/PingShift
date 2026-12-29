using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using PingShift.Infrastructure.Service;
using PingShift.Presentation.Shell;
using PingShift.Tests.Window;

namespace PingShift.Tests.Start
{
    /// <summary>
    /// The complete app with everything real behind it, but its own folder for settings, and its window far outside the screen. The
    /// tray icon and one message show for a moment.
    /// </summary>
    public static class StartTests
    {
        public static void ItStartsStaysInTheTrayAndQuits()
        {
            // The app would pick up a relay that is on, and this must not touch the user's.
            if (new Claims(Some.Riot).Now.Count > 0) { Console.WriteLine("  the relay is on, so the app wasn't started"); return; }
            var windows = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            string data = Path.Combine(Run.Folder, "data");
            DesktopApp app = Composition.App(Run.App, data);
            System.Windows.Window w = windows.MainWindow;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -9000;
            w.ShowActivated = w.ShowInTaskbar = false;
            string badge = null, saved = null;
            bool stayed = false, late = false;
            var steps = new Queue<Action>(new Action[]
            {
                () => badge = ((TextBlock)w.FindName("Badge")).Text,
                w.Close,
                () =>
                {
                    stayed = !w.IsVisible;
                    CheckBox tray = Screen.All<CheckBox>(w).Single(c => AutomationProperties.GetName(c) == "Keep running when I close the window");
                    tray.IsChecked = false;
                    tray.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    saved = File.ReadAllLines(Path.Combine(data, "settings.txt")).Single(l => l.StartsWith("tray="));
                    w.Show();
                    w.Close();
                },
                () => { },
                () => { late = true; windows.Shutdown(); }
            });
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.7) };
            timer.Tick += (o, e) => steps.Dequeue()();
            windows.Startup += (o, e) =>
            {
                app.Run();
                w.Show();
                timer.Start();
            };
            windows.Run();
            app.Leave();
            Expect.True(badge == "No match running" || badge == "League of Legends, in a match", "the top bar says something: " + badge);
            Expect.True(stayed, "closing the window leaves the app in the tray");
            Expect.Same("tray=no", saved, "the saved setting");
            Expect.True(!late, "then closing it quits");
        }
    }
}
