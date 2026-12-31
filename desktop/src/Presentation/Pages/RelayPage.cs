using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Pages
{
    /// <summary>What the relay consists of, and how fast each of its routes is.</summary>
    public class RelayPage : IPage
    {
        const string BadKeys = "Something is wrong with the";
        readonly Theme theme;
        readonly View view;
        readonly StackPanel parts, measured;
        readonly TextBlock partsNote, title, intro, note;
        readonly Canvas routes;

        public RelayPage(Theme theme)
        {
            this.theme = theme;
            view = theme.Load("Relay.xaml");
            parts = view.Get<StackPanel>("Parts");
            measured = view.Get<StackPanel>("Measured");
            partsNote = view.Get<TextBlock>("PartsNote");
            title = view.Get<TextBlock>("RoutesTitle");
            intro = view.Get<TextBlock>("RoutesIntro");
            note = view.Get<TextBlock>("RoutesNote");
            routes = view.Get<Canvas>("Routes");
        }

        public string Title { get { return "Relay"; } }
        public string Icon { get { return "IcoRelay"; } }
        public FrameworkElement View { get { return view.Root; } }

        public void Draw(Status s)
        {
            RelayServer server = s.Access.Server;
            string problem = s.Access.KeyError;
            parts.Children.Clear();
            Part("Your keys", problem == null ? "Made by the app" : BadKeys + "m", problem == null);
            Part("Your tunnel", s.Installed ? "Installed" : "Installs itself the first time you turn the relay on", s.Installed);
            Part("Server", !server.Exists ? "Not added yet" : server.City == "" ? "Built in" : "Built in, " + server.City, server.Exists);
            partsNote.Text = problem ?? (s.Ready ? "Nothing to set up. Use the power button on the Dashboard."
                : "You don't have to do anything here. The power button starts working when a server is added to the app.");

            bool show = s.Paths != null && s.Paths.All.Count > 0;
            measured.ShowIf(show);
            title.Text = show ? s.Paths.All.Count + " routes to your server" : problem != null ? BadKeys + " keys" : "How it works";
            intro.Text = problem ?? (show ? "The two brightest carry your game. " + Product.Name + " changes them by itself when another one gets faster."
                : "Your provider sends each connection over a different link, and some are crowded. " + Product.Name + " opens 16 connections to your server, "
                + "measures them four times a second and sends your game over the two fastest.");
            if (show) DrawRoutes(s.Paths);
        }

        void DrawRoutes(PathStatus paths)
        {
            routes.Children.Clear();
            List<double?> sorted = paths.All.OrderBy(x => x ?? double.MaxValue).ToList();
            var used = new HashSet<int>();
            foreach (double ms in paths.Answers)
                for (int i = 0; i < sorted.Count; i++) if (sorted[i] == ms && used.Add(i)) break;
            double top = Math.Max(200, sorted.Max(x => x ?? 0)), slot = routes.Width / sorted.Count;
            for (int i = 0; i < sorted.Count; i++)
            {
                double? ms = sorted[i];
                Brush colour = ms == null ? theme.Paint(Tone.Rim) : theme.Paint(Grades.Ping(ms.Value));
                routes.Bar(i * slot, slot - 6, Math.Max(4, routes.Height * (ms ?? 0) / top), colour, used.Contains(i) ? 1 : 0.4);
            }
            note.Text = sorted[0] == null ? "None of them answers."
                : sorted.Count(x => x < Grades.GoodPing) + " of " + sorted.Count + " are under " + Grades.GoodPing + " ms. The fastest takes " + sorted[0].Value.ToString("0") + " ms.";
        }

        void Part(string name, string about, bool done)
        {
            var mark = new Canvas { Width = 20, Height = 20, Margin = new Thickness(0, 1, 12, 0), VerticalAlignment = VerticalAlignment.Top };
            mark.Children.Add(new Ellipse { Width = 20, Height = 20, Stroke = theme.Paint(done ? Tone.Good : Tone.Rim), StrokeThickness = 2, Fill = done ? theme.Paint(Tone.Good) : null });
            if (done) mark.Children.Add(new Polyline { Points = new PointCollection { new Point(5.5, 10.5), new Point(8.8, 13.6), new Point(14.5, 7) }, Stroke = theme.Paint(Tone.Black), StrokeThickness = 2 });
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 16) };
            row.Children.Add(mark);
            row.Children.Add(Drawing.Stack(theme.Strong(name), theme.Note(about)));
            parts.Children.Add(row);
        }
    }
}
