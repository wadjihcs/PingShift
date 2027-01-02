using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>A small window that has the shape of its plates. Windows copies it whole each time it changes, so nothing large and nothing that always moves belongs in it.</summary>
    public class CutWindow : Window
    {
        public CutWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            FontSize = 16;
        }
    }
}
