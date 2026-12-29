// Start-up, and the logic behind the window: turning the relay on and off, settings, and the once-every-two-seconds refresh.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle("PingShift")]
[assembly: AssemblyProduct("PingShift")]
[assembly: AssemblyVersion("0.3.0.0")]

namespace PingShift
{
    public enum RelayState { Off, Starting, On, NoReply, Stopping }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--server-setup")
            {
                // For whoever creates the server: writes the text that sets it up. It holds the server's keys.
                var made = new Keys(Settings.DefaultFolder);
                Environment.ExitCode = made.Prepare() == null ? 0 : 1;
                if (made.Ready && made.Number == 0) File.WriteAllText(args[1], made.ServerSetup());
                else if (made.Ready)
                {
                    File.WriteAllText(args[1], "This PC joined someone else's server. The text for a server comes from the PC that made it.");
                    Environment.ExitCode = 1;
                }
                return;
            }
            bool first;
            using (new Mutex(true, "PingShift.SingleInstance", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "PingShift.Show"))
            {
                if (!first) { show.Set(); return; }         // the copy that is already running opens its window
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var ui = new Ui(AppDomain.CurrentDomain.BaseDirectory, Settings.DefaultFolder);
                app.SessionEnding += (o, e) => ui.Leave();
                ThreadPool.RegisterWaitForSingleObject(show, (o, timedOut) => app.Dispatcher.BeginInvoke((Action)ui.Open), null, -1, false);
                ui.Run();
                if (!args.Contains("--tray")) ui.Open();
                app.Run();
                ui.Leave();
            }
        }
    }

    public partial class Ui
    {
        const int Points = 30;                          // five minutes
        const string AutoStart = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";

        public readonly Window Window;
        readonly Settings settings;
        readonly Keys keys;
        readonly string keyError;
        readonly RelayProcess relay;
        readonly RelayServer place;
        readonly string logs = GamePing.FindLogs();
        RelayState state = RelayState.Off;
        string message;
        int misses, tick;
        bool busy, clientOpen;
        string via;                                     // another program that carries League's traffic
        GamePing game;
        bool live;
        bool playing;                       // whether League is in a match, as of the last refresh

        /// <summary>app: where pathrelay.exe, server.txt and the fonts are. data: where the keys and settings are kept.</summary>
        public Ui(string app, string data)
        {
            settings = new Settings(data);
            place = new RelayServer(app);
            keys = new Keys(data);
            keyError = keys.Prepare();
            Tunnel.Number = keys.Number;
            relay = new RelayProcess(System.IO.Path.Combine(app, "pathrelay.exe"));
            using (Stream s = Resource("Window.xaml")) Window = (Window)XamlReader.Load(s);
            var fonts = new Uri(System.IO.Path.Combine(System.IO.Path.GetFullPath(app), "fonts") + "\\");
            Window.Resources["Mono"] = new FontFamily(fonts, "./#JetBrains Mono, Consolas");
            Window.FontFamily = new FontFamily(fonts, "./#Space Grotesk, Segoe UI");
            FindParts();

            foreach (var page in pages) { string name = page.Key; page.Value.Item1.Checked += (o, e) => Go(name); }
            power.Click += async (o, e) => await Switch();
            viewNear.Checked += (o, e) => DrawMap();
            viewWorld.Checked += (o, e) => DrawMap();
            search.TextChanged += (o, e) =>
            {
                searchHint.Visibility = search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
                if (search.Text != "") Go("games");
                DrawGames();
            };
            runTest.Click += async (o, e) => await RunTest();
            ShowSettings();
            minWindow.Click += (o, e) => Window.WindowState = WindowState.Minimized;
            maxWindow.Click += (o, e) => Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            // A maximized window without a normal frame reaches a few pixels past the screen's edges.
            Window.StateChanged += (o, e) => fit.Margin = new Thickness(Window.WindowState == WindowState.Maximized ? 7 : 0);
            closeWindow.Click += (o, e) => Window.Close();
            // The part that drags the window has to grow and shrink with the top bar, or it would cover the menu.
            fit.SizeChanged += (o, e) => System.Windows.Shell.WindowChrome.GetWindowChrome(Window).CaptionHeight = 48 * fit.ActualHeight / 680;
            Window.Closing += OnClosing;
            Window.SourceInitialized += (o, e) => RoundCorners();

            via = OtherTunnel.Find();
            Go("dash");
            ShowEmptyResults();
            Draw();
        }

        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        Brush Paint(string name) { return (Brush)Window.Resources[name]; }
        bool Ready { get { return place.Exists && keys.Ready; } }
        bool Visible { get { return Window.IsVisible && Window.WindowState != WindowState.Minimized; } }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>Asks Windows 11 for rounded corners. Windows 10 ignores it, which is fine.</summary>
        void RoundCorners()
        {
            int round = 2;
            DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle, 33, ref round, 4);
        }

        /// <summary>Starts the refresh, and picks up a tunnel that was left on.</summary>
        public void Run()
        {
            MakeTray();
            clientOpen = GamePing.ClientOpen;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += async (o, e) => await Refresh();
            timer.Start();
            if (Tunnel.IsUp)
            {
                if (Ready)
                {
                    relay.Start(place.EndPoint, keys.Relay);
                    heard = Tunnel.Received(); heardAt = DateTime.UtcNow;
                    Set(RelayState.On, null);
                }
                else Set(RelayState.NoReply, "The tunnel was left on, but its setup is missing. Turn it off to play normally.");
            }
            Task first = Refresh();
        }

        public void Open()
        {
            Window.Show();
            if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
            Window.Activate();
            Task now = Refresh();
        }

        async Task Refresh()
        {
            if (busy) return;
            // Out of sight and with the relay off, one look every ten seconds is enough. That leaves the PC to the game.
            if (!Visible && state == RelayState.Off && tick++ % 5 != 0) return;
            busy = true;
            try
            {
                GamePing g = await Task.Run(() => GamePing.Read(logs, Points));
                via = await Task.Run(() => OtherTunnel.Find());
                playing = await Task.Run(() => GamePing.InMatch);
                string server = playing ? await Task.Run(() => GamePing.MatchServer(logs)) : null;
                // While the tunnel is being installed its file must not change, or the wrong one would count as installed.
                if (state != RelayState.Starting && state != RelayState.Stopping)
                {
                    if (!playing) keys.Forget();
                    else if (server != null) keys.Learn(server);
                }
                SetGame(g, DateTime.Now);
                RememberNormal();
                Announce();
                await Check();
                Draw();
            }
            finally { busy = false; }
        }

        /// <summary>A reading older than 25 seconds means no match is running.</summary>
        public void SetGame(GamePing g, DateTime now)
        {
            game = g;
            live = g != null && Math.Max(0, (now - g.Written).TotalSeconds) < 25;
        }

        DateTime normalSince = DateTime.MaxValue;           // since when League has used the normal route, as far as the app saw

        /// <summary>Keeps the average of the current match over the normal route, to compare the relay with.</summary>
        void RememberNormal()
        {
            if (!live || via != null || state != RelayState.Off) { normalSince = DateTime.MaxValue; return; }
            if (normalSince == DateTime.MaxValue) normalSince = DateTime.Now;
            int seen = Math.Min(game.Values.Count, (int)((DateTime.Now - normalSince).TotalSeconds / 10));
            if (seen < 6) return;                           // older readings may come from another route
            double average = game.Values.Skip(game.Values.Count - seen).Average();
            if (Math.Abs(average - settings.Normal) < 0.5) return;
            settings.Normal = average;
            TrySave();
        }

        void Announce()
        {
            bool open = GamePing.ClientOpen;
            if (open && !clientOpen && settings.Notify && !GamePing.InMatch)
                Toast("League of Legends is open", via != null ? "Your game goes through " + via + "." : state == RelayState.On ? "The relay is on."
                    : Ready ? "Turn the relay on before champion select." : "PingShift shows your ping once a match starts.");
            clientOpen = open;
        }

        /// <summary>
        /// Watches the relay while it is on. A tunnel without its server swallows the match's traffic, so it is switched off rather
        /// than only reported.
        /// </summary>
        async Task Check()
        {
            if (state != RelayState.On) return;             // a switch-off is already running, or needs the user
            if (!relay.Running && Ready) relay.Start(place.EndPoint, keys.Relay);
            // The relay's own answers come from the server over the paths the game uses, and no firewall rule for pings can hide them.
            misses = relay.Answering ? 0 : misses + 1;
            Listen(Tunnel.Received(), DateTime.UtcNow);
            if (misses < 3) return;
            misses = 0;
            if (await TurnOff(false))
            {
                Set(RelayState.Off, "Your server stopped answering, so the relay was switched off. Your normal route is back.");
                Toast("The relay was switched off", "Your server stopped answering. Your normal route is back.");
            }
            // Windows refused. Trying again every few seconds would put a permission prompt over the game each time.
            else Set(RelayState.NoReply, "Your server stopped answering, but the tunnel is still on. Turn it off to play normally.");
        }

        const string Silent = "It's on, but nothing is reaching your match yet.";
        long heard;                         // bytes received when the current 20 seconds began
        DateTime heardAt;

        /// <summary>
        /// Says so when a match runs but its traffic doesn't come through the tunnel, for example because Riot uses a new address.
        /// WireGuard's own handshakes are 92 bytes every two minutes and a match is thousands a second, so 1000 bytes tell them
        /// apart. Outside a match silence is normal.
        /// </summary>
        void Listen(long received, DateTime now)
        {
            bool heardMatch = received - heard >= 1000;
            if (!playing || heardMatch || received < heard)
            {
                heard = received; heardAt = now;
                if (message == Silent) Set(RelayState.On, null);
            }
            else if ((now - heardAt).TotalSeconds >= 20)
            {
                heard = received; heardAt = now;
                Set(RelayState.On, Silent);
            }
        }

        /// <summary>The power button. Without a server it opens the page that says so.</summary>
        async Task Switch()
        {
            if (state == RelayState.On || state == RelayState.NoReply) { await TurnOff(true); return; }
            if (state != RelayState.Off) return;
            if (!Ready) { Open(); Go("relay"); return; }
            await TurnOn();
        }

        async Task TurnOn()
        {
            via = await Task.Run(() => OtherTunnel.Find());
            if (via != null || state != RelayState.Off) { Draw(); return; }
            if (GamePing.InMatch && !Ask("You're in a match. Turning the relay on can disconnect you for a moment. Turn it on now?")) return;
            Set(RelayState.Starting, "Finding the fastest routes.");
            if (!relay.Start(place.EndPoint, keys.Relay)) { Set(RelayState.Off, "pathrelay.exe is missing. It belongs in the same folder as PingShift."); return; }
            if (!await Until(() => relay.Answering || !relay.Running, 8) || !relay.Answering)
            {
                string why = relay.Error;
                relay.Stop();
                Set(RelayState.Off, why ?? "The server didn't answer. Your game keeps its normal route.");
                return;
            }
            long before = Tunnel.Received();
            string problem = await StartTunnel();
            if (problem != null) { relay.Stop(); Set(RelayState.Off, problem); return; }
            Set(RelayState.Starting, "Almost there.");
            bool ok = await Until(() => Tunnel.IsUp, 15);
            // 15 seconds, because WireGuard waits 5 before it repeats a lost handshake, and a crowded link abroad can lose a few.
            for (int i = 0; ok && i < 30; i++)
            {
                if (Tunnel.Received() > before && relay.Answering) { misses = 0; heard = Tunnel.Received(); heardAt = DateTime.UtcNow; Set(RelayState.On, null); return; }
                await Task.Delay(500);
            }
            // Leaving a tunnel up that does not work would cut League off.
            await StopTunnel();
            if (Tunnel.IsUp) { Set(RelayState.NoReply, "It's on but doesn't work. Turn it off to play normally."); return; }
            relay.Stop();
            Set(RelayState.Off, "WireGuard couldn't connect, so it was switched off again.");
        }

        /// <summary>Starts the tunnel, and installs it the first time. Returns what went wrong, or null.</summary>
        async Task<string> StartTunnel()
        {
            string mark = Tunnel.Mark(keys.Conf);
            if (settings.Installed == mark && Tunnel.Installed && await Tunnel.Switch(true)) return null;
            Set(RelayState.Starting, settings.Installed != "" ? "The tunnel changed: say yes to Windows." : Tunnel.Installed ? "First time only: say yes to Windows." : "First time only: say yes to Windows. This installs WireGuard.");
            int? code = await Tunnel.Elevated(Tunnel.InstallCommand(keys.Conf));
            if (code == null) return "Windows wasn't allowed to do it, so nothing changed.";
            if (code != 0)
            {
                // A half-made tunnel must not stay on.
                if (Tunnel.ServiceExists) await StopTunnel();
                return Tunnel.Installed ? "Windows couldn't set up the tunnel. Try again." : "WireGuard couldn't be installed. Check your internet and try again.";
            }
            settings.Installed = mark;
            TrySave();
            return null;
        }

        /// <summary>Stops the tunnel. Asks for permission only if Windows doesn't let this user stop it.</summary>
        async Task StopTunnel()
        {
            if (await Tunnel.Switch(false)) return;
            Set(state, "Say yes to Windows to turn it off.");
            await Tunnel.Elevated(Tunnel.RemoveCommand());
            settings.Installed = "";                    // it has to be installed again
            TrySave();
        }

        async Task<bool> TurnOff(bool ask)
        {
            if (ask && GamePing.InMatch && !Ask("You're in a match. Turning the relay off can disconnect you for a moment. Turn it off now?")) return false;
            RelayState before = state;
            Set(RelayState.Stopping, null);
            await StopTunnel();
            if (!await Until(() => !Tunnel.IsUp, 8))
            {
                Set(before, "It's still on, because Windows didn't switch it off.");
                return false;
            }
            relay.Stop();
            Set(RelayState.Off, null);
            return true;
        }

        static async Task<bool> Until(Func<bool> done, int seconds)
        {
            for (int i = 0; i < seconds * 5; i++)
            {
                if (done()) return true;
                await Task.Delay(200);
            }
            return done();
        }

        bool Ask(string text)
        {
            if (!Window.IsVisible) return MessageBox.Show(text, "PingShift", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
            return MessageBox.Show(Window, text, "PingShift", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        bool leaving, toldTray;

        void OnClosing(object o, CancelEventArgs e)
        {
            if (leaving) return;
            e.Cancel = true;
            if (settings.Tray)
            {
                Window.Hide();
                if (!toldTray) Toast("PingShift is still running", "Its icon is next to the clock. Right-click it to quit.");
                toldTray = true;
            }
            else { Task quit = Quit(); }
        }

        /// <summary>Closes the app, after turning the relay off if the user agrees.</summary>
        async Task Quit()
        {
            await Task.Yield();                          // a window cannot be closed again from inside its closing event
            if (state == RelayState.Starting || state == RelayState.Stopping) return;
            if (state != RelayState.Off && (!Ask("The relay is on. Turn it off and quit?") || !await TurnOff(false))) return;
            leaving = true;
            Application.Current.Shutdown();
        }

        /// <summary>Tidies up when the app ends or Windows shuts down.</summary>
        public void Leave()
        {
            leaving = true;
            relay.Stop();
            if (tray != null) tray.Dispose();
        }

        void ShowSettings()
        {
            string exe = "\"" + Assembly.GetExecutingAssembly().Location + "\" --tray";
            setStart.IsChecked = Microsoft.Win32.Registry.GetValue(AutoStart, "PingShift", null) as string == exe;
            setNotify.IsChecked = settings.Notify;
            setTray.IsChecked = settings.Tray;
            setNotify.Click += (o, e) => { settings.Notify = setNotify.IsChecked == true; TrySave(); };
            setTray.Click += (o, e) => { settings.Tray = setTray.IsChecked == true; TrySave(); };
            setStart.Click += (o, e) =>
            {
                try
                {
                    using (Microsoft.Win32.RegistryKey run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AutoStart.Substring(AutoStart.IndexOf('\\') + 1)))
                        if (setStart.IsChecked == true) run.SetValue("PingShift", exe); else run.DeleteValue("PingShift", false);
                }
                catch (UnauthorizedAccessException) { setStart.IsChecked = false; }
                catch (System.Security.SecurityException) { setStart.IsChecked = false; }
            };
        }

        void TrySave()
        {
            try { settings.Save(); }
            catch (IOException) { }                      // the settings still work until the app closes
            catch (UnauthorizedAccessException) { }
        }

        void Set(RelayState s, string text) { state = s; message = text; Draw(); }
        void Draw() { Draw(state, relay.Status, message, Ready, via); }
    }
}
