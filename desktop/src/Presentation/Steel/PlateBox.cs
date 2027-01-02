using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>What a box is made of. The last two are holes, which differ by the metal they were cut into.</summary>
    public enum Material { Silver, Gun, Tray, HoleInSilver, HoleInGun }

    /// <summary>A plate, or a hole in one, that is as large as its content or its place. The small windows consist of these.</summary>
    public class PlateBox : Decorator
    {
        const double Reach = 5;
        static readonly Brush Shade = Draw.Paint("#000000", 0.12);
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(PlateBox),
            new FrameworkPropertyMetadata(Draw.Paint("#06070B"), FrameworkPropertyMetadataOptions.AffectsRender));

        public Material Material { get; set; }
        /// <summary>How much is cut off each corner.</summary>
        public CornerRadius Cuts { get; set; }
        /// <summary>What a hole shows.</summary>
        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }

        protected override void OnRender(DrawingContext c)
        {
            Point[] corners = Corners(RenderSize);
            // The dark line around a plate takes one pixel.
            Point[] plate = Metal.Inset(corners, 1);
            switch (Material)
            {
                case Material.Silver:
                    Shadow(c, Draw.Polygon(plate));
                    c.Plate(plate, Metal.Silver, new Bevel(5, "#545965", "#FFFFFF"));
                    break;
                case Material.Gun: c.Plate(plate, Metal.Gun, new Bevel(3, "#0E0F13", "#626775")); break;
                case Material.Tray: c.Plate(plate, Metal.Tray, new Bevel(3, "#181A20", "#848A99")); break;
                case Material.HoleInSilver: Hole(c, corners, new Bevel(4, "#585D69", "#FAFBFE", true)); break;
                case Material.HoleInGun: Hole(c, corners, new Bevel(4, "#08090C", "#5C616E", true)); break;
            }
        }

        Point[] Corners(Size size)
        {
            double w = size.Width, h = size.Height;
            // A corner that isn't cut is one point, not two at the same place.
            return Draw.Corners(Cuts.TopLeft, 0, w - Cuts.TopRight, 0, w, Cuts.TopRight, w, h - Cuts.BottomRight, w - Cuts.BottomRight, h, Cuts.BottomLeft, h, 0, h - Cuts.BottomLeft, 0, Cuts.TopLeft)
                .Distinct().ToArray();
        }

        void Hole(DrawingContext c, Point[] corners, Bevel edge)
        {
            c.DrawGeometry(Fill, null, Draw.Polygon(corners));
            c.Edges(corners, edge);
        }

        // Several faint lines around the shape look soft. A real blur would also blur the words on the plate.
        static void Shadow(DrawingContext c, Geometry shape)
        {
            c.PushTransform(new TranslateTransform(3, 3));
            for (int i = 1; i <= Reach; i++) c.DrawGeometry(null, new Pen(Shade, 2 * i).Frozen(), shape);
            c.Pop();
        }
    }
}
