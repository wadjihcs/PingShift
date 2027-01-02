using System;
using System.Windows;

namespace Skippr.Presentation.Tray
{
    static class CornerWindow
    {
        const double Gap = 12;

        /// <summary>Keeps a window in the corner above the clock, also when it grows or when the screen has changed since it was last open.</summary>
        public static Window Place(Window window)
        {
            Action move = () =>
            {
                window.Left = SystemParameters.WorkArea.Right - window.ActualWidth - Gap;
                window.Top = SystemParameters.WorkArea.Bottom - window.ActualHeight - Gap;
            };
            window.SizeChanged += (o, e) => move();
            // The first time it has no size yet, and a window that is moved then stays 2 pixels wide.
            window.IsVisibleChanged += (o, e) => { if (window.IsVisible && window.ActualWidth > 0) move(); };
            return window;
        }
    }
}
