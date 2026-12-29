using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace PingShift.Presentation
{
    /// <summary>What the map and the charts are drawn with.</summary>
    static class Drawing
    {
        public static void Put(this Canvas on, UIElement what, double x, double y)
        {
            Canvas.SetLeft(what, x);
            Canvas.SetTop(what, y);
            on.Children.Add(what);
        }

        /// <summary>One bar of a chart. It stands on the bottom.</summary>
        public static void Bar(this Canvas on, double x, double width, double height, Brush fill, double opacity = 1)
        {
            on.Put(new Rectangle { Width = width, Height = height, RadiusX = 1, RadiusY = 1, Fill = fill, Opacity = opacity }, x, on.Height - height);
        }

        public static void ShowIf(this UIElement element, bool visible) { element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }

        /// <summary>Puts several things below each other.</summary>
        public static StackPanel Stack(params UIElement[] children)
        {
            var stack = new StackPanel();
            foreach (UIElement c in children) stack.Children.Add(c);
            return stack;
        }
    }
}
