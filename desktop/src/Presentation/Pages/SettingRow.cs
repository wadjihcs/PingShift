using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>One setting: what it does, and a switch that counts at once.</summary>
    class SettingRow : Grid
    {
        const string Refused = "Windows didn't allow this change";
        readonly Theme theme;
        readonly string about;
        readonly Func<bool> get;
        readonly CheckBox on;
        readonly TextBlock note;

        /// <summary>last: whether no other row follows, so that it needs no line under it.</summary>
        public SettingRow(Theme theme, string name, string about, Func<bool> get, Action<bool> set, bool last)
        {
            this.theme = theme;
            this.about = about;
            this.get = get;
            Height = 112;
            note = new TextBlock { Style = theme.Find<Style>("Note") };
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 120, 0) };
            words.Children.Add(new TextBlock { Style = theme.Find<Style>("Heading"), FontSize = 20, LineHeight = 28, Text = name });
            words.Children.Add(note);
            on = new CheckBox { Style = theme.Find<Style>("Switch"), HorizontalAlignment = HorizontalAlignment.Right };
            AutomationProperties.SetName(on, name);
            on.Click += (o, e) =>
            {
                bool wanted = on.IsChecked == true;
                set(wanted);
                Show();
                if (get() != wanted) Say(Refused, Tone.White);
            };
            Children.Add(words);
            Children.Add(new Grip { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 91, 0) });
            Children.Add(on);
            if (!last) Underline();
            Show();
        }

        /// <summary>Shows what is true now, which may have changed outside the window.</summary>
        public void Show()
        {
            on.IsChecked = get();
            Say(about, Tone.Quiet);
        }

        void Say(string text, Tone tone)
        {
            note.Text = text;
            note.Foreground = theme.Paint(tone);
            AutomationProperties.SetHelpText(on, text);
        }

        void Underline()
        {
            Children.Add(new Rectangle { Width = 5, Height = 5, Fill = theme.Paint(Tone.Steel), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom });
            Children.Add(new Rectangle { Height = 1, Fill = theme.Paint(Tone.Gun), Margin = new Thickness(5, 0, 0, 2), VerticalAlignment = VerticalAlignment.Bottom });
        }
    }
}
