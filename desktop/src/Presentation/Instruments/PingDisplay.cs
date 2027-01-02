using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Presentation.Steel;
using Skippr.UseCases;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The display with the ping. It is blue only while the match really goes through Skippr.</summary>
    class PingDisplay
    {
        const string Black = "#06070B", Silver = "#C4C8D2";
        const double Seconds = 0.45;
        static readonly Point[] Hole = Draw.Corners(44, 490, 320, 490, 332, 502, 332, 652, 320, 664, 58, 664, 34, 640, 34, 500);
        readonly SolidColorBrush ground = new SolidColorBrush(Draw.Colour(Black)), quiet = new SolidColorBrush(Draw.Colour(Silver));
        readonly TextBlock title, note;
        readonly PingNumber number = new PingNumber();
        bool blue;

        /// <summary>The hole in the silver that everything stands in.</summary>
        public readonly UIElement Ground;

        public PingDisplay(View view)
        {
            title = view.Get<TextBlock>("PingTitle");
            title.Foreground = quiet;
            note = view.Get<TextBlock>("PingNote");
            view.Get<Viewbox>("Ping").Child = number;
            Ground = new Etching(c =>
            {
                c.DrawGeometry(ground, null, Draw.Polygon(Hole));
                c.Edges(Metal.Inset(Hole, -4), new Bevel(4, "#585D69", "#FAFBFE", true));
            });
        }

        public void Show(Status s, bool carries)
        {
            title.Text = Wording.PingTitle(s);
            note.Text = Wording.PingNote(s);
            // Beside a game the number only counts up or down when Skippr takes over or stops. Every other new one is just there.
            number.Show(Wording.Ping(s), carries != blue);
            if (carries == blue) return;
            blue = carries;
            ground.Tint(blue ? "#1A1AF5" : Black, Seconds);
            quiet.Tint(blue ? "#FFFFFF" : Silver, Seconds);
        }
    }
}
