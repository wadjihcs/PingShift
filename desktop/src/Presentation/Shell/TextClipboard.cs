using System.Runtime.InteropServices;
using System.Windows;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Shell
{
    /// <summary>Windows' clipboard. The text stays there after the app is closed.</summary>
    public class TextClipboard : IClipboard
    {
        public bool Copy(string text)
        {
            // Windows tries for a second. Some programs, such as ones for remote control, hold it longer.
            try { Clipboard.SetDataObject(text, true); return true; }
            catch (ExternalException) { return false; }
        }
    }
}
