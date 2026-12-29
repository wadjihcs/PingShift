// The window: shows League's own ping and the route it takes, and turns the relay on and off.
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
using System.Windows.Shapes;
using System.Windows.Threading;

[assembly: AssemblyTitle("League Relay")]
[assembly: AssemblyProduct("League Relay")]
[assembly: AssemblyVersion("0.2.0.0")]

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
                var ui = new Ui(AppDomain.CurrentDomain.BaseDirectory, Settings.DefaultFolder);
                ui.Run();
                new Application().Run(ui.Window);
            }
        }
    }

    public class Ui
    {
        const int ChartPoints = 30;                     // five minutes
        static readonly string[] Names = { "Ground", "Field", "Ink", "Muted", "Edge", "Raised", "Action", "OnAction", "Fast", "Slow", "Bad", "Faint" };
        static readonly string[] Light = { "#FFFFFF", "#E6EDF8", "#14213D", "#4D5C7A", "#73829E", "#DCE5F3", "#1F54D6", "#FFFFFF", "#08795A", "#A85F00", "#C42B34", "#AEBCD4" };
        static readonly string[] Night = { "#131D33", "#1B2947", "#EEF3FC", "#A9B8D4", "#7186AD", "#2A3B60", "#8DB4FF", "#0E1730", "#4FD6A8", "#FFC15E", "#FF8A7F", "#4A5C85" };

        public readonly Window Window;
        readonly Settings settings;
        readonly Keys keys;
        readonly string keyError;
        readonly RelayProcess relay;
        readonly string logs = GamePing.FindLogs();
        RelayState state = RelayState.Off;
        string message;
        int misses;
        bool busy, closing, dark, copied;
        string via;                                     // another program that carries League's traffic
        double? ping;                                   // League's ping now, null outside a match
        /// <summary>Keeps the setup list open although everything in it is done.</summary>
        public bool Editing;

        readonly TextBlock pingValue, pingUnit, pingNote, routeNote, chartTitle, chartNote, relayState, messageText, serverNote, copyNote, wireGuardNote;
        readonly Canvas route, chart, serverMark, copyMark, wireGuardMark;
        readonly FrameworkElement setup;
        readonly Button toggle, changeSetup, copySetup, getWireGuard;
        readonly TextBox server;

        /// <summary>app: where pathrelay.exe is. data: where the keys and the server's address are kept.</summary>
        public Ui(string app, string data)
        {
            settings = new Settings(data);
            keys = new Keys(data);
            keyError = keys.Prepare();
            relay = new RelayProcess(System.IO.Path.Combine(app, "pathrelay.exe"));
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) Window = (Window)XamlReader.Load(s);
            pingValue = Get<TextBlock>("PingValue"); pingUnit = Get<TextBlock>("PingUnit"); pingNote = Get<TextBlock>("PingNote");
            route = Get<Canvas>("Route"); routeNote = Get<TextBlock>("RouteNote");
            chartTitle = Get<TextBlock>("ChartTitle"); chart = Get<Canvas>("Chart"); chartNote = Get<TextBlock>("ChartNote");
            relayState = Get<TextBlock>("RelayState"); messageText = Get<TextBlock>("Message"); toggle = Get<Button>("Toggle");
            changeSetup = Get<Button>("ChangeSetup"); setup = Get<FrameworkElement>("Setup");
            server = Get<TextBox>("Server"); serverNote = Get<TextBlock>("ServerNote"); serverMark = Get<Canvas>("ServerMark");
            copyNote = Get<TextBlock>("CopyNote"); copyMark = Get<Canvas>("CopyMark"); copySetup = Get<Button>("CopySetup");
            wireGuardNote = Get<TextBlock>("WireGuardNote"); wireGuardMark = Get<Canvas>("WireGuardMark"); getWireGuard = Get<Button>("GetWireGuard");
            Theme(WindowsIsDark);
            System.Windows.Automation.AutomationProperties.SetName(server, "Server address");

            server.Text = settings.Server;
            server.TextChanged += (o, e) => { settings.Server = server.Text.Trim(); TrySave(); message = null; ShowRelay(); };
            copySetup.Click += (o, e) => CopySetup();
            getWireGuard.Click += (o, e) => InstallWireGuard();
            changeSetup.Click += (o, e) => { Editing = !Editing; ShowRelay(); };
            toggle.Click += async (o, e) => { if (state == RelayState.Off) await TurnOn(); else await TurnOff(true); };
            Window.Closing += OnClosing;
            Window.SourceInitialized += (o, e) => PaintTitleBar();
            Editing = !Ready;
            via = OtherTunnel.Find();
            ShowGame(null, DateTime.Now);
            ShowRelay();
        }

        T Get<T>(string name) where T : class { return (T)Window.FindName(name); }
        Brush Paint(string name) { return (Brush)Window.Resources[name]; }

        static bool WindowsIsDark
        {
            get
            {
                object v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return v is int && (int)v == 0;
            }
        }

        /// <summary>Fills in the light or dark colours.</summary>
        public void Theme(bool night)
        {
            dark = night;
            for (int i = 0; i < Names.Length; i++)
            {
                var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString((night ? Night : Light)[i]));
                b.Freeze();
                Window.Resources[Names[i]] = b;
            }
            PaintTitleBar();
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>Gives the title bar the colour of the top area. Windows 10 ignores the colour, which is fine.</summary>
        void PaintTitleBar()
        {
            IntPtr h = new WindowInteropHelper(Window).Handle;
            if (h == IntPtr.Zero) return;
            Color c = ((SolidColorBrush)Paint("Field")).Color;
            int night = dark ? 1 : 0, colour = c.R | c.G << 8 | c.B << 16;
            DwmSetWindowAttribute(h, 20, ref night, 4);
            DwmSetWindowAttribute(h, 35, ref colour, 4);
        }

        bool Ready { get { return settings.HasServer && keys.Ready && Tunnel.Installed; } }

        /// <summary>Starts the once-a-second refresh, and picks up a tunnel that was left on.</summary>
        public void Run()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += async (o, e) => await Refresh();
            timer.Start();
            if (!Tunnel.IsUp) return;
            if (settings.HasServer && keys.Ready)
            {
                relay.Start(settings.Server + ":" + Settings.RelayPort, keys.Relay);
                Set(RelayState.On, "The relay was still on from last time.");
            }
            else Set(RelayState.NoReply, "The WireGuard tunnel was left on, but its setup is missing. Turn it off to play normally.");
        }

        async Task Refresh()
        {
            if (busy) { ShowRelay(); return; }
            if (Window.WindowState == WindowState.Minimized && state == RelayState.Off) return;     // nothing to do during a match
            busy = true;
            try
            {
                GamePing g = await Task.Run(() => GamePing.Read(logs, ChartPoints));
                via = await Task.Run(() => OtherTunnel.Find());
                if (dark != WindowsIsDark) Theme(!dark);
                ShowGame(g, DateTime.Now);
                if (state == RelayState.On || state == RelayState.NoReply) await Check();
                ShowRelay();
            }
            finally { busy = false; }
        }

        async Task Check()
        {
            if (!relay.Running && settings.HasServer && keys.Ready)
                relay.Start(settings.Server + ":" + Settings.RelayPort, keys.Relay);
            misses = await Tunnel.Answers() ? 0 : misses + 1;
            if (state != RelayState.On && state != RelayState.NoReply) return;      // turned off meanwhile
            if (misses == 0 && state == RelayState.NoReply) Set(RelayState.On, null);
            if (misses >= 4 && state == RelayState.On)
                Set(RelayState.NoReply, "The server stopped answering. If it doesn't come back, turn the relay off to play over your normal connection.");
        }

        async Task TurnOn()
        {
            via = await Task.Run(() => OtherTunnel.Find());
            if (via != null) { ShowRelay(); return; }
            if (GamePing.InMatch && !Ask("You're in a match. Turning the relay on can disconnect you for a moment. Turn it on now?")) return;
            Set(RelayState.Starting, "Looking for the fastest paths…");
            try { relay.Start(settings.Server + ":" + Settings.RelayPort, keys.Relay); }
            catch (Win32Exception) { Set(RelayState.Off, "pathrelay.exe is missing. It belongs in the same folder as this app."); return; }
            if (!await Until(() => relay.Answering || !relay.Running, 8) || !relay.Answering)
            {
                string why = relay.Error;
                relay.Stop();
                Set(RelayState.Off, why ?? "The server didn't answer. Check the address, and that the server is running.");
                return;
            }
            Set(RelayState.Starting, "Allow the Windows permission prompt to switch WireGuard on.");
            bool allowed = await Tunnel.Elevated(Tunnel.UpCommand(keys.Conf));
            if (!allowed) { relay.Stop(); Set(RelayState.Off, "Permission was declined, so nothing was changed."); return; }
            Set(RelayState.Starting, "Connecting…");
            bool ok = await Until(() => Tunnel.IsUp, 15);
            for (int i = 0; ok && i < 8; i++)
            {
                if (await Tunnel.Answers()) { misses = 0; Editing = false; Set(RelayState.On, null); return; }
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

        void CopySetup()
        {
            try { Clipboard.SetText(keys.ServerSetup()); copied = true; message = null; }
            catch (ExternalException) { message = "Windows didn't let the app copy. Try again."; }
            ShowRelay();
        }

        /// <summary>Installs WireGuard with Windows' own installer in a visible window, or opens its website.</summary>
        void InstallWireGuard()
        {
            try { System.Diagnostics.Process.Start("winget.exe", "install --exact --id WireGuard.WireGuard"); return; }
            catch (Win32Exception) { }
            try { System.Diagnostics.Process.Start("https://www.wireguard.com/install/"); }
            catch (Win32Exception) { message = "Your browser didn't open. Go to wireguard.com/install"; ShowRelay(); }
        }

        void TrySave()
        {
            try { settings.Save(); }
            catch (IOException) { }                      // the settings still work until the app closes
            catch (UnauthorizedAccessException) { }
        }

        void Set(RelayState s, string text) { state = s; message = text; ShowRelay(); }

        Brush Speed(double ms) { return Paint(ms < 70 ? "Fast" : ms < 100 ? "Slow" : "Bad"); }

        /// <summary>Draws League's ping. A reading older than 25 seconds means no match is running.</summary>
        public void ShowGame(GamePing g, DateTime now)
        {
            bool live = g != null && Math.Max(0, (now - g.Written).TotalSeconds) < 25;
            ping = live ? g.Latest : (double?)null;
            pingValue.Text = live ? g.Latest.ToString("0") : "No match running";
            pingValue.FontSize = live ? 60 : 34;
            pingValue.Foreground = live ? Speed(g.Latest) : Paint("Ink");
            pingUnit.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
            pingNote.Text = g == null ? (logs == null ? "League's logs weren't found on this PC." : "Your ping shows up here once a match starts.") : Summary(g, live);
            chartTitle.Text = live ? "Ping, last 5 minutes" : g != null ? "Ping, end of your last match" : "Ping history";
            chartNote.Text = g != null ? "Measured by League every 10 seconds." : "Nothing to show yet.";
            DrawChart(g, live);
        }

        static string Summary(GamePing g, bool live)
        {
            string low = g.Values.Min().ToString("0"), high = g.Values.Max().ToString("0");
            double minutes = (g.Values.Count - 1) / 6.0;
            string span = minutes < 1.5 ? "minute" : minutes.ToString("0") + " minutes";
            bool jumps = g.Values.Max() - g.Values.Min() > 40;
            string range = jumps ? "jumping between " + low + " and " + high + " ms" : "steady at " + (low == high ? low : low + " to " + high) + " ms";
            return live ? char.ToUpper(range[0]) + range.Substring(1) + " over the last " + span + "."
                : "Your last match was " + range + " in its last " + span + ".";
        }

        void DrawChart(GamePing g, bool live)
        {
            const double w = 282, h = 104;              // the rest of the canvas holds the labels
            chart.Children.Clear();
            double top = g == null ? 200 : Math.Max(200, g.Values.Max());
            Func<double, double> y = v => h - h * v / top;
            foreach (double mark in new[] { 0.0, 100, 200 })
            {
                chart.Children.Add(new Line { X1 = 0, X2 = w, Y1 = y(mark), Y2 = y(mark), Stroke = Paint("Faint"), StrokeThickness = 1 });
                if (mark == 0 || h * 100 / top > 16) Label(chart, mark == 0 ? "0 ms" : mark.ToString("0"), w + 8, y(mark) - 9, 40, TextAlignment.Left);
            }
            Label(chart, live || g == null ? "5 min ago" : "5 min before the end", 0, h + 6, 160, TextAlignment.Left);
            Label(chart, live || g == null ? "now" : "end", w - 60, h + 6, 60, TextAlignment.Right);
            if (g == null) return;
            double step = w / (ChartPoints - 1);
            int n = g.Values.Count;
            for (int i = 1; i < n; i++)
                chart.Children.Add(new Line
                {
                    X1 = w - step * (n - i), Y1 = y(g.Values[i - 1]), X2 = w - step * (n - 1 - i), Y2 = y(g.Values[i]),
                    Stroke = Speed(Math.Max(g.Values[i - 1], g.Values[i])), StrokeThickness = 3,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });
        }

        void Label(Canvas on, string text, double x, double y, double width, TextAlignment align)
        {
            var t = new TextBlock { Text = text, Width = width, TextAlignment = align, FontSize = 12, Foreground = Paint("Muted") };
            Canvas.SetLeft(t, x);
            Canvas.SetTop(t, y);
            on.Children.Add(t);
        }

        void ShowRelay() { ShowRelay(state, relay.Status, message, Ready, via); }

        /// <summary>Draws the route, the relay part and the setup list.</summary>
        public void ShowRelay(RelayState s, PathStatus status, string text, bool ready, string other)
        {
            bool off = s == RelayState.Off, can = off ? ready && other == null : s == RelayState.On || s == RelayState.NoReply;
            DrawRoute(off ? null : status, other);

            relayState.Text = off ? (ready ? "Relay is off" : "Set up your own relay") : s == RelayState.Starting ? "Turning the relay on"
                : s == RelayState.On ? "Relay is on" : s == RelayState.NoReply ? "Your server isn't answering" : "Turning the relay off";
            relayState.Foreground = Paint(s == RelayState.On ? "Fast" : s == RelayState.NoReply ? "Bad" : "Ink");
            if (off && ready && other != null) text = other + " is on. Turn it off first, because only one can carry your game.";
            else if (text == null && off) text = ready ? "Turn it on before champion select." : keyError ?? "Three steps, once. The app takes care of the keys.";
            messageText.Text = text ?? "";
            messageText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

            toggle.Visibility = off && !ready ? Visibility.Collapsed : Visibility.Visible;
            toggle.Content = off || s == RelayState.Starting ? "Turn on relay" : "Turn off relay";
            toggle.IsEnabled = can;
            toggle.Background = Paint(off && can ? "Action" : "Raised");
            toggle.Foreground = Paint(off && can ? "OnAction" : can ? "Ink" : "Muted");

            changeSetup.Visibility = off && ready ? Visibility.Visible : Visibility.Collapsed;
            changeSetup.Content = Editing ? "Hide setup" : "Change setup";
            setup.Visibility = off && (Editing || !ready) ? Visibility.Visible : Visibility.Collapsed;
            serverNote.Text = settings.HasServer ? "" : settings.Server == "" ? "Its IP address, like 203.0.113.7" : "This isn't a complete IP address yet.";
            serverNote.Visibility = settings.HasServer ? Visibility.Collapsed : Visibility.Visible;
            copyNote.Text = copied ? "Copied. Paste it in the start-up script box (Azure calls it Custom data)." : "Copy this text and paste it when you create the server. It sets everything up.";
            copySetup.IsEnabled = keys.Ready;
            wireGuardNote.Text = Tunnel.Installed ? "Installed" : "Free. It encrypts your game's traffic.";
            getWireGuard.Visibility = Tunnel.Installed ? Visibility.Collapsed : Visibility.Visible;
            Mark(serverMark, settings.HasServer);
            Mark(copyMark, copied || settings.HasServer);
            Mark(wireGuardMark, Tunnel.Installed);
        }

        void Mark(Canvas on, bool done)
        {
            on.Children.Clear();
            on.Children.Add(new Ellipse { Width = 20, Height = 20, Stroke = Paint(done ? "Fast" : "Edge"), StrokeThickness = 2, Fill = done ? Paint("Fast") : null });
            if (done) on.Children.Add(new Polyline { Points = new PointCollection { new Point(5.5, 10.5), new Point(8.8, 13.6), new Point(14.5, 7) }, Stroke = Paint("Ground"), StrokeThickness = 2 });
        }

        /// <summary>
        /// Draws the way from this PC to the match server. The slower a route is, the longer the detour it is drawn with.
        /// </summary>
        void DrawRoute(PathStatus status, string other)
        {
            const double from = 8, relayX = 500, to = 692;
            route.Children.Clear();
            if (status != null && status.All.Count > 0)
            {
                List<double?> sorted = status.All.OrderBy(x => x ?? double.MaxValue).ToList();
                var used = new HashSet<int>();
                foreach (double? ms in status.InUse.Where(x => x != null))
                    for (int i = 0; i < sorted.Count; i++) if (sorted[i] == ms && used.Add(i)) break;
                for (int i = sorted.Count - 1; i >= 0; i--)             // the fastest go on top
                {
                    double detour = i * 2.5 + 24 * Math.Min(1, (sorted[i] ?? 300) / 300) - 24 * Math.Min(1, (sorted[0] ?? 300) / 300);
                    Way(from, relayX, i % 2 == 0 ? -detour : detour, sorted[i], used.Contains(i));
                }
                Way(relayX, to, 0, ping, true);
                Stop(relayX, "Your server", TextAlignment.Center);
                string[] times = status.InUse.Where(x => x != null).Select(x => x.Value.ToString("0")).ToArray();
                routeNote.Text = times.Length == 0 ? "None of the " + sorted.Count + " routes to your server answers."
                    : "The thick lines carry your game, at " + string.Join(" and ", times) + " ms to your server. " + sorted.Count(x => x < 70) + " of " + sorted.Count + " routes are under 70 ms.";
            }
            else if (other != null)
            {
                Way(from, to, 0, ping, ping != null);
                Stop(350, other, TextAlignment.Center);
                routeNote.Text = "Your game goes through " + other + ".";
            }
            else
            {
                Way(from, to, ping == null ? 0 : -60 * Math.Max(0, Math.Min(1, (ping.Value - 40) / 120)), ping, ping != null);
                routeNote.Text = "Your game takes your provider's normal route, which can jump during a match.";
            }
            Stop(from, "Your PC", TextAlignment.Left);
            Stop(to, "Match server", TextAlignment.Right);
        }

        const double RouteY = 66;

        /// <summary>One line on the route. Without a ping it is dotted.</summary>
        void Way(double x1, double x2, double detour, double? ms, bool used)
        {
            double bend = RouteY + detour * 4 / 3, dx = (x2 - x1) * 0.2;
            var figure = new PathFigure { StartPoint = new Point(x1, RouteY), IsFilled = false };
            figure.Segments.Add(new BezierSegment(new Point(x1 + dx, bend), new Point(x2 - dx, bend), new Point(x2, RouteY), true));
            route.Children.Add(new System.Windows.Shapes.Path
            {
                Data = new PathGeometry(new[] { figure }), Stroke = ms == null ? Paint("Edge") : Speed(ms.Value),
                StrokeThickness = used ? 5 : 1.5, Opacity = used || ms == null ? 1 : 0.6,
                StrokeDashArray = ms == null ? new DoubleCollection { 1, 3 } : null
            });
        }

        void Stop(double x, string name, TextAlignment align)
        {
            var dot = new Ellipse { Width = 16, Height = 16, Stroke = Paint("Ink"), StrokeThickness = 4, Fill = Paint("Field") };
            Canvas.SetLeft(dot, x - 8);
            Canvas.SetTop(dot, RouteY - 8);
            route.Children.Add(dot);
            var label = new TextBlock { Text = name, Width = 160, TextAlignment = align, FontWeight = FontWeights.SemiBold, Foreground = Paint("Ink") };
            Canvas.SetLeft(label, align == TextAlignment.Left ? x - 8 : align == TextAlignment.Right ? x + 8 - 160 : x - 80);
            Canvas.SetTop(label, 138);
            route.Children.Add(label);
        }
    }
}
