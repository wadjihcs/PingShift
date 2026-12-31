using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Dashboard
{
    /// <summary>The power button with the texts around it.</summary>
    class PowerButton
    {
        static readonly Brush Lit = new SolidColorBrush(Color.FromRgb(0x0B, 0x24, 0x30));
        readonly Theme theme;
        readonly View view;
        readonly Button button;
        readonly TextBlock match, state, why;
        readonly Ellipse glow;
        readonly Path spinner;
        readonly RotateTransform turn = new RotateTransform();

        public event Action Pressed = delegate { };

        public PowerButton(Theme theme)
        {
            this.theme = theme;
            view = theme.Load("Power.xaml");
            button = view.Get<Button>("Button");
            match = view.Get<TextBlock>("Match");
            state = view.Get<TextBlock>("State");
            why = view.Get<TextBlock>("Why");
            glow = view.Get<Ellipse>("Glow");
            spinner = view.Get<Path>("Spinner");
            spinner.RenderTransform = turn;
            button.Click += (o, e) => Pressed();
        }

        public FrameworkElement Root { get { return view.Root; } }

        public void Draw(Status s)
        {
            bool on = s.State == RelayState.On || s.State == RelayState.Standby, dead = s.State == RelayState.NoReply, waiting = s.State.IsWaiting();
            match.Text = Wording.Match(s);
            state.Text = Wording.State(s);
            state.Foreground = theme.Paint(on || s.Blocked ? Tone.Cyan : dead ? Tone.Bad : Tone.Ink);
            why.Text = Wording.Why(s);
            button.IsEnabled = !waiting && !(s.Blocked && s.Ready);
            button.Foreground = theme.Paint(on ? Tone.Cyan : dead ? Tone.Bad : Tone.Dim);
            button.BorderBrush = theme.Paint(on ? Tone.Cyan : waiting ? Tone.Edge : dead ? Tone.Bad : Tone.Rim);
            button.Background = on ? Lit : theme.Paint(Tone.Raised);
            AutomationProperties.SetName(button, Wording.Switch(s, "See what is missing"));
            glow.ShowIf(on);
            Spin(waiting);
        }

        void Spin(bool go)
        {
            if (go == (spinner.Visibility == Visibility.Visible)) return;
            spinner.ShowIf(go);
            turn.BeginAnimation(RotateTransform.AngleProperty, go ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever } : null);
        }
    }
}
