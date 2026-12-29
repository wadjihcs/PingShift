using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PingShift.Domain;
using PingShift.UseCases;

namespace PingShift.Presentation.Tray
{
    /// <summary>The small window for the tray icon: ping, on and off, open and quit.</summary>
    public class MiniWindow
    {
        readonly Theme theme;
        readonly TextBlock ping, note;
        readonly Button power;

        public readonly Window Window;
        public event Action PowerPressed = delegate { }, OpenPressed = delegate { }, QuitPressed = delegate { };

        public MiniWindow(Theme theme)
        {
            this.theme = theme;
            ping = new TextBlock { FontFamily = theme.Mono, FontSize = 30, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0) };
            note = theme.Note("");
            note.Margin = new Thickness(0, 0, 0, 12);
            power = Make(8, () => PowerPressed());
            Button open = Make(8, () => OpenPressed()), quit = Make(0, () => QuitPressed());
            open.Content = "Open " + Product.Name;
            quit.Content = "Quit";
            Window = CornerWindow.Make(theme, 260, Drawing.Stack(theme.Strong(Product.Name), ping, note, power, open, quit));
            Window.ShowActivated = true;
            Window.Deactivated += (o, e) => Window.Hide();
            Window.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Window.Hide(); };
        }

        Button Make(double gap, Action pressed)
        {
            var b = new Button { Margin = new Thickness(0, 0, 0, gap) };
            b.Click += (o, e) => { Window.Hide(); pressed(); };
            return b;
        }

        public void Open()
        {
            Window.Show();
            Window.Activate();
        }

        public void Draw(Status s)
        {
            ping.Text = s.Live ? Wording.Ping(s) : "No match";
            ping.Foreground = theme.Paint(s.PingGrade);
            note.Text = Wording.Way(s);
            power.Content = Wording.Switch(s);
            power.IsEnabled = s.State.Carries() || (s.State == RelayState.Off && s.Ready && s.Other == null);
        }
    }
}
