using System;
using System.Windows;
using System.Windows.Controls;
using PingShift.UseCases;

namespace PingShift.Presentation.Dashboard
{
    /// <summary>The line on the map that compares the ping with and without help. It needs a match over the normal route to compare with.</summary>
    class Comparison
    {
        readonly Theme theme;
        readonly StackPanel panel;

        public Comparison(Theme theme, StackPanel panel)
        {
            this.theme = theme;
            this.panel = panel;
        }

        public void Draw(Status s)
        {
            panel.Children.Clear();
            panel.ToolTip = null;
            if (!s.Live) { Say(Wording.Match(s), Tone.Dim); return; }
            bool compared = s.Helped && s.Normal > 0;
            if (compared)
            {
                Say(s.Normal.ToString("0") + " ms (ISP)", Tone.Dim);
                Say("→", Tone.Dim);
            }
            Say(Wording.Ping(s) + " (" + (s.Blocked ? s.Other : s.Helped ? "Relayed" : "ISP") + ")", Tone.Ink);
            if (!compared) return;
            double saved = Math.Round(s.Normal) - Math.Round(s.Match.Last.Ping);
            panel.Children.Add(new Border
            {
                Background = theme.Paint(saved >= 0 ? Tone.Good : Tone.Bad), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 0, 8, 1), Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = (saved >= 0 ? "-" : "+") + Math.Abs(saved).ToString("0") + " ms", Foreground = theme.Paint(Tone.Black), FontWeight = FontWeights.SemiBold }
            });
            panel.ToolTip = "ISP is your average in the last match without help.";
        }

        void Say(string text, Tone tone) { panel.Children.Add(new TextBlock { Text = text, Foreground = theme.Paint(tone), Margin = new Thickness(0, 0, 10, 0) }); }
    }
}
