using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Instruments
{
    /// <summary>Everything on the metal that shows the state: the dial with its words, the ping display, the lines between them, and the last minutes.</summary>
    public class InstrumentPanel
    {
        readonly View view;
        readonly Dial dial;
        readonly StateText state;
        readonly PingDisplay ping;
        readonly Wires wires = new Wires();
        readonly Strip strip = new Strip();

        /// <summary>The dial was pressed.</summary>
        public event Action Pressed = delegate { };

        public InstrumentPanel(Theme theme)
        {
            view = theme.Load("Instruments.xaml");
            state = new StateText(view, theme);
            ping = new PingDisplay(view);
            dial = new Dial((Style)view.Root.FindResource("Dial"));
            dial.Pressed += () => Pressed();
            Canvas metal = view.Get<Canvas>("Metal");
            metal.Children.Add(ping.Ground);
            metal.Children.Add(wires);
            metal.Children.Add(dial);
            view.Get<Canvas>("Past").Children.Add(strip);
        }

        /// <summary>As large as the window, and empty where the metal shows through.</summary>
        public FrameworkElement View { get { return view.Root; } }

        public void Draw(Status s)
        {
            bool carries = s.State == RelayState.On && s.IsCurrent;
            dial.Show(s);
            state.Show(s);
            wires.Show(s.TurnedOn && s.State != RelayState.NoReply, carries);
            ping.Show(s, carries);
            strip.Show(s);
            view.Get<TextBlock>("Span").Text = Wording.Span(s);
            Fact("Range", s, Wording.Range);
            Fact("Jitter", s, Wording.Jitter);
            Fact("Lost", s, Wording.Lost);
        }

        // Without a match there is nothing measured, and a 0 would be untrue.
        void Fact(string fact, Status s, Func<MatchReadings, string> words)
        {
            var value = view.Get<TextBlock>(fact);
            value.Text = s.Match == null ? "\u2013" : words(s.Match);
            AutomationProperties.SetName(value, s.Match == null ? "Not measured yet" : value.Text);
        }
    }
}
