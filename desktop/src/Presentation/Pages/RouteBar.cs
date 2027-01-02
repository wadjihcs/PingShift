using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>One route: a track with a ruler, and a bar in it as high as the route's time.</summary>
    class RouteBar : CutBox
    {
        const string Silver = "#6B7080", Blue = "#3350FF";
        static readonly Geometry Cross = Draw.Shape("M0 0L8 8M8 0L0 8"), Square = Draw.Shape("M0 0h6v6h-6z");
        readonly ScaleTransform height;
        readonly SolidColorBrush colour = new SolidColorBrush(Draw.Colour(Silver));
        readonly Path ruler, mark;
        double share;
        bool blue;

        public RouteBar(double wide, double high)
        {
            Width = wide;
            Height = high;
            Corner = 6;
            Fill = Draw.Paint("#191B23");
            height = new ScaleTransform(1, 0, 0, high);
            ruler = new Path { Stroke = Draw.Paint("#3A3E4B") };
            mark = new Path { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12), StrokeThickness = 1.5 };
            var inside = new Grid();
            inside.Children.Add(ruler);
            inside.Children.Add(new Rectangle { Fill = colour, RenderTransform = height });
            inside.Children.Add(mark);
            Child = inside;
        }

        /// <summary>The ruler's lines, which depend on the scale.</summary>
        public Geometry Ruler { set { ruler.Data = value; } }

        /// <summary>part: how much of the track the bar fills. Only a bar that comes or goes glides: a new time is there at once, because a match may be running.</summary>
        public void Show(double part, bool used, double delay)
        {
            bool glides = IsVisible && (part == 0) != (share == 0);
            if (part != share) height.Glide(ScaleTransform.ScaleYProperty, part, glides ? 0.6 : 0, Motion.Out, glides ? delay : 0);
            if (used != blue) colour.Tint(used ? Blue : Silver, IsVisible ? 0.3 : 0, glides ? delay : 0);
            share = part;
            blue = used;
        }

        /// <summary>A cross says that the route doesn't answer, and a square that it goes through Google.</summary>
        public void Mark(bool silent, bool google)
        {
            mark.Data = silent ? Cross : google ? Square : null;
            mark.Stroke = silent ? Draw.Paint(Silver) : null;
            mark.Fill = silent ? null : Draw.Paint("#F1F3F9");
        }
    }
}
