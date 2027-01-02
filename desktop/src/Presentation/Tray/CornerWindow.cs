using System.Windows;

namespace Skippr.Presentation.Tray
{
    static class CornerWindow
    {
        const double Gap = 12;

        /// <summary>Keeps a window in the corner above the clock, also when it grows.</summary>
        public static Window Place(Window window)
        {
            window.SizeChanged += (o, e) =>
            {
                window.Left = SystemParameters.WorkArea.Right - window.ActualWidth - Gap;
                window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight - Gap;
            };
            return window;
        }
    }
}
