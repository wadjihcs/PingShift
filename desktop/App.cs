// The window: shows League's own ping, and turns the relay on and off.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

[assembly: AssemblyTitle("League Relay")]
[assembly: AssemblyProduct("League Relay")]
[assembly: AssemblyVersion("0.1.0.0")]

namespace LeagueRelay
{
    public enum RelayState { Off, Starting, On, NoReply, Stopping }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "LeagueRelay.SingleInstance", out first))
            {
                if (!first) { MessageBox.Show("League Relay is already open.", "League Relay"); return; }
                var ui = new Ui(AppDomain.CurrentDomain.BaseDirectory);
                ui.Run();
                new Application().Run(ui.Window);
            }
        }
    }

    public class Ui
    {
        const int ChartPoints = 30;                     // five minutes
        static readonly Brush Good = Paint("#4CC38A"), Slow = Paint("#F0B34A"), Bad = Paint("#F47C6C"), Muted = Paint("#9BA5B2"),
            Text = Paint("#E9ECF0"), Dim = Paint("#4A5462"), Dark = Paint("#10231A"), Raised = Paint("#2A313B");

        public readonly Window Window;
        readonly Settings settings;
        readonly RelayProcess relay;
        readonly string logs = GamePing.FindLogs();
        RelayState state = RelayState.Off;
        string message;
        int misses;
        bool busy, closing;

        readonly TextBlock pingValue, pingUnit, pingNote, chartNote, relayState, messageText, pathNote, serverNote, folderNote, wireGuardNote;
        readonly Canvas chart, bars;
        readonly FrameworkElement paths, setup;
        readonly Button toggle, browse;
        readonly TextBox server;

        public Ui(string folder)
        {
            settings = new Settings(System.IO.Path.Combine(folder, "settings.txt"));
            relay = new RelayProcess(System.IO.Path.Combine(folder, "pathrelay.exe"));
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) Window = (Window)XamlReader.Load(s);
            pingValue = Get<TextBlock>("PingValue"); pingUnit = Get<TextBlock>("PingUnit"); pingNote = Get<TextBlock>("PingNote");
            chart = Get<Canvas>("Chart"); chartNote = Get<TextBlock>("ChartNote");
            relayState = Get<TextBlock>("RelayState"); messageText = Get<TextBlock>("Message"); toggle = Get<Button>("Toggle");
            paths = Get<FrameworkElement>("Paths"); bars = Get<Canvas>("Bars"); pathNote = Get<TextBlock>("PathNote");
            setup = Get<FrameworkElement>("Setup"); server = Get<TextBox>("Server"); serverNote = Get<TextBlock>("ServerNote");
            folderNote = Get<TextBlock>("FolderNote"); browse = Get<Button>("Browse"); wireGuardNote = Get<TextBlock>("WireGuardNote");
            System.Windows.Automation.AutomationProperties.SetName(server, "Server address");

            server.Text = settings.Server;
            server.TextChanged += (o, e) => { settings.Server = server.Text.Trim(); TrySave(); message = null; ShowRelay(); };
            browse.Click += (o, e) => ChooseFolder();
            toggle.Click += async (o, e) => { if (state == RelayState.Off) await TurnOn(); else await TurnOff(true); };
            Window.Closing += OnClosing;
            ShowGame(null, DateTime.Now);
            ShowRelay();
        }

        T Get<T>(string name) where T : class { return (T)Window.FindName(name); }
        static Brush Paint(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }
        bool Ready { get { return settings.HasServer && settings.HasKeys && Tunnel.Installed; } }

        /// <summary>Starts the once-a-second refresh, and picks up a tunnel that was left on.</summary>
        public void Run()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += async (o, e) => await Refresh();
            timer.Start();
            if (!Tunnel.IsUp) return;
            if (settings.HasServer && settings.HasKeys)
            {
                relay.Start(settings.Server + ":" + Settings.RelayPort, settings.Key);
                Set(RelayState.On, "The relay was still on from last time.");
            }
            else Set(RelayState.NoReply, "The WireGuard tunnel was left on, but its setup is missing. Turn it off to play normally.");
        }

        async Task Refresh()
        {
            if (busy) { ShowRelay(); return; }
            busy = true;
            try
            {
                GamePing g = await Task.Run(() => GamePing.Read(logs, ChartPoints));
                ShowGame(g, DateTime.Now);
                if (state == RelayState.On || state == RelayState.NoReply) await Check();
                ShowRelay();
            }
            finally { busy = false; }
        }

        async Task Check()
        {
            if (!relay.Running && settings.HasServer && settings.HasKeys)
                relay.Start(settings.Server + ":" + Settings.RelayPort, settings.Key);
            misses = await Tunnel.Answers() ? 0 : misses + 1;
            if (state != RelayState.On && state != RelayState.NoReply) return;      // turned off meanwhile
            if (misses == 0 && state == RelayState.NoReply) Set(RelayState.On, null);
            if (misses >= 4 && state == RelayState.On)
                Set(RelayState.NoReply, "The server stopped answering. If it doesn't come back, turn the relay off to play over your normal connection.");
        }

        async Task TurnOn()
        {
            if (GamePing.InMatch && !Ask("You're in a match. Turning the relay on can disconnect you for a moment. Turn it on now?")) return;
            Set(RelayState.Starting, "Looking for the fastest paths…");
            try { relay.Start(settings.Server + ":" + Settings.RelayPort, settings.Key); }
            catch (Win32Exception) { Set(RelayState.Off, "pathrelay.exe is missing. It belongs in the same folder as this app."); return; }
            if (!await Until(() => relay.Answering || !relay.Running, 8) || !relay.Answering)
            {
                string why = relay.Error;
                relay.Stop();
                Set(RelayState.Off, why ?? "The server didn't answer. Check the address, and that the server is running.");
                return;
            }
            Set(RelayState.Starting, "Allow the Windows permission prompt to switch WireGuard on.");
            bool allowed = await Tunnel.Elevated(Tunnel.UpCommand(settings.Conf));
            if (!allowed) { relay.Stop(); Set(RelayState.Off, "Permission was declined, so nothing was changed."); return; }
            Set(RelayState.Starting, "Connecting…");
            bool ok = await Until(() => Tunnel.IsUp, 15);
            for (int i = 0; ok && i < 8; i++)
            {
                if (await Tunnel.Answers()) { misses = 0; Set(RelayState.On, null); return; }
                await Task.Delay(500);
            }
            // Leaving a tunnel up that does not work would cut League off.
            await Tunnel.Elevated(Tunnel.DownCommand());
            if (Tunnel.IsUp) { Set(RelayState.NoReply, "The tunnel is on but doesn't work. Turn it off to play normally."); return; }
            relay.Stop();
            Set(RelayState.Off, "WireGuard couldn't connect through the relay, so it was switched off again.");
        }

        async Task<bool> TurnOff(bool ask)
        {
            if (ask && GamePing.InMatch && !Ask("You're in a match. Turning the relay off can disconnect you for a moment. Turn it off now?")) return false;
            RelayState before = state;
            Set(RelayState.Stopping, "Allow the Windows permission prompt to switch WireGuard off.");
            await Tunnel.Elevated(Tunnel.DownCommand());
            if (!await Until(() => !Tunnel.IsUp, 8))
            {
                Set(before, "The relay is still on, because WireGuard wasn't switched off.");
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
            return MessageBox.Show(Window, text, "League Relay", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        async void OnClosing(object o, CancelEventArgs e)
        {
            if (closing || state == RelayState.Off) { relay.Stop(); return; }
            e.Cancel = true;
            if (state == RelayState.Starting || state == RelayState.Stopping) return;
            await Task.Yield();                          // a window cannot be closed again from inside its closing event
            if (!Ask("The relay is on. Turn it off and close?") || !await TurnOff(false)) return;
            closing = true;
            Window.Close();
        }

        void ChooseFolder()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose the folder with league.conf and relay.key", SelectedPath = settings.Folder })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { settings.Folder = d.SelectedPath; TrySave(); message = null; ShowRelay(); }
        }

        void TrySave()
        {
            try { settings.Save(); }
            catch (IOException) { }                      // the settings still work until the app closes
            catch (UnauthorizedAccessException) { }
        }

        void Set(RelayState s, string text) { state = s; message = text; ShowRelay(); }

        static Brush Colour(double ms) { return ms < 70 ? Good : ms < 100 ? Slow : Bad; }

        /// <summary>Draws League's ping. A reading older than 25 seconds means no match is running.</summary>
        public void ShowGame(GamePing g, DateTime now)
        {
            chart.Children.Clear();
            double age = g == null ? 0 : Math.Max(0, (now - g.Written).TotalSeconds);
            bool live = g != null && age < 25;
            pingValue.Text = live ? g.Latest.ToString("0") : "–";
            pingValue.Foreground = live ? Colour(g.Latest) : Muted;
            pingUnit.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
            pingNote.Text = live ? "Updated " + age.ToString("0") + " s ago" : logs == null ? "League's logs weren't found" : "No match running";
            bool plot = g != null && g.Values.Count > 1;
            chart.Visibility = plot ? Visibility.Visible : Visibility.Collapsed;
            chartNote.Visibility = chart.Visibility;
            if (!plot) return;

            double top = Math.Max(200, g.Values.Max()), w = chart.Width, h = chart.Height, step = w / (ChartPoints - 1);
            Func<double, double> y = v => h - h * v / top;
            chart.Children.Add(new Line { X1 = 0, X2 = w, Y1 = y(100), Y2 = y(100), Stroke = Dim, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 3 } });
            var line = new Polyline { Stroke = live ? Text : Muted, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            for (int i = 0; i < g.Values.Count; i++) line.Points.Add(new Point(w - step * (g.Values.Count - 1 - i), y(g.Values[i])));
            chart.Children.Add(line);
            double minutes = (g.Values.Count - 1) / 6.0;
            string span = minutes < 1.5 ? "last minute" : "last " + minutes.ToString("0") + " minutes";
            chartNote.Text = (live ? "The " + span : "The " + span + " of your last match") + ", " + g.Values.Min().ToString("0") + "–"
                + g.Values.Max().ToString("0") + " ms. Dashed line: 100 ms.";
        }

        void ShowRelay() { ShowRelay(state, relay.Status, message, Ready); }

        /// <summary>Draws the relay part and the setup list.</summary>
        public void ShowRelay(RelayState s, PathStatus status, string text, bool ready)
        {
            bool off = s == RelayState.Off, on = s == RelayState.On;
            relayState.Text = off ? (ready ? "Off" : "Not set up yet") : s == RelayState.Starting ? "Turning on" : on ? "On"
                : s == RelayState.NoReply ? "No reply from the server" : "Turning off";
            relayState.Foreground = on ? Good : s == RelayState.NoReply ? Bad : Text;
            toggle.Content = off || s == RelayState.Starting ? "Turn on" : "Turn off";
            toggle.IsEnabled = off ? ready : on || s == RelayState.NoReply;
            toggle.Background = off && ready ? Good : Raised;
            toggle.Foreground = off && ready ? Dark : toggle.IsEnabled ? Text : Muted;
            if (text == null && off) text = ready ? "Turn it on before champion select." : "Finish the setup below to turn it on.";
            messageText.Text = text ?? "";
            messageText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

            bool showPaths = !off && status != null && status.All.Count > 0;
            paths.Visibility = showPaths ? Visibility.Visible : Visibility.Collapsed;
            if (showPaths) DrawPaths(status);

            setup.Visibility = off ? Visibility.Visible : Visibility.Collapsed;
            serverNote.Text = settings.HasServer ? "" : settings.Server == "" ? "The IP address of your rented server, like 203.0.113.7" : "This isn't a complete IP address yet";
            serverNote.Visibility = serverNote.Text == "" ? Visibility.Hidden : Visibility.Visible;
            folderNote.Text = settings.HasKeys ? "Found in " + settings.Folder : "league.conf and relay.key weren't found in " + settings.Folder;
            wireGuardNote.Text = Tunnel.Installed ? "Installed" : "Not installed. Get it from wireguard.com/install";
        }

        void DrawPaths(PathStatus status)
        {
            bars.Children.Clear();
            List<double?> sorted = status.All.OrderBy(x => x ?? double.MaxValue).ToList();
            double top = Math.Max(200, sorted.Max(x => x ?? 0)), slot = bars.Width / sorted.Count;
            for (int i = 0; i < sorted.Count; i++)
            {
                double height = sorted[i] == null ? 3 : Math.Max(3, bars.Height * sorted[i].Value / top);
                var r = new Rectangle { Width = slot - 5, Height = height, RadiusX = 2, RadiusY = 2, Fill = sorted[i] == null ? Dim : Colour(sorted[i].Value) };
                Canvas.SetLeft(r, i * slot);
                Canvas.SetTop(r, bars.Height - height);
                bars.Children.Add(r);
            }
            string[] used = status.InUse.Where(x => x != null).Select(x => x.Value.ToString("0")).ToArray();
            int fast = sorted.Count(x => x < 70);
            pathNote.Text = (used.Length == 0 ? "No path answers yet. " : "Using the paths at " + string.Join(" and ", used) + " ms to your server. ")
                + fast + " of " + sorted.Count + " paths are under 70 ms.";
        }
    }
}
