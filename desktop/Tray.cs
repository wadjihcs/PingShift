// The icon next to the clock, its small window, and the messages in the corner of the screen.
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace PingShift
{
    public partial class Ui
    {
        System.Windows.Forms.NotifyIcon tray;
        Window mini, toast;
        TextBlock miniPing, miniNote;
        Button miniSwitch;
        DispatcherTimer toastTimer;

        void MakeTray()
        {
            tray = new System.Windows.Forms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location), Text = "PingShift", Visible = true
            };
            tray.MouseUp += (o, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) Open(); else ShowMini(); };
        }

        Window Corner(double width, UIElement content)
        {
            var box = new Border { Background = Paint("Card"), BorderBrush = Paint("Rim"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(16, 14, 16, 14), Child = content };
            var w = new Window
            {
                Width = width, SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false,
                Topmost = true, ShowActivated = false, ResizeMode = ResizeMode.NoResize, FontFamily = Window.FontFamily, FontSize = 14, Foreground = Paint("Ink"), UseLayoutRounding = true, Content = box
            };
            w.Resources.MergedDictionaries.Add(Window.Resources);
            w.SizeChanged += (o, e) =>
            {
                w.Left = SystemParameters.WorkArea.Right - w.ActualWidth - 12;
                w.Top = SystemParameters.WorkArea.Bottom - w.ActualHeight - 12;
            };
            return w;
        }

        /// <summary>The small window for the tray icon: ping, on and off, open and quit.</summary>
        public void ShowMini()
        {
            MakeMini();
            mini.Show();
            mini.Activate();
        }

        /// <summary>Builds the small window the first time, and brings its text up to date.</summary>
        public Window MakeMini()
        {
            if (mini == null)
            {
                miniPing = new TextBlock { FontFamily = (FontFamily)Window.Resources["Mono"], FontSize = 30, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 0) };
                miniNote = new TextBlock { Foreground = Paint("Dim"), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
                miniSwitch = new Button { Margin = new Thickness(0, 0, 0, 8) };
                var open = new Button { Content = "Open PingShift", Margin = new Thickness(0, 0, 0, 8) };
                var quit = new Button { Content = "Quit" };
                var stack = new StackPanel();
                foreach (UIElement e in new UIElement[] { new TextBlock { Text = "PingShift", FontWeight = FontWeights.SemiBold }, miniPing, miniNote, miniSwitch, open, quit }) stack.Children.Add(e);
                mini = Corner(260, stack);
                mini.ShowActivated = true;
                mini.Deactivated += (o, e) => mini.Hide();
                mini.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) mini.Hide(); };
                miniSwitch.Click += async (o, e) => { mini.Hide(); await Switch(); };
                open.Click += (o, e) => { mini.Hide(); Open(); };
                quit.Click += async (o, e) => { mini.Hide(); await Quit(); };
            }
            DrawTray();
            return mini;
        }

        void DrawTray()
        {
            string ping = live ? game.Latest.ToString("0") + " ms" : "No match";
            if (tray != null) tray.Text = "PingShift: " + (live ? ping : "no match running");
            if (mini == null) return;
            miniPing.Text = ping;
            miniPing.Foreground = live ? Speed(game.Latest) : Paint("Dim");
            miniNote.Text = state == RelayState.On ? "The relay is on" : state == RelayState.NoReply ? "Your server isn't answering" : via != null ? "Through " + via : "On your normal route";
            miniSwitch.Content = state == RelayState.On || state == RelayState.NoReply ? "Turn off relay" : Ready ? "Turn on relay" : "Set up your relay";
            miniSwitch.IsEnabled = state != RelayState.Starting && state != RelayState.Stopping && !(Ready && via != null && state == RelayState.Off);
        }

        /// <summary>A message in the corner for five seconds. It never takes the keyboard, and never shows during a match.</summary>
        public void Toast(string title, string text)
        {
            if (GamePing.InMatch) return;
            if (toast != null) toast.Close();
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
            stack.Children.Add(new TextBlock { Text = text, Foreground = Paint("Dim"), FontSize = 13, TextWrapping = TextWrapping.Wrap });
            Window w = toast = Corner(330, stack);
            w.MouseLeftButtonUp += (o, e) => { w.Close(); Open(); };
            w.Show();
            if (SystemParameters.ClientAreaAnimation)
                w.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            if (toastTimer != null) toastTimer.Stop();
            toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            toastTimer.Tick += (o, e) => { ((DispatcherTimer)o).Stop(); w.Close(); };
            toastTimer.Start();
        }
    }
}
