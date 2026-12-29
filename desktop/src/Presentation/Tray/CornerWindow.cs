using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PingShift.Presentation.Tray
{
    static class CornerWindow
    {
        /// <summary>Makes a small window for the corner of the screen, above the clock. It doesn't take the keyboard when it opens.</summary>
        public static Window Make(Theme theme, double width, UIElement content)
        {
            var box = new Border
            {
                Background = theme.Paint(Tone.Card), BorderBrush = theme.Paint(Tone.Rim), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14, 16, 14), Child = content
            };
            var w = new Window
            {
                Width = width, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
                Topmost = true, ShowActivated = false, ResizeMode = ResizeMode.NoResize, FontFamily = theme.Text, FontSize = 14, Foreground = theme.Paint(Tone.Ink), UseLayoutRounding = true, Content = box
            };
            w.SizeChanged += (o, e) =>
            {
                w.Left = SystemParameters.WorkArea.Right - w.ActualWidth - 12;
                w.Top = SystemParameters.WorkArea.Bottom - w.ActualHeight - 12;
            };
            return w;
        }
    }
}
