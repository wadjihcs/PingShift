using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The ping in the letters of the name, or two dashes as long as none was measured.</summary>
    class PingNumber : StackPanel
    {
        static readonly DependencyProperty NumberProperty = DependencyProperty.Register("Number", typeof(double), typeof(PingNumber), new PropertyMetadata(0.0, (o, e) => ((PingNumber)o).digits.Text = ((double)e.NewValue).ToString("0")));
        static readonly IEasingFunction Settle = new CubicEase();
        readonly Lettering digits = new Lettering { Height = 72, Text = "0", Fill = Draw.Paint("#F1F3F9") };
        readonly TextBlock unit = new TextBlock { Text = "ms", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Draw.Paint("#F1F3F9"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 0, -4) };
        // As high as the bar in the middle of an E, and just as slanted.
        readonly Path none = new Path { Data = Draw.Shape("M9 27H42L38.4 45H5.4ZM51 27H84L80.4 45H47.4Z"), Fill = Draw.Paint("#6B7080"), Height = 72 };
        double? shown;

        public PingNumber()
        {
            Orientation = Orientation.Horizontal;
            Children.Add(none);
        }

        /// <summary>count: whether it counts from the old number to the new one.</summary>
        public void Show(double? ping, bool count)
        {
            if (ping == shown) return;
            bool had = shown != null;
            if ((ping != null) != had) Swap(ping == null);
            shown = ping;
            if (ping == null) return;
            AutomationProperties.SetName(unit, Wording.Ms(ping.Value));
            if (count && had) this.Glide(NumberProperty, ping.Value, 0.6, Settle);
            else
            {
                BeginAnimation(NumberProperty, null);
                SetValue(NumberProperty, ping.Value);
            }
        }

        // What isn't shown is taken out, so that a screen reader doesn't find an old number.
        void Swap(bool empty)
        {
            Children.Clear();
            foreach (UIElement part in empty ? new UIElement[] { none } : new UIElement[] { digits, unit }) Children.Add(part);
        }
    }
}
