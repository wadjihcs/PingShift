using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace Skippr.Presentation.Shell
{
    /// <summary>Gives the window the outline of the machine in it, and keeps its proportions while the user drags an edge.</summary>
    class WindowShape
    {
        const int Sizing = 0x214, Top = 3, TopLeft = 4, TopRight = 5, Bottom = 6, CornerLook = 33, Winding = 2;
        const double CaptionHeight = 62;
        readonly Window window;
        readonly FrameworkElement machine;
        IntPtr handle;
        string last;            // what the window was fitted to

        [StructLayout(LayoutKind.Sequential)]
        struct Spot { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct Box { public int Left, Top, Right, Bottom; }

        [DllImport("gdi32.dll")]
        static extern IntPtr CreatePolygonRgn(Spot[] corners, int count, int fill);
        [DllImport("user32.dll")]
        static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        /// <summary>machine: what has Machine's size and is scaled to fit the window.</summary>
        public WindowShape(Window window, FrameworkElement machine)
        {
            this.window = window;
            this.machine = machine;
            window.SourceInitialized += (o, e) =>
            {
                handle = new WindowInteropHelper(window).Handle;
                HwndSource.FromHwnd(handle).AddHook(Listen);
                int square = 1;                     // Windows 11 would round the corners. Windows 10 doesn't know this, which is fine.
                DwmSetWindowAttribute(handle, CornerLook, ref square, 4);
            };
            window.LayoutUpdated += (o, e) => Fit();
        }

        void Fit()
        {
            if (handle == IntPtr.Zero || PresentationSource.FromVisual(machine) == null) return;
            bool whole = window.WindowState == WindowState.Maximized;
            Point[] corners = Corners();
            string now = whole + string.Join(" ", corners);
            if (now == last) return;
            last = now;
            // The part that drags the window has to grow and shrink with the machine, or it would cover the menu.
            WindowChrome.GetWindowChrome(window).CaptionHeight = machine.TranslatePoint(new Point(0, CaptionHeight), window).Y;
            Matrix pixels = PresentationSource.FromVisual(machine).CompositionTarget.TransformToDevice;
            Spot[] spots = corners.Select(pixels.Transform).Select(p => new Spot { X = (int)Math.Round(p.X), Y = (int)Math.Round(p.Y) }).ToArray();
            // Windows owns the region from here on, so it isn't deleted.
            SetWindowRgn(handle, whole ? IntPtr.Zero : CreatePolygonRgn(spots, spots.Length, Winding), true);
        }

        Point[] Corners()
        {
            PathFigure f = ((PathGeometry)Machine.Outline).Figures.Single();
            return new[] { f.StartPoint }.Concat(f.Segments.SelectMany(s => s is LineSegment ? new[] { ((LineSegment)s).Point } : ((PolyLineSegment)s).Points.ToArray())).Select(p => machine.TranslatePoint(p, window)).ToArray();
        }

        IntPtr Listen(IntPtr window, int message, IntPtr edge, IntPtr where, ref bool handled)
        {
            if (message != Sizing) return IntPtr.Zero;
            var box = (Box)Marshal.PtrToStructure(where, typeof(Box));
            int side = edge.ToInt32(), high = (int)Math.Round((box.Right - box.Left) * Machine.High / Machine.Wide);
            if (side == Top || side == Bottom) box.Right = box.Left + (int)Math.Round((box.Bottom - box.Top) * Machine.Wide / Machine.High);
            else if (side == TopLeft || side == TopRight) box.Top = box.Bottom - high;
            else box.Bottom = box.Top + high;
            Marshal.StructureToPtr(box, where, false);
            handled = true;
            return new IntPtr(1);
        }
    }
}
