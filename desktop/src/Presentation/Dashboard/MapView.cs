using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PingShift.Domain;
using PingShift.UseCases;
using PingShift.UseCases.Ports;
using Path = System.Windows.Shapes.Path;

namespace PingShift.Presentation.Dashboard
{
    /// <summary>The map with the way from this PC to the match server, and the relay on it if one is used.</summary>
    class MapView
    {
        /// <summary>Where a relay server can be, as longitude and latitude.</summary>
        static readonly Dictionary<string, Point> Places = new Dictionary<string, Point>
        {
            { "Madrid", new Point(-3.7, 40.4) }, { "Marseille", new Point(5.4, 43.3) }, { "Paris", new Point(2.35, 48.86) }, { "Milan", new Point(9.2, 45.5) },
            { "Frankfurt", new Point(8.7, 50.1) }, { "Zurich", new Point(8.5, 47.4) }, { "Amsterdam", new Point(4.9, 52.4) }, { "London", new Point(-0.1, 51.5) }, { "Warsaw", new Point(21, 52.2) }
        };
        static readonly Point Home = new Point(3.06, 36.75), Match = new Point(2.35, 48.86);     // Algiers, and the city ShadowPing names for this server

        readonly Theme theme;
        readonly View view;
        readonly Canvas map;
        readonly Path dots;
        readonly Ellipse glow;
        readonly RadioButton region, worldwide;
        readonly Comparison comparison;
        readonly Geometry near, far;
        Status shown;

        public MapView(Theme theme, IAssets assets)
        {
            this.theme = theme;
            view = theme.Load("Map.xaml");
            map = view.Get<Canvas>("Map");
            dots = view.Get<Path>("Dots");
            glow = view.Get<Ellipse>("Glow");
            region = view.Get<RadioButton>("Region");
            worldwide = view.Get<RadioButton>("World");
            comparison = new Comparison(theme, view.Get<StackPanel>("Comparison"));
            using (var r = new StreamReader(assets.Open("dots.txt"))) { near = Shape(r.ReadLine()); far = Shape(r.ReadLine()); }
            region.Checked += (o, e) => DrawMap();
            worldwide.Checked += (o, e) => DrawMap();
        }

        static Geometry Shape(string text)
        {
            Geometry g = Geometry.Parse(text);
            g.Freeze();
            return g;
        }

        public FrameworkElement Root { get { return view.Root; } }

        public bool World
        {
            get { return worldwide.IsChecked == true; }
            set { (value ? worldwide : region).IsChecked = true; }
        }

        public void Draw(Status status)
        {
            shown = status;
            comparison.Draw(status);
            DrawMap();
        }

        Point At(Point place)
        {
            return World ? new Point((place.X + 170) * 620 / 350, (78 - place.Y) * 360 / 135) : new Point((place.X + 26) * 10, (55.2 - place.Y) * 360 / 26.7);
        }

        // Another program's server can be anywhere, so its place on the map is only a guess.
        Point RelayPlace()
        {
            Point known;
            return !shown.Blocked && Places.TryGetValue(shown.Access.Server.City, out known) ? At(known) : World ? new Point(290, 96) : new Point(214, 176);
        }

        void DrawMap()
        {
            if (shown == null) return;
            bool dead = shown.State == RelayState.NoReply, helped = shown.Helped;
            Tone way = dead ? Tone.Bad : Tone.Cyan, normal = shown.Live && !helped ? Theme.ToneOf(shown.PingGrade) : helped ? Tone.Mid : Tone.Dim;
            dots.Data = World ? far : near;
            dots.StrokeThickness = World ? 3.2 : 4;
            glow.ShowIf(helped && !dead && !World);
            map.Children.Clear();
            Point home = At(Home), match = At(Match), relay = RelayPlace();
            bool same = (relay - match).Length < 14;
            // The curve's bend is only there to keep the two routes apart. The real cables are not known.
            Curve(home, match, World ? 0.5 : 0.62, helped ? 0.35 : 1, normal, true);
            if (helped)
            {
                Curve(home, relay, -0.18, 1, way, false);
                if (!same) Curve(relay, match, -0.18, 1, way, false);
            }
            double radius = World ? 4 : 6;
            Node(home, radius, Tone.Ink);
            Node(match, radius, Tone.Ink);
            if (helped && (World || !same)) Node(relay, radius, way);
            if (!World) DrawNames(home, match, relay, same, normal);
        }

        void DrawNames(Point home, Point match, Point relay, bool same, Tone normal)
        {
            Name("Your PC", home, 13, 3, Tone.Ink, false);
            Name(same && shown.Helped ? "Relay and match server" : "Match server", match, 13, -14, Tone.Ink, false);
            if (!shown.Helped) Name("Normal route", new Point(match.X + 58, (home.Y + match.Y) / 2 - 8), 13, 0, normal, false);
            else if (!same)
            {
                bool left = relay.X < match.X;
                string city = shown.Access.Server.City;
                Name(shown.Blocked ? shown.Other : city == "" ? "Your server" : "Relay, " + city, relay, left ? -13 : 13, -9, Tone.Ink, left);
            }
        }

        void Curve(Point a, Point b, double bend, double opacity, Tone tone, bool dotted)
        {
            Vector d = b - a;
            var middle = new Point((a.X + b.X) / 2 - d.Y * bend, (a.Y + b.Y) / 2 + d.X * bend);
            var figure = new PathFigure { StartPoint = a, IsFilled = false };
            figure.Segments.Add(new QuadraticBezierSegment(middle, b, true));
            map.Children.Add(new Path
            {
                Data = new PathGeometry(new[] { figure }), Stroke = theme.Paint(tone), StrokeThickness = dotted ? 2.5 : 3, Opacity = opacity,
                StrokeDashArray = dotted ? new DoubleCollection { 0.5, 2.6 } : null, StrokeDashCap = PenLineCap.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }

        void Node(Point at, double radius, Tone tone)
        {
            map.Put(new Ellipse { Width = radius * 2, Height = radius * 2, Stroke = theme.Paint(tone), StrokeThickness = 3, Fill = theme.Paint(Tone.Base) }, at.X - radius, at.Y - radius);
        }

        void Name(string text, Point at, double dx, double dy, Tone tone, bool toTheLeft)
        {
            var words = new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = theme.Paint(tone) };
            var box = new Border { Background = theme.Paint(Tone.Card), Opacity = 0.92, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 1), Child = words };
            box.Measure(new Size(300, 50));
            map.Put(box, at.X + dx - (toTheLeft ? box.DesiredSize.Width : 0), at.Y + dy);
        }
    }
}
