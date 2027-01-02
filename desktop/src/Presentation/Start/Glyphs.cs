using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The letters that the animation needs. It takes them along, because the window's own store of letters is only for the window's thread.</summary>
    class Glyphs
    {
        public const string Name = "SKIPPR";
        const double Gap = 11, Lean = 20;
        readonly Dictionary<char, Geometry> shapes;
        readonly Dictionary<char, double> widths;

        public Glyphs()
        {
            char[] all = (Name + "0123456789").Distinct().ToArray();
            shapes = all.ToDictionary(c => c, Letters.Shape);
            widths = all.ToDictionary(c => c, Letters.Width);
        }

        /// <summary>The letter, 100 high.</summary>
        public Geometry this[char letter] { get { return shapes[letter]; } }

        /// <summary>From the start of this letter to the start of the next one.</summary>
        public double Step(char letter) { return widths[letter] + Gap; }

        public double Width(string word) { return word.Sum(c => Step(c)) - Gap + Lean; }
    }
}
