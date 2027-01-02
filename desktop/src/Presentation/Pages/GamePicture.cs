using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Skippr.Domain;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Pages
{
    /// <summary>A game's picture from this PC. It can be made on any thread.</summary>
    class GamePicture
    {
        // Twice as wide as on the screen, so it stays sharp on a display with large pixels.
        const int Width = 412;
        const double Darker = 0.8;

        public readonly ImageSource Colour;
        /// <summary>The same in grey, for a game that Skippr doesn't work with yet, or null.</summary>
        public readonly ImageSource Grey;

        GamePicture(BitmapSource colour, bool grey)
        {
            Colour = Copy(colour, false);
            Grey = grey ? Copy(colour, true) : null;
        }

        /// <summary>Returns null if the game has no picture, or one that can't be read.</summary>
        public static GamePicture Of(Game g)
        {
            if (g.Art == null) return null;
            try { using (Stream s = File.OpenRead(g.Art)) return new GamePicture(g.Icon ? Biggest(s) : Banner(s), !g.Supported); }
            // Windows reports a damaged picture in many different ways, and none of them may cost the whole list.
            catch (Exception) { return null; }
        }

        // An icon file holds the same picture in several sizes.
        static BitmapSource Biggest(Stream file)
        {
            return new IconBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First();
        }

        static BitmapSource Banner(Stream file)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelWidth = Width;
            b.StreamSource = file;
            b.EndInit();
            return b;
        }

        // What a decoder returns stays tied to its thread, and the window has another one. A copy of the dots doesn't.
        static BitmapSource Copy(BitmapSource picture, bool grey)
        {
            var same = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            int line = 4 * same.PixelWidth;
            var dots = new byte[line * same.PixelHeight];
            same.CopyPixels(dots, line, 0);
            // Blue, green and red count as much as the eye sees of them. The fourth byte says how solid the dot is.
            if (grey)
                for (int i = 0; i < dots.Length; i += 4) dots[i] = dots[i + 1] = dots[i + 2] = (byte)((0.114 * dots[i] + 0.587 * dots[i + 1] + 0.299 * dots[i + 2]) * Darker);
            return BitmapSource.Create(same.PixelWidth, same.PixelHeight, same.DpiX, same.DpiY, PixelFormats.Bgra32, null, dots, line).Frozen();
        }
    }
}
