using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>A box without its top left and bottom right corner. What is in it is cut the same way.</summary>
    public class CutBox : Decorator
    {
        public static readonly DependencyProperty FillProperty = Register("Fill", typeof(Brush), null), RimProperty = Register("Rim", typeof(Brush), null);
        public static readonly DependencyProperty CornerProperty = Register("Corner", typeof(double), 10.0), WideProperty = Register("Wide", typeof(double), 0.0);

        static DependencyProperty Register(string name, System.Type type, object first)
        {
            return DependencyProperty.Register(name, type, typeof(CutBox), new FrameworkPropertyMetadata(first, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
        }

        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
        /// <summary>The colour of its frame.</summary>
        public Brush Rim { get { return (Brush)GetValue(RimProperty); } set { SetValue(RimProperty, value); } }
        public double Corner { get { return (double)GetValue(CornerProperty); } set { SetValue(CornerProperty, value); } }
        /// <summary>How wide its frame is.</summary>
        public double Wide { get { return (double)GetValue(WideProperty); } set { SetValue(WideProperty, value); } }

        protected override Size MeasureOverride(Size room)
        {
            if (Child == null) return new Size(2 * Wide, 2 * Wide);
            Child.Measure(new Size(System.Math.Max(0, room.Width - 2 * Wide), System.Math.Max(0, room.Height - 2 * Wide)));
            return new Size(Child.DesiredSize.Width + 2 * Wide, Child.DesiredSize.Height + 2 * Wide);
        }

        protected override Size ArrangeOverride(Size room)
        {
            if (Child != null) Child.Arrange(Inside(room));
            return room;
        }

        Rect Inside(Size room) { return new Rect(Wide, Wide, System.Math.Max(0, room.Width - 2 * Wide), System.Math.Max(0, room.Height - 2 * Wide)); }

        // The frame's corner is a little longer than the inner one, so the frame is as wide there as elsewhere.
        double InnerCorner { get { return System.Math.Max(0, Corner - Wide * 0.6); } }

        protected override Geometry GetLayoutClip(Size room) { return Draw.Cut(new Rect(RenderSize), Corner); }

        protected override void OnRender(DrawingContext c)
        {
            if (Rim != null && Wide > 0) c.DrawGeometry(Rim, null, Draw.Cut(new Rect(RenderSize), Corner));
            if (Fill != null) c.DrawGeometry(Fill, null, Draw.Cut(Inside(RenderSize), InnerCorner));
        }
    }
}
