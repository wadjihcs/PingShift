using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Skippr.Presentation.Steel;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Home
{
    /// <summary>
    /// The land with its lights. It has thousands of shapes, so it is kept as a picture, and the routes above it can move without
    /// drawing it again. map.txt holds the shapes, one kind in each line.
    /// </summary>
    class Ground : FrameworkElement
    {
        const int Lights = 11, Crosses = 16;
        static readonly string[] Sides = { "#0E0F14", "#15171D", "#3D414D" }, LightColours = { "#2F3340", "#3A3F4E", "#4B5162", "#5E6579", "#767D93" };
        static readonly double[] LightWidths = { 1.1, 1.3, 1.6, 1.9, 2.3 };
        /// <summary>The crosses at sea that carry their place, as longitude and latitude.</summary>
        static readonly string[] Named = { "5 40", "15 40", "-10 45" };

        readonly string[] shapes;
        readonly FontFamily font;
        readonly BitmapCache picture = new BitmapCache { SnapsToDevicePixels = true };
        readonly DispatcherTimer settled = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.2) };
        double scale;

        public Ground(IAssets assets, FontFamily font)
        {
            this.font = font;
            using (var r = new StreamReader(assets.Open("map.txt"))) shapes = r.ReadToEnd().Split('\n');
            IsHitTestVisible = false;
            CacheMode = picture;
            LayoutUpdated += (o, e) => Follow();
            settled.Tick += (o, e) => Sharpen();
        }

        // The picture needs as many pixels as it has on the screen, or it is blurred. A new one takes about 40 ms, so the old one is
        // stretched while the user drags the window's edge.
        void Follow()
        {
            PresentationSource window = PresentationSource.FromVisual(this);
            if (window == null || window.RootVisual == null || !IsVisible) return;
            double now = window.CompositionTarget.TransformToDevice.M11 * TransformToAncestor(window.RootVisual).TransformBounds(new Rect(0, 0, 1, 1)).Width;
            if (Math.Abs(now - scale) < 0.002) return;
            bool first = scale == 0;
            scale = now;
            settled.Stop();
            if (first) Sharpen(); else settled.Start();
        }

        void Sharpen()
        {
            settled.Stop();
            picture.RenderAtScale = scale;
        }

        protected override void OnRender(DrawingContext c)
        {
            for (int i = 0; i < Sides.Length; i++) c.DrawGeometry(Draw.Paint(Sides[i]), null, Draw.Shape(shapes[1 + i]));
            Geometry land = Draw.Shape(shapes[0]);
            var coast = new Pen(Draw.Paint("#565B69"), 1) { MiterLimit = 4 }.Frozen();
            var border = new Pen(Draw.Paint("#0E0F14"), 1.4) { MiterLimit = 4 }.Frozen();
            c.DrawGeometry(Metal.Slope(land.Bounds, 0, 1, "#14161F", 0.5, "#1D202B", "#262A36"), coast, land);
            c.DrawGeometry(null, border, Draw.Shape(shapes[4]));
            for (int i = 0; i < LightWidths.Length; i++)
                c.DrawGeometry(null, new Pen(Draw.Paint(LightColours[i]), LightWidths[i]) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }.Frozen(), Draw.Shape(shapes[Lights + i]));
            DrawMarks(c);
        }

        // The thin lines of a drawing board: a cross on every fifth degree, corners and a ruler.
        void DrawMarks(DrawingContext c)
        {
            Pen thin = Draw.Line("#7C8292");
            foreach (double[] cross in shapes[Crosses].Trim().Split(' ').Select(t => t.Split(',').Select(n => double.Parse(n, Draw.Dot)).ToArray()))
            {
                double x = cross[0], y = cross[1];
                c.DrawGeometry(null, thin, Draw.Shape("M{0} {1}h8M{2} {3}v8", x - 4, y, x, y - 4));
                if (Named.Contains(cross[2] + " " + cross[3])) c.Words(font, cross[3] + "°N " + Math.Abs(cross[2]) + "°" + (cross[2] < 0 ? "W" : "E"), x + 8, y > 440 ? y - 8 : y + 14, 12, false, Draw.Paint("#8A90A0"));
            }
            c.DrawGeometry(null, thin, Draw.Shape("M684 12H711L730 31V60M730 462V494L726 498H694M300 498H231L215 514H176"));
            c.DrawGeometry(null, Draw.Line("#7C8292", 1, 0.7), Draw.Ticks(318, 498, 34, 11, -4, -8));
        }
    }
}
