using System.Windows;

namespace Skippr.Presentation.Steel
{
    /// <summary>The corners of the large window. The start animation fills them before the window is there.</summary>
    static class Outlines
    {
        /// <summary>The dark body, and the silver plate on its left.</summary>
        public static readonly Point[] Body = Draw.Corners(30, 0, 356, 0, 370, 14, 1090, 14, 1120, 44, 1120, 566, 1106, 580, 1106, 672, 1080, 698, 64, 698, 0, 634, 0, 30),
            Face = Draw.Corners(34, 10, 340, 10, 354, 24, 354, 186, 370, 202, 370, 330, 354, 346, 354, 688, 68, 688, 10, 630, 10, 34);
    }
}
