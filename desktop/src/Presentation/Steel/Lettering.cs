using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Skippr.Presentation.Steel
{
    /// <summary>The letters of the name SKIPPR, and the others that the titles and numbers need. Each is 100 high.</summary>
    public static class Letters
    {
        const double Lean = 0.2, Gap = 11;
        // Each letter: its width, then its corners as x,y. A part after "|" is a hole.
        static readonly Dictionary<char, string> Drawn = new Dictionary<char, string>
        {
            { 'S', "76 19,0 57,0 76,19 76,31 51,31 51,29 47,25 29,25 25,29 25,33.5 29,37.5 57,37.5 76,56.5 76,81 57,100 19,100 0,81 0,69 25,69 25,71 29,75 47,75 51,71 51,66.5 47,62.5 19,62.5 0,43.5 0,19" },
            { 'K', "80 0,0 25,0 25,38 49,0 78,0 48,47 80,100 50,100 31,67 25,76 25,100 0,100" },
            { 'I', "25 0,0 25,0 25,100 0,100" },
            { 'P', "76 0,0 57,0 76,19 76,53.5 57,72.5 25,72.5 25,100 0,100|25,25 47,25 51,29 51,43.5 47,47.5 25,47.5" },
            { 'R', "79 0,0 57,0 76,19 76,52 60,67 79,100 50,100 35,70.5 25,70.5 25,100 0,100|25,25 47,25 51,29 51,41.5 47,45.5 25,45.5" },
            { 'O', "76 19,0 57,0 76,19 76,81 57,100 19,100 0,81 0,19|29,25 47,25 51,29 51,71 47,75 29,75 25,71 25,29" },
            { 'U', "76 0,0 25,0 25,71 29,75 47,75 51,71 51,0 76,0 76,81 57,100 19,100 0,81" },
            { 'T', "72 0,0 72,0 72,25 48.5,25 48.5,100 23.5,100 23.5,25 0,25" },
            { 'N', "78 0,0 25,0 53,50 53,0 78,0 78,100 53,100 25,50 25,100 0,100" },
            { 'E', "68 0,0 68,0 68,25 25,25 25,37.5 62,37.5 62,62.5 25,62.5 25,75 68,75 68,100 0,100" },
            { 'G', "76 19,0 57,0 76,19 76,32 51,32 51,29 47,25 29,25 25,29 25,71 29,75 47,75 51,71 51,66 40,66 40,44 76,44 76,81 57,100 19,100 0,81 0,19" },
            { 'A', "76 19,0 57,0 76,19 76,100 51,100 51,77 25,77 25,100 0,100 0,19|29,25 47,25 51,29 51,52 25,52 25,29" },
            { 'M', "98 0,0 25,0 49,40 73,0 98,0 98,100 73,100 73,46 56,74 42,74 25,46 25,100 0,100" },
            { '0', "76 19,0 57,0 76,19 76,81 57,100 19,100 0,81 0,19|29,25 47,25 51,29 51,71 47,75 29,75 25,71 25,29" },
            { '1', "46 20,0 46,0 46,100 21,100 21,31 0,31 0,15" },
            { '2', "76 19,0 57,0 76,19 76,43.5 57,62.5 29,62.5 25,66.5 25,75 76,75 76,100 0,100 0,56.5 19,37.5 47,37.5 51,33.5 51,29 47,25 29,25 25,29 25,31 0,31 0,19" },
            { '3', "76 19,0 57,0 76,19 76,40 66,50 76,60 76,81 57,100 19,100 0,81 0,69 25,69 25,71 29,75 47,75 51,71 51,66.5 47,62.5 27,62.5 27,37.5 47,37.5 51,33.5 51,29 47,25 29,25 25,29 25,31 0,31 0,19" },
            { '4', "84 20,0 47,0 29,53 45,53 45,30 70,30 70,53 84,53 84,77 70,77 70,100 45,100 45,77 0,77 0,57" },
            { '5', "76 0,0 73,0 73,25 25,25 25,37.5 57,37.5 76,56.5 76,81 57,100 19,100 0,81 0,69 25,69 25,71 29,75 47,75 51,71 51,66.5 47,62.5 0,62.5" },
            { '6', "76 19,0 57,0 76,19 76,31 51,31 51,29 47,25 29,25 25,29 25,37.5 57,37.5 76,56.5 76,81 57,100 19,100 0,81 0,19|25,62.5 47,62.5 51,66.5 51,71 47,75 29,75 25,71" },
            { '7', "74 0,0 74,0 74,27 45,100 17,100 46,25 0,25" },
            { '8', "76 19,0 57,0 76,19 76,40 66,50 76,60 76,81 57,100 19,100 0,81 0,60 10,50 0,40 0,19|29,25 47,25 51,29 51,34 47,38 29,38 25,34 25,29|29,62 47,62 51,66 51,71 47,75 29,75 25,71 25,66" },
            { '9', "76 57,100 19,100 0,81 0,69 25,69 25,71 29,75 47,75 51,71 51,62.5 19,62.5 0,43.5 0,19 19,0 57,0 76,19 76,81|51,37.5 29,37.5 25,33.5 25,29 29,25 47,25 51,29" }
        };
        static readonly Dictionary<char, Geometry> shapes = new Dictionary<char, Geometry>();

        /// <summary>How wide a letter is, without the room that its lean takes.</summary>
        public static double Width(char letter) { return double.Parse(Drawn[letter].Split(' ')[0], Draw.Dot); }

        public static Geometry Shape(char letter)
        {
            Geometry known;
            if (shapes.TryGetValue(letter, out known)) return known;
            var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (StreamGeometryContext c = g.Open())
                foreach (string part in Drawn[letter].Substring(Drawn[letter].IndexOf(' ') + 1).Split('|'))
                {
                    List<Point> corners = part.Split(' ').Select(Point.Parse).Select(p => new Point(p.X + Lean * (100 - p.Y), p.Y)).ToList();
                    c.BeginFigure(corners[0], true, true);
                    c.PolyLineTo(corners.Skip(1).ToList(), true, false);
                }
            return shapes[letter] = g.Frozen();
        }

        /// <summary>Where each letter of a word starts, and behind the last one how wide the word is.</summary>
        public static double[] Places(string word)
        {
            var places = new double[word.Length + 1];
            double at = 0;
            for (int i = 0; i < word.Length; i++)
            {
                // A narrow 1 gets the room of the other digits, so that a number doesn't jump when it changes.
                double own = Width(word[i]), room = word[i] == '1' && i > 0 ? Width('0') : own;
                places[i] = at + (room - own) / 2;
                at += room + Gap;
            }
            places[word.Length] = at - Gap + 100 * Lean;
            return places;
        }

        /// <summary>Draws a word with its top left corner at 0,0 and its letters 100 high.</summary>
        public static void Word(this DrawingContext c, string word, Brush colour)
        {
            double[] places = Places(word);
            for (int i = 0; i < word.Length; i++)
            {
                c.PushTransform(new TranslateTransform(places[i], 0));
                c.DrawGeometry(colour, null, Shape(word[i]));
                c.Pop();
            }
        }
    }

    /// <summary>A word in the letters of the name, as high as its Height.</summary>
    public class Lettering : FrameworkElement
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register("Text", typeof(string), typeof(Lettering), Changes(""));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Lettering), Changes(Brushes.White));

        static FrameworkPropertyMetadata Changes(object first) { return new FrameworkPropertyMetadata(first, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender); }

        public string Text { get { return (string)GetValue(TextProperty); } set { SetValue(TextProperty, value); } }
        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }

        protected override Size MeasureOverride(Size room) { return new Size(Letters.Places(Text).Last() * Height / 100, Height); }

        protected override void OnRender(DrawingContext c)
        {
            c.PushTransform(new ScaleTransform(Height / 100, Height / 100));
            c.Word(Text, Fill);
            c.Pop();
        }
    }
}
