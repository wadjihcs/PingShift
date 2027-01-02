using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Skippr.Domain;
using Skippr.Presentation.Steel;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Tray
{
    /// <summary>A message in the corner for ten seconds. It never takes the keyboard, and waits for the end of a match.</summary>
    public class Toasts : INotifier
    {
        const int Seconds = 10;
        // Looking for a match costs a little, and nobody waits for the message.
        static readonly TimeSpan Look = TimeSpan.FromSeconds(3);
        readonly Theme theme;
        readonly ILeague league;
        readonly DispatcherTimer timer = new DispatcherTimer();
        Window shown;
        Action waiting;         // tells the last message that came during a match
        int left;

        public event Action Clicked = delegate { };

        public Toasts(Theme theme, ILeague league)
        {
            this.theme = theme;
            this.league = league;
            timer.Tick += (o, e) => Count();
        }

        public void Tell(string title, string text)
        {
            Close();
            waiting = league.InMatch ? () => Tell(title, text) : (Action)null;
            if (waiting != null)
            {
                timer.Interval = Look;
                timer.Start();
                return;
            }
            View view = theme.Load("Toast.xaml");
            shown = CornerWindow.Place((Window)view.Root);
            shown.FontFamily = theme.Text;
            shown.Title = Product.Name;
            var heading = view.Get<TextBlock>("Title");
            heading.Text = title;
            view.Get<TextBlock>("Text").Text = Wording.Plain(text);
            var open = view.Get<Button>("Open");
            AutomationProperties.SetName(heading, title + ". " + text);
            AutomationProperties.SetName(open, "Open " + Product.Name);
            open.Click += (o, e) => { Close(); Clicked(); };
            view.Get<Button>("Close").Click += (o, e) => Close();
            shown.Show();
            Arrive(view);
            // The window never takes the keyboard, so a screen reader has to be told.
            UIElementAutomationPeer.CreatePeerForElement(heading).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            left = Seconds;
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Start();
        }

        static void Arrive(View view)
        {
            var slide = view.Get<TranslateTransform>("Slide");
            var plate = view.Get<UIElement>("Plate");
            slide.X = 28;
            plate.Opacity = 0;
            slide.Glide(TranslateTransform.XProperty, 0, 0.32, Motion.Out);
            plate.Glide(UIElement.OpacityProperty, 1, 0.32, Motion.Out);
        }

        // Whoever has the mouse on it is still reading. A match that starts ends it at once.
        void Count()
        {
            if (waiting != null) { if (!league.InMatch) waiting(); return; }
            if (!shown.IsMouseOver) left--;
            if (left <= 0 || league.InMatch) Close();
        }

        void Close()
        {
            timer.Stop();
            if (shown != null) shown.Close();
            shown = null;
        }
    }
}
