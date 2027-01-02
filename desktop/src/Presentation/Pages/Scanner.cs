using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>A small ruler with a white part that runs along it, to and fro, while something is measured.</summary>
    class Scanner : Canvas, IMoves
    {
        const double Length = 181, Part = 13;
        static readonly TimeSpan OneWay = TimeSpan.FromSeconds(0.9);
        static readonly Geometry Ruler = Draw.Ticks(0.5, 0, 31, 6, 9, 9);
        readonly TranslateTransform place = new TranslateTransform();
        readonly Endless moving;

        public Scanner()
        {
            moving = new Endless(place, TranslateTransform.XProperty);
            Width = Length;
            Height = 9;
            Children.Add(new Path { Data = Ruler, Stroke = Draw.Paint("#3A3E4B") });
            Children.Add(new Path { Data = Draw.Ticks(0.5, 0, 3, 6, 9, 9), Stroke = Draw.Paint("#F1F3F9"), RenderTransform = place });
        }

        public bool Moving
        {
            set
            {
                moving.Run(value ? new DoubleAnimation(0, Length - Part, OneWay) { AutoReverse = true, EasingFunction = Motion.Move } : null);
                if (!value) place.X = 0;
            }
        }
    }
}
