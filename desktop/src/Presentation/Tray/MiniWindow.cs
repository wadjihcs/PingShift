using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Skippr.Domain;
using Skippr.Presentation.Instruments;
using Skippr.Presentation.Steel;
using Skippr.UseCases;

namespace Skippr.Presentation.Tray
{
    /// <summary>The small window for the tray icon: the state, the ping, on and off, open and quit.</summary>
    public class MiniWindow
    {
        const string Black = "#06070B", Blue = "#1A1AF5", Silver = "#C4C8D2", White = "#FFFFFF";
        readonly TextBlock title, line, pingTitle, pingNote;
        readonly PingNumber ping = new PingNumber();
        readonly Button power;
        readonly BackPlate back;
        readonly SolidColorBrush ground = new SolidColorBrush(Steel.Draw.Colour(Black)), label = new SolidColorBrush(Steel.Draw.Colour(Silver));
        bool carries;

        public readonly Window Window;
        public event Action PowerPressed = delegate { }, OpenPressed = delegate { }, QuitPressed = delegate { };

        public MiniWindow(Theme theme)
        {
            View view = theme.Load("Mini.xaml");
            Window = CornerWindow.Place((Window)view.Root);
            Window.FontFamily = theme.Text;
            Window.Title = Product.Name;
            title = view.Get<TextBlock>("Title");
            line = view.Get<TextBlock>("Line");
            pingTitle = view.Get<TextBlock>("PingTitle");
            pingNote = view.Get<TextBlock>("PingNote");
            view.Get<Viewbox>("Ping").Child = ping;
            back = view.Get<BackPlate>("Back");
            view.Get<PlateBox>("Display").Fill = ground;
            pingTitle.Foreground = label;
            power = Connect(view, "Power", () => PowerPressed());
            Connect(view, "Open", () => OpenPressed()).Content = "Open " + Product.Name;
            Connect(view, "Quit", () => QuitPressed());
            Window.Deactivated += (o, e) => Window.Hide();
            // Alt+F4 only puts it away, because a window that was closed can't come back.
            Window.Closing += (o, e) =>
            {
                e.Cancel = true;
                Window.Hide();
            };
            Window.PreviewKeyDown += (o, e) => { if (e.Key == Key.Escape) Window.Hide(); };
        }

        Button Connect(View view, string name, Action pressed)
        {
            var button = view.Get<Button>(name);
            button.Click += (o, e) => { Window.Hide(); pressed(); };
            return button;
        }

        public void Open()
        {
            Window.Show();
            Window.Activate();
        }

        public void Draw(Status s)
        {
            title.Text = Wording.Title(s);
            // A number and its unit stay on the same line.
            line.Text = Wording.Line(s).Replace(" ms", "\u00A0ms");
            pingTitle.Text = Wording.PingTitle(s);
            pingNote.Text = Wording.PingNote(s);
            ping.Show(Wording.Ping(s), false);
            power.Content = Wording.Action(s);
            power.IsEnabled = Wording.CanPress(s);
            back.On = s.Works;
            if (carries == (s.Carries && s.IsCurrent)) return;
            // The same sign as on the large window: blue only while the match really goes through Skippr.
            carries = !carries;
            ground.Tint(carries ? Blue : Black, 0.45);
            label.Tint(carries ? White : Silver, 0.45);
        }
    }
}
