using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using PingShift.Domain;
using PingShift.UseCases;

namespace PingShift.Presentation.Dashboard
{
    /// <summary>The four cards under the map. They only show what was measured: before that, they say that there is nothing yet.</summary>
    class NumberCards
    {
        const int Points = Overview.Readings;
        static readonly CultureInfo Dot = CultureInfo.InvariantCulture;
        readonly Theme theme;
        readonly NumberCard ping, jitter, loss, route;
        readonly Canvas line = new Canvas { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = 196, Height = 60 };
        readonly Canvas bars = new Canvas { Width = 162, Height = 22, Margin = new Thickness(0, 0, 0, 8) };

        public NumberCards(Theme theme)
        {
            this.theme = theme;
            ping = new NumberCard(theme, "Ping", "ms") { Behind = line };
            jitter = new NumberCard(theme, "Jitter", "ms");
            loss = new NumberCard(theme, "Packet loss", "%", 5) { AboveNote = bars };
            route = new NumberCard(theme, "Active route");
            route.Value.FontSize = 24;
            route.Value.Margin = new Thickness(0, 6, 0, 0);
        }

        public IEnumerable<UIElement> All { get { return new[] { ping, jitter, loss, route }.Select(c => c.Root); } }

        public void Draw(Status s)
        {
            route.Value.Text = Wording.Route(s);
            route.Note = Wording.RouteNote(s);
            line.Children.Clear();
            bars.Children.Clear();
            ping.Title = s.Live || s.Match == null ? "Ping" : "Ping, last match";
            if (s.Match == null)
            {
                string why = s.HasLog ? "Shows up in your next match" : "League's logs weren't found";
                ping.ShowNothing("");
                jitter.ShowNothing(why);
                loss.ShowNothing(why);
                return;
            }
            Sample last = s.Match.Last;
            double lost = s.Match.LossPercent;
            string span = Wording.Span(s);
            ping.Show(last.Ping.ToString("0"), s.PingGrade);
            jitter.Show(last.Jitter.ToString("0.0", Dot), s.Live ? Grades.Jitter(last.Jitter) : Grade.None);
            loss.Show(lost.ToString(lost > 0 && lost < 0.1 ? "0.00" : "0.0", Dot), s.Live ? Grades.Loss(lost) : Grade.None);
            jitter.Note = s.Match.StablePercent.ToString("0") + "% stable, " + span;
            loss.Note = char.ToUpper(span[0]) + span.Substring(1);
            DrawLine(s.Match.Samples, theme.Paint(s.PingGrade));
            DrawBars(s.Match.Samples, s.Live);
        }

        // The ping line keeps its whole five minutes, so a short match fills only the right part.
        void DrawLine(List<Sample> samples, Brush colour)
        {
            double w = line.Width, h = line.Height, top = Math.Max(150, samples.Max(s => s.Ping) * 1.05), step = w / (Points - 1);
            var points = new PointCollection(samples.Select((s, i) => new Point(w - step * (samples.Count - 1 - i), h - (h - 4) * s.Ping / top)));
            var area = new PointCollection(points);
            area.Add(new Point(w, h));
            area.Add(new Point(points[0].X, h));
            line.Children.Add(new Polygon { Points = area, Fill = colour, Opacity = 0.16 });
            line.Children.Add(new Polyline { Points = points, Stroke = colour, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round });
        }

        // One bar for each reading: low if nothing was lost, higher the more was lost.
        void DrawBars(List<Sample> samples, bool live)
        {
            double slot = bars.Width / Points;
            int missing = Points - samples.Count;
            for (int i = 0; i < Points; i++)
            {
                double share = i < missing ? 0 : samples[i - missing].LossPercent;
                Tone tone = i < missing ? Tone.Edge : share == 0 ? (live ? Tone.Good : Tone.Rim) : share < 2 ? Tone.Mid : Tone.Bad;
                bars.Bar(i * slot, slot - 2, share == 0 ? 5 : Math.Min(bars.Height, 8 + share * 3), theme.Paint(tone));
            }
        }
    }
}
