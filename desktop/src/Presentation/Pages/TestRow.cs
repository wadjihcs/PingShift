using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Skippr.Domain;

namespace Skippr.Presentation.Pages
{
    /// <summary>One place of the lag test: its name, and what was measured there.</summary>
    class TestRow : Grid
    {
        static readonly double[] Columns = { 44, 164, 122, 124, 208 };
        static readonly string Unknown = new Finding(Grade.None, "").Loss;
        readonly Theme theme;
        readonly TextBlock ping, loss, result;
        readonly Scanner scanner = new Scanner { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };

        public TestRow(Theme theme, string name)
        {
            this.theme = theme;
            Height = TestTrack.Row;
            foreach (double wide in Columns) ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wide) });
            TextBlock title = Cell(1);
            title.Text = name;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = theme.Paint(Tone.White);
            ping = Cell(2);
            loss = Cell(3);
            result = Cell(4);
            SetColumn(scanner, 2);
            SetColumnSpan(scanner, 2);
            Children.Add(scanner);
        }

        TextBlock Cell(int column)
        {
            var text = new TextBlock { Style = theme.Find<Style>("Note"), VerticalAlignment = VerticalAlignment.Center };
            SetColumn(text, column);
            Children.Add(text);
            return text;
        }

        /// <summary>What was measured. slow: whether it has to stand out.</summary>
        public void Show(Finding f, bool slow)
        {
            bool tested = f.Grade != Grade.None;
            Show(tested ? f.Ping : "", !tested ? "" : f.Loss == Unknown ? Unknown : f.Loss + " lost", f.Text, slow ? Tone.White : Tone.Silver);
            foreach (TextBlock t in new[] { ping, loss, result }) t.FontWeight = slow ? FontWeights.SemiBold : FontWeights.Normal;
        }

        /// <summary>It is being measured right now.</summary>
        public void Measure()
        {
            Say("Measuring");
            scanner.Visibility = Visibility.Visible;
            scanner.Moving = true;
        }

        /// <summary>There is no result yet.</summary>
        public void Say(string why) { Show("", "", why, Tone.Quiet); }

        /// <summary>Whether what runs while it is measured may move.</summary>
        public bool Moving { set { scanner.Moving = value && scanner.Visibility == Visibility.Visible; } }

        void Show(string time, string lost, string text, Tone tone)
        {
            scanner.Moving = false;
            scanner.Visibility = Visibility.Collapsed;
            ping.Text = time;
            loss.Text = lost;
            result.Text = text;
            ping.Foreground = loss.Foreground = result.Foreground = theme.Paint(tone);
            foreach (TextBlock t in new[] { ping, loss, result }) t.FontWeight = FontWeights.Normal;
        }
    }
}
