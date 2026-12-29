// Everything that is drawn in the window. It only shows what was measured: before that, it says that there is nothing yet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace PingShift
{
    public partial class Ui
    {
        /// <summary>Where a relay server can be, as longitude and latitude.</summary>
        static readonly Dictionary<string, Point> Places = new Dictionary<string, Point>
        {
            { "Madrid", new Point(-3.7, 40.4) }, { "Marseille", new Point(5.4, 43.3) }, { "Paris", new Point(2.35, 48.86) }, { "Milan", new Point(9.2, 45.5) },
            { "Frankfurt", new Point(8.7, 50.1) }, { "Zurich", new Point(8.5, 47.4) }, { "Amsterdam", new Point(4.9, 52.4) }, { "London", new Point(-0.1, 51.5) }, { "Warsaw", new Point(21, 52.2) }
        };
        static readonly Point Home = new Point(3.06, 36.75), Match = new Point(2.35, 48.86);     // Algiers, and the city ShadowPing names for this server

        Dictionary<string, Tuple<RadioButton, FrameworkElement>> pages;
        TextBlock badge, matchNote, stateText, why, pingTitle, pingValue, jitterValue, jitterNote, lossValue, lossNote, routeName, routeNote, searchHint,
            setupTitle, wireGuardNote, copyNote, serverNote, relayTitle, relayNote, routesNote;
        Canvas map, spark, lossBars, routes, wireGuardMark, copyMark, serverMark;
        Button power, setupLink, getWireGuard, copySetup, runTest, minWindow, maxWindow, closeWindow;
        RadioButton viewNear, viewWorld;
        CheckBox setStart, setNotify, setTray;
        TextBox search, server;
        Path dots, spinner;
        Ellipse badgeDot, mapGlow, powerGlow;
        StackPanel pill;
        WrapPanel gamePanel, cities;
        Grid results;
        Viewbox fit;
        Geometry[] dotMaps;
        List<Game> games;
        readonly Dictionary<string, ImageSource> pictures = new Dictionary<string, ImageSource>();
        bool testing;

        T Get<T>(string name) where T : class
        {
            var part = Window.FindName(name) as T;
            if (part == null) throw new InvalidOperationException("Window.xaml has no " + name);
            return part;
        }

        void FindParts()
        {
            pages = new Dictionary<string, Tuple<RadioButton, FrameworkElement>>();
            foreach (var p in new[] { "Dash", "Games", "Relay", "Test", "Set" }) pages[p.ToLower()] = Tuple.Create(Get<RadioButton>("Nav" + p), Get<FrameworkElement>("Page" + p));
            badge = Get<TextBlock>("Badge"); matchNote = Get<TextBlock>("MatchNote"); stateText = Get<TextBlock>("State"); why = Get<TextBlock>("Why");
            pingTitle = Get<TextBlock>("PingTitle"); pingValue = Get<TextBlock>("PingValue"); jitterValue = Get<TextBlock>("JitterValue"); jitterNote = Get<TextBlock>("JitterNote");
            lossValue = Get<TextBlock>("LossValue"); lossNote = Get<TextBlock>("LossNote"); routeName = Get<TextBlock>("RouteName"); routeNote = Get<TextBlock>("RouteNote");
            searchHint = Get<TextBlock>("SearchHint"); setupTitle = Get<TextBlock>("SetupTitle"); wireGuardNote = Get<TextBlock>("WireGuardNote"); copyNote = Get<TextBlock>("CopyNote");
            serverNote = Get<TextBlock>("ServerNote"); relayTitle = Get<TextBlock>("RelayTitle"); relayNote = Get<TextBlock>("RelayNote"); routesNote = Get<TextBlock>("RoutesNote");
            map = Get<Canvas>("Map"); spark = Get<Canvas>("Spark"); lossBars = Get<Canvas>("LossBars"); routes = Get<Canvas>("Routes");
            wireGuardMark = Get<Canvas>("WireGuardMark"); copyMark = Get<Canvas>("CopyMark"); serverMark = Get<Canvas>("ServerMark");
            power = Get<Button>("Power"); setupLink = Get<Button>("SetupLink"); getWireGuard = Get<Button>("GetWireGuard"); copySetup = Get<Button>("CopySetup"); runTest = Get<Button>("RunTest");
            minWindow = Get<Button>("MinWindow"); maxWindow = Get<Button>("MaxWindow"); closeWindow = Get<Button>("CloseWindow");
            viewNear = Get<RadioButton>("ViewNear"); viewWorld = Get<RadioButton>("ViewWorld");
            setStart = Get<CheckBox>("SetStart"); setNotify = Get<CheckBox>("SetNotify"); setTray = Get<CheckBox>("SetTray");
            search = Get<TextBox>("Search"); server = Get<TextBox>("Server"); dots = Get<Path>("Dots"); spinner = Get<Path>("Spinner");
            badgeDot = Get<Ellipse>("BadgeDot"); mapGlow = Get<Ellipse>("MapGlow"); powerGlow = Get<Ellipse>("PowerGlow"); pill = Get<StackPanel>("Pill");
            gamePanel = Get<WrapPanel>("Games"); cities = Get<WrapPanel>("Cities"); results = Get<Grid>("Results"); fit = Get<Viewbox>("Fit");
            using (var r = new StreamReader(Resource("dots.txt")))
                dotMaps = new[] { Geometry.Parse(r.ReadLine()), Geometry.Parse(r.ReadLine()) };
            foreach (Geometry g in dotMaps) g.Freeze();
        }

        /// <summary>Opens a page: dash, games, relay, test or set.</summary>
        public void Go(string page)
        {
            foreach (var p in pages) p.Value.Item2.Visibility = p.Key == page ? Visibility.Visible : Visibility.Collapsed;
            pages[page].Item1.IsChecked = true;
            if (page == "games" && games == null) { Task load = LoadGames(); }
        }

        Brush Speed(double ms) { return Paint(ms < 60 ? "Good" : ms <= 90 ? "Mid" : "Bad"); }

        /// <summary>Draws everything for a state of the relay. "other" is another program that carries the game.</summary>
        public void Draw(RelayState s, PathStatus status, string text, bool ready, string other)
        {
            bool off = s == RelayState.Off, on = s == RelayState.On, wait = s == RelayState.Starting || s == RelayState.Stopping;
            shown = s; shownOther = off ? other : null;
            badge.Text = live ? "League of Legends, in a match" : "No match running";
            badgeDot.Fill = Paint(live ? "Good" : "Rim");
            matchNote.Text = live ? "Match running" : "No match running";

            bool blocked = off && other != null;
            stateText.Text = wait ? (s == RelayState.Starting ? "Connecting" : "Disconnecting") : on ? "Connected" : s == RelayState.NoReply ? "Server not answering"
                : blocked ? other + " is on" : ready ? "Connect" : "Not set up";
            stateText.Foreground = Paint(on || blocked ? "Cyan" : s == RelayState.NoReply ? "Bad" : "Ink");
            why.Text = text ?? (on ? "Your game uses the fastest routes." : blocked ? (ready ? "Turn it off to use your own relay." : "It carries your game right now.")
                : ready ? "Do it before champion select." : "The relay needs a server first.");
            power.IsEnabled = !wait && !(blocked && ready);
            power.Foreground = Paint(on ? "Cyan" : s == RelayState.NoReply ? "Bad" : "Dim");
            power.BorderBrush = on ? Paint("Cyan") : wait ? Paint("Edge") : s == RelayState.NoReply ? Paint("Bad") : Paint("Rim");
            power.Background = on ? new SolidColorBrush(Color.FromRgb(0x0B, 0x24, 0x30)) : Paint("Raised");
            System.Windows.Automation.AutomationProperties.SetName(power, on || s == RelayState.NoReply ? "Turn off relay" : ready ? "Turn on relay" : "Set up your relay");
            powerGlow.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            Spin(wait);
            setupLink.Visibility = off && !ready ? Visibility.Visible : Visibility.Collapsed;

            DrawNumbers();
            routeName.Text = on || s == RelayState.NoReply ? "Your relay" : blocked ? other : "Normal";
            string[] times = status == null ? new string[0] : status.InUse.Where(x => x != null).Select(x => x.Value.ToString("0")).ToArray();
            routeNote.Text = s == RelayState.NoReply ? "No route answers" : on ? (times.Length == 0 ? "Measuring the routes" : "Routes at " + string.Join(" and ", times) + " ms")
                : blocked ? "Its server's place on the map is a guess" : "Your provider picks the route";
            DrawPill(on || s == RelayState.NoReply);
            DrawMap();
            DrawSetup(status, on);
            DrawTray();
        }

        RelayState shown;
        string shownOther;

        void Spin(bool go)
        {
            bool was = spinner.Visibility == Visibility.Visible;
            spinner.Visibility = go ? Visibility.Visible : Visibility.Collapsed;
            if (go == was) return;
            var turn = (RotateTransform)spinner.RenderTransform;
            if (turn.IsFrozen) spinner.RenderTransform = turn = turn.Clone();
            turn.BeginAnimation(RotateTransform.AngleProperty, go ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever } : null);
        }

        // ---- The four cards

        void DrawNumbers()
        {
            spark.Children.Clear();
            lossBars.Children.Clear();
            pingTitle.Text = live || game == null ? "Ping" : "Ping, last match";
            if (game == null)
            {
                pingValue.Text = jitterValue.Text = lossValue.Text = "–";
                pingValue.Foreground = jitterValue.Foreground = lossValue.Foreground = Paint("Dim");
                jitterNote.Text = lossNote.Text = logs == null ? "League's logs weren't found" : "Shows up in your next match";
                return;
            }
            double jitter = game.Jitter.Last(), loss = game.LossPercent;
            pingValue.Text = game.Latest.ToString("0");
            jitterValue.Text = jitter.ToString("0.0", Dot);
            lossValue.Text = loss.ToString(loss > 0 && loss < 0.1 ? "0.00" : "0.0", Dot);
            pingValue.Foreground = live ? Speed(game.Latest) : Paint("Dim");
            jitterValue.Foreground = live ? Paint(jitter < 5 ? "Good" : jitter < 15 ? "Mid" : "Bad") : Paint("Dim");
            lossValue.Foreground = live ? Paint(loss < 0.5 ? "Good" : loss < 2 ? "Mid" : "Bad") : Paint("Dim");
            int minutes = Math.Max(1, (int)Math.Round(game.Values.Count / 6.0));
            string span = live ? "last " + (minutes == 1 ? "minute" : minutes + " min") : "last match";
            jitterNote.Text = game.StablePercent.ToString("0") + "% stable, " + span;
            lossNote.Text = char.ToUpper(span[0]) + span.Substring(1);

            // The ping line keeps its whole five minutes, so a short match fills only the right part.
            double w = spark.Width, h = spark.Height, top = Math.Max(150, game.Values.Max() * 1.05), step = w / (Points - 1);
            int n = game.Values.Count;
            var line = new PointCollection(game.Values.Select((v, i) => new Point(w - step * (n - 1 - i), h - (h - 4) * v / top)));
            Brush colour = live ? Speed(game.Latest) : Paint("Dim");
            var area = new PointCollection(line);
            area.Add(new Point(w, h));
            area.Add(new Point(line[0].X, h));
            spark.Children.Add(new Polygon { Points = area, Fill = colour, Opacity = 0.16 });
            spark.Children.Add(new Polyline { Points = line, Stroke = colour, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round });

            double slot = lossBars.Width / Points;
            for (int i = 0; i < Points; i++)
            {
                int at = i - (Points - n);
                double share = at < 0 || game.Sent[at] <= 0 ? 0 : 100 * game.Lost[at] / game.Sent[at];
                double height = share == 0 ? 5 : Math.Min(22, 8 + share * 3);
                Box(lossBars, i * slot, lossBars.Height - height, slot - 2, height, at < 0 ? Paint("Edge") : share == 0 ? Paint(live ? "Good" : "Rim") : Paint(share < 2 ? "Mid" : "Bad"));
            }
        }

        static readonly System.Globalization.CultureInfo Dot = System.Globalization.CultureInfo.InvariantCulture;

        static void Box(Canvas on, double x, double y, double width, double height, Brush fill)
        {
            var r = new Rectangle { Width = width, Height = height, RadiusX = 1, RadiusY = 1, Fill = fill };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            on.Children.Add(r);
        }

        /// <summary>The comparison above the map. It needs a match over the normal route to compare with.</summary>
        void DrawPill(bool on)
        {
            pill.Children.Clear();
            pill.ToolTip = null;
            if (!live) { Say("No match running", "Dim"); return; }
            string now = game.Latest.ToString("0") + " ms";
            string name = on ? "Relayed" : shownOther;
            if (name == null) { Say(now + " (ISP)", "Ink"); return; }
            if (settings.Normal <= 0) { Say(now + " (" + name + ")", "Ink"); return; }
            double saved = Math.Round(settings.Normal) - Math.Round(game.Latest);
            Say(settings.Normal.ToString("0") + " ms (ISP)", "Dim");
            Say("→", "Dim");
            Say(now + " (" + name + ")", "Ink");
            var tag = new Border { Background = Paint(saved >= 0 ? "Good" : "Bad"), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 0, 8, 1), Margin = new Thickness(0, 0, 8, 0) };
            tag.Child = new TextBlock { Text = (saved >= 0 ? "-" : "+") + Math.Abs(saved).ToString("0") + " ms", Foreground = Paint("Black"), FontWeight = FontWeights.SemiBold };
            pill.Children.Add(tag);
            pill.ToolTip = "ISP is your average in the last match without help.";
        }

        void Say(string text, string colour) { pill.Children.Add(new TextBlock { Text = text, Foreground = Paint(colour), Margin = new Thickness(0, 0, 10, 0) }); }

        // ---- The map

        Point At(Point place)
        {
            return viewWorld.IsChecked == true ? new Point((place.X + 170) * 620 / 350, (78 - place.Y) * 360 / 135) : new Point((place.X + 26) * 10, (55.2 - place.Y) * 360 / 26.7);
        }

        /// <summary>Draws the way from this PC to the match server, and the relay on it if one is used.</summary>
        void DrawMap()
        {
            if (map == null) return;
            bool world = viewWorld.IsChecked == true, dead = shown == RelayState.NoReply, helped = shown == RelayState.On || dead || shownOther != null;
            Brush way = Paint(dead ? "Bad" : "Cyan"), normal = live && !helped ? Speed(game.Latest) : Paint(helped ? "Mid" : "Dim");
            dots.Data = dotMaps[world ? 1 : 0];
            dots.StrokeThickness = world ? 3.2 : 4;
            mapGlow.Visibility = helped && !dead && !world ? Visibility.Visible : Visibility.Collapsed;
            map.Children.Clear();
            Point home = At(Home), match = At(Match);
            // The curve's bend is only there to keep the two routes apart. The real cables are not known.
            Curve(home, match, world ? 0.5 : 0.62, helped ? 0.35 : 1, normal, true);
            Point relayAt = shownOther == null && Places.ContainsKey(settings.City) ? At(Places[settings.City]) : world ? new Point(290, 96) : new Point(214, 176);
            bool same = (relayAt - match).Length < 14;
            if (helped)
            {
                Curve(home, relayAt, -0.18, 1, way, false);
                if (!same) Curve(relayAt, match, -0.18, 1, way, false);
            }
            if (world) { Node(home, 4, "Ink"); Node(match, 4, "Ink"); if (helped) Node(relayAt, 4, dead ? "Bad" : "Cyan"); return; }
            Node(home, 6, "Ink");
            Node(match, 6, "Ink");
            Name("Your PC", home, 13, 3, "Ink", false);
            Name(same && helped ? "Relay and match server" : "Match server", match, 13, -14, "Ink", false);
            if (!helped) Name("Normal route", new Point(match.X + 58, (home.Y + match.Y) / 2 - 8), 13, 0, !live ? "Dim" : game.Latest < 60 ? "Good" : game.Latest <= 90 ? "Mid" : "Bad", false);
            if (!helped || same) return;
            bool left = relayAt.X < match.X;
            Node(relayAt, 6, dead ? "Bad" : "Cyan");
            Name(shownOther ?? (settings.City == "" ? "Your server" : "Relay, " + settings.City), relayAt, left ? -13 : 13, -9, "Ink", left);
        }

        void Curve(Point a, Point b, double bend, double opacity, Brush stroke, bool dotted)
        {
            Vector d = b - a;
            var middle = new Point((a.X + b.X) / 2 - d.Y * bend, (a.Y + b.Y) / 2 + d.X * bend);
            var figure = new PathFigure { StartPoint = a, IsFilled = false };
            figure.Segments.Add(new QuadraticBezierSegment(middle, b, true));
            map.Children.Add(new Path
            {
                Data = new PathGeometry(new[] { figure }), Stroke = stroke, StrokeThickness = dotted ? 2.5 : 3, Opacity = opacity,
                StrokeDashArray = dotted ? new DoubleCollection { 0.5, 2.6 } : null, StrokeDashCap = PenLineCap.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }

        void Node(Point at, double radius, string colour)
        {
            var e = new Ellipse { Width = radius * 2, Height = radius * 2, Stroke = Paint(colour), StrokeThickness = 3, Fill = Paint("Base") };
            Canvas.SetLeft(e, at.X - radius);
            Canvas.SetTop(e, at.Y - radius);
            map.Children.Add(e);
        }

        void Name(string text, Point at, double dx, double dy, string colour, bool toTheLeft)
        {
            var box = new Border { Background = Paint("Card"), Opacity = 0.92, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 1) };
            box.Child = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Paint(colour) };
            box.Measure(new Size(300, 50));
            Canvas.SetLeft(box, at.X + dx - (toTheLeft ? box.DesiredSize.Width : 0));
            Canvas.SetTop(box, at.Y + dy);
            map.Children.Add(box);
        }

        // ---- Games

        /// <summary>Looks for the games and their pictures, away from the window's thread.</summary>
        public async Task LoadGames()
        {
            games = new List<Game>();
            List<Game> found = await Task.Run(() =>
            {
                List<Game> list = GameList.Find();
                foreach (Game g in list.Where(g => g.Art != null)) pictures[g.Name] = Picture(g);
                return list;
            });
            games = found;
            DrawGames();
        }

        static ImageSource Picture(Game g)
        {
            try
            {
                if (g.Icon)
                    using (Stream s = File.OpenRead(g.Art))
                    {
                        BitmapFrame biggest = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
                        biggest.Freeze();
                        return biggest;
                    }
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.DecodePixelWidth = 540;
                b.UriSource = new Uri(g.Art);
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch (IOException) { return null; }
            catch (NotSupportedException) { return null; }      // a damaged picture
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Draws the cards that match the search box.</summary>
        public void DrawGames()
        {
            if (games == null) return;
            gamePanel.Children.Clear();
            foreach (Game g in games.Where(g => g.Name.IndexOf(search.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
            {
                ImageSource picture;
                pictures.TryGetValue(g.Name, out picture);
                var art = new Grid { Height = 118, Background = Paint("Raised") };
                if (picture != null) art.Children.Add(new Image { Source = picture, Stretch = g.Icon ? Stretch.Uniform : Stretch.UniformToFill, Height = g.Icon ? 84 : double.NaN, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                else art.Children.Add(new TextBlock { Text = g.Name, FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                if (!g.Installed) art.Opacity = 0.55;
                var words = new StackPanel { Margin = new Thickness(14, 10, 14, 12) };
                words.Children.Add(new TextBlock { Text = g.Name, FontWeight = FontWeights.SemiBold, FontSize = 15 });
                words.Children.Add(new TextBlock { Text = g.Supported ? "Works with the relay" : "Relay not added yet", Foreground = Paint(g.Supported ? "Good" : "Mid"), FontSize = 13, Margin = new Thickness(0, 2, 0, 0) });
                words.Children.Add(new TextBlock { Text = g.Installed ? "Installed" : "Not installed", Foreground = Paint("Dim"), FontSize = 13 });
                var stack = new StackPanel();
                stack.Children.Add(art);
                stack.Children.Add(words);
                stack.Clip = new RectangleGeometry(new Rect(0, 0, 268, 400), 9, 9);
                gamePanel.Children.Add(new Border { Style = (Style)Window.Resources["CardBox"], Width = 270, Margin = new Thickness(0, 0, 12, 12), Child = stack });
            }
            if (gamePanel.Children.Count == 0 && games.Count > 0) gamePanel.Children.Add(new TextBlock { Text = "No game with that name here.", Foreground = Paint("Dim") });
        }

        // ---- Relay page

        void DrawSetup(PathStatus status, bool on)
        {
            bool ready = Ready;
            setupTitle.Text = ready ? "Setup is finished" : "Three steps, once";
            wireGuardNote.Text = Tunnel.Installed ? "Installed" : "Free. It encrypts your game's traffic.";
            getWireGuard.Visibility = Tunnel.Installed ? Visibility.Collapsed : Visibility.Visible;
            copyNote.Text = copied ? "Copied. Paste it in the start-up script box. Azure calls it Custom data." : "Copy this text and paste it when you create the server. It sets everything up, keys included.";
            copySetup.IsEnabled = keys.Ready;
            serverNote.Text = settings.HasServer ? "" : settings.Server == "" ? "Its IP address, like 203.0.113.7" : "This isn't a complete IP address yet.";
            serverNote.Visibility = settings.HasServer ? Visibility.Collapsed : Visibility.Visible;
            Mark(wireGuardMark, Tunnel.Installed);
            Mark(copyMark, copied || settings.HasServer);
            Mark(serverMark, settings.HasServer);

            routes.Children.Clear();
            bool show = status != null && status.All.Count > 0;
            routes.Visibility = routesNote.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            relayTitle.Text = show ? "16 routes to your server" : keyError != null ? "Something is wrong with the keys" : "How it works";
            relayNote.Text = keyError ?? (show ? "The two brightest carry your game. PingShift changes them by itself when another one gets faster."
                : "Your provider sends each connection over a different link, and some are crowded. PingShift opens 16 connections to your server, "
                + "measures them four times a second and sends your game over the two fastest.");
            if (!show) return;
            List<double?> sorted = status.All.OrderBy(x => x ?? double.MaxValue).ToList();
            var used = new HashSet<int>();
            foreach (double? ms in status.InUse.Where(x => x != null))
                for (int i = 0; i < sorted.Count; i++) if (sorted[i] == ms && used.Add(i)) break;
            double top = Math.Max(200, sorted.Max(x => x ?? 0)), slot = routes.Width / sorted.Count;
            for (int i = 0; i < sorted.Count; i++)
            {
                double height = sorted[i] == null ? 4 : Math.Max(4, routes.Height * sorted[i].Value / top);
                Box(routes, i * slot, routes.Height - height, slot - 6, height, sorted[i] == null ? Paint("Rim") : Speed(sorted[i].Value));
                routes.Children[routes.Children.Count - 1].Opacity = used.Contains(i) ? 1 : 0.4;
            }
            routesNote.Text = sorted.All(x => x == null) ? "None of them answers." : sorted.Count(x => x < 60) + " of " + sorted.Count + " are under 60 ms. The fastest takes " + sorted[0].Value.ToString("0") + " ms.";
        }

        void Mark(Canvas on, bool done)
        {
            on.Children.Clear();
            on.Children.Add(new Ellipse { Width = 20, Height = 20, Stroke = Paint(done ? "Good" : "Rim"), StrokeThickness = 2, Fill = done ? Paint("Good") : null });
            if (done) on.Children.Add(new Polyline { Points = new PointCollection { new Point(5.5, 10.5), new Point(8.8, 13.6), new Point(14.5, 7) }, Stroke = Paint("Black"), StrokeThickness = 2 });
        }

        // ---- Diagnostics

        static readonly string[] Steps = { "Your router", "Your provider", "Links abroad", "Your relay" };

        void ShowEmptyResults()
        {
            Table();
            for (int i = 0; i < Steps.Length; i++) Row(i, new Finding { Ping = "–", Loss = "–", Text = "Not tested yet", Grade = -1 });
        }

        void Table()
        {
            results.Children.Clear();
            results.RowDefinitions.Clear();
            results.ColumnDefinitions.Clear();
            foreach (double width in new double[] { 200, 170, 120 }) results.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            results.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i <= Steps.Length; i++) results.RowDefinitions.Add(new RowDefinition { Height = new GridLength(i == 0 ? 40 : 50) });
            string[] heads = { "Step", "Ping", "Loss", "Result" };
            for (int i = 0; i < 4; i++) Cell(0, i, new TextBlock { Text = heads[i], Foreground = Paint("Dim"), FontSize = 13 });
        }

        void Cell(int row, int column, FrameworkElement content)
        {
            content.Margin = new Thickness(18, 0, 0, 0);
            content.VerticalAlignment = VerticalAlignment.Center;
            content.HorizontalAlignment = HorizontalAlignment.Left;
            var box = new Border { Child = content, BorderBrush = Paint("Edge"), BorderThickness = new Thickness(0, row == 0 ? 0 : 1, 0, 0) };
            Grid.SetRow(box, row);
            Grid.SetColumn(box, column);
            results.Children.Add(box);
        }

        /// <summary>Fills in one line of the test. A null finding draws grey bars that pulse while it is measured.</summary>
        public void Row(int i, Finding f)
        {
            foreach (UIElement old in results.Children.Cast<UIElement>().Where(c => Grid.GetRow(c) == i + 1).ToList()) results.Children.Remove(old);
            Cell(i + 1, 0, new TextBlock { Text = Steps[i] });
            for (int c = 1; c < 4; c++)
            {
                if (f == null)
                {
                    var bar = new Rectangle { Width = 70, Height = 12, RadiusX = 4, RadiusY = 4, Fill = Paint("Raised") };
                    if (SystemParameters.ClientAreaAnimation)
                        bar.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromSeconds(0.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
                    Cell(i + 1, c, bar);
                    continue;
                }
                var t = new TextBlock { Text = c == 1 ? f.Ping : c == 2 ? f.Loss : f.Text };
                if (c < 3) t.FontFamily = (FontFamily)Window.Resources["Mono"];
                else t.Foreground = Paint(f.Grade < 0 ? "Dim" : f.Grade == 0 ? "Good" : f.Grade == 1 ? "Mid" : "Bad");
                Cell(i + 1, c, t);
            }
        }

        async Task RunTest()
        {
            if (testing) return;
            testing = true;
            runTest.IsEnabled = false;
            Table();
            for (int i = 0; i < Steps.Length; i++) Row(i, null);
            try
            {
                Row(0, await Diagnose.Router());
                Row(1, await Diagnose.Provider());
                Row(2, await Diagnose.Abroad());
                PathStatus s = relay.Status;
                double?[] used = s == null ? new double?[0] : s.InUse.Where(x => x != null).ToArray();
                Row(3, state != RelayState.On ? new Finding { Text = Ready ? "The relay is off" : "Not set up yet", Grade = -1 }
                    : used.Length == 0 ? new Finding { Text = "It doesn't answer", Loss = "100%", Grade = 2 }
                    : new Finding { Ping = used.Min().Value.ToString("0") + " ms", Text = used.Min() < 60 ? "Good" : "Slow", Grade = used.Min() < 60 ? 0 : 1 });
            }
            finally { testing = false; runTest.IsEnabled = true; }
        }
    }
}
