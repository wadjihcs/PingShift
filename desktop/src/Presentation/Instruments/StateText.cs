using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Presentation.Steel;
using Skippr.UseCases;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The state in words, under the dial.</summary>
    class StateText
    {
        const int Room = 2;         // lines, between the title and the display
        readonly Theme theme;
        readonly TextBlock title, line;
        string said;

        public StateText(View view, Theme theme)
        {
            this.theme = theme;
            title = view.Get<TextBlock>("State");
            line = view.Get<TextBlock>("Line");
        }

        public void Show(Status s)
        {
            string state = Wording.Title(s), more = Wording.Line(s), spoken = state + ". " + more;
            if (AutomationProperties.GetName(title) == spoken) return;
            title.Text = state;
            // A number and its unit stay together.
            line.Text = Regex.Replace(more, @"(?<=\d) (?=ms|%)", "\u00A0");
            line.Padding = new Thickness(Spare(line.Text) / 2, 0, Spare(line.Text) / 2, 0);
            line.ToolTip = Lines(line.Text, line.Width) > Room ? more : null;
            // A screen reader says both in one go when they change, but not each time only a number in them does.
            AutomationProperties.SetName(title, spoken);
            AutomationPeer reader = UIElementAutomationPeer.FromElement(title);
            string kind = Regex.Replace(spoken, @"\d+", "");
            if (reader != null && kind != said) reader.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            said = kind;
        }

        // How much narrower the text can be without needing another line. Then no single word is left over for the last one.
        double Spare(string text)
        {
            int lines = Lines(text, line.Width);
            double spare = 0;
            while (lines == Room && Lines(text, line.Width - spare - 4) == lines) spare += 4;
            return spare;
        }

        int Lines(string text, double width)
        {
            FormattedText words = Draw.Measure(theme.Text, text, line.FontSize, false, Brushes.Black);
            double one = words.Height;
            words.MaxTextWidth = width;
            return (int)Math.Round(words.Height / one);
        }
    }
}
