using System;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PingShift.UseCases.Ports;

namespace PingShift.Presentation.Tray
{
    /// <summary>A message in the corner for five seconds. It never takes the keyboard, and never shows during a match.</summary>
    public class Toasts : INotifier
    {
        readonly Theme theme;
        readonly ILeague league;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        Window shown;

        public event Action Clicked = delegate { };

        public Toasts(Theme theme, ILeague league)
        {
            this.theme = theme;
            this.league = league;
            timer.Tick += (o, e) => Close();
        }

        public void Tell(string title, string text)
        {
            if (league.InMatch) return;
            Close();
            shown = CornerWindow.Make(theme, 330, Drawing.Stack(theme.Strong(title), theme.Note(text)));
            shown.MouseLeftButtonUp += (o, e) => { Close(); Clicked(); };
            shown.Show();
            if (SystemParameters.ClientAreaAnimation) shown.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            timer.Start();
        }

        void Close()
        {
            timer.Stop();
            if (shown != null) shown.Close();
            shown = null;
        }
    }
}
