using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Shell
{
    /// <summary>The names of the pages. A silver plate slides to the chosen one.</summary>
    class Menu : Grid
    {
        readonly Dictionary<IPage, RadioButton> buttons = new Dictionary<IPage, RadioButton>();
        readonly Plate plate = new Plate();

        /// <summary>The user chose a page.</summary>
        public event Action<IPage> Chosen = delegate { };

        public Menu(Theme theme, IEnumerable<IPage> pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (IPage p in pages)
            {
                IPage page = p;
                var button = new RadioButton { Style = theme.Find<Style>("MenuItem"), Content = page.Title, GroupName = "Menu" };
                button.Checked += (o, e) => { Slide(button); Chosen(page); };
                buttons[page] = button;
                row.Children.Add(button);
            }
            Children.Add(plate);
            Children.Add(row);
            // Before the window is laid out nobody knows where the buttons are.
            row.SizeChanged += (o, e) => Put(buttons.Values.FirstOrDefault(b => b.IsChecked == true));
        }

        public void Choose(IPage page) { buttons[page].IsChecked = true; }

        static double Left(RadioButton b) { return b.TranslatePoint(new Point(), (UIElement)b.Parent).X; }

        void Slide(RadioButton to)
        {
            if (to.ActualWidth == 0) return;
            plate.Glide(Plate.FromProperty, Left(to), 0.34, Motion.Move);
            plate.Glide(Plate.LongProperty, to.ActualWidth, 0.34, Motion.Move);
        }

        void Put(RadioButton at)
        {
            if (at == null) return;
            plate.BeginAnimation(Plate.FromProperty, null);
            plate.BeginAnimation(Plate.LongProperty, null);
            plate.SetValue(Plate.FromProperty, Left(at));
            plate.SetValue(Plate.LongProperty, at.ActualWidth);
        }

        /// <summary>It is drawn anew while it changes its width, because stretching it would bend its corners.</summary>
        class Plate : FrameworkElement
        {
            public static readonly DependencyProperty FromProperty = Number("From"), LongProperty = Number("Long");

            static DependencyProperty Number(string name) { return DependencyProperty.Register(name, typeof(double), typeof(Plate), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); }

            protected override void OnRender(DrawingContext c)
            {
                double wide = (double)GetValue(LongProperty);
                if (wide > 16) c.DrawGeometry(Draw.Paint("#C4C8D2"), null, Draw.Cut(new Rect((double)GetValue(FromProperty), 0, wide, ActualHeight), 8));
            }
        }
    }
}
