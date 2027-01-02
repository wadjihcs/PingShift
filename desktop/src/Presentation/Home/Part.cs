using System;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Home
{
    /// <summary>Something on the map that comes and goes softly.</summary>
    class Part : Etching
    {
        readonly double seconds, delay;
        bool shown;

        /// <summary>delay: how long it waits before it comes. It goes at once.</summary>
        public Part(Action<DrawingContext> draw, double seconds = 0.3, double delay = 0) : base(draw)
        {
            this.seconds = seconds;
            this.delay = delay;
            Opacity = 0;
        }

        public void Show(bool visible)
        {
            if (visible == shown) return;
            shown = visible;
            this.Glide(OpacityProperty, visible ? 1 : 0, seconds, Motion.Ease, visible ? delay : 0);
        }
    }

    /// <summary>A part with words that change.</summary>
    class Label : Part
    {
        readonly Action<DrawingContext, string, Brush> draw;
        string words;
        Brush colour;

        public Label(Action<DrawingContext, string, Brush> draw, double delay = 0) : base(null, 0.3, delay) { this.draw = draw; }

        /// <summary>Without words it goes away, and keeps the old ones meanwhile.</summary>
        public void Say(string text, Brush inColour)
        {
            Show(text != null);
            if (text == null || (text == words && inColour == colour)) return;
            words = text;
            colour = inColour;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext c) { if (words != null) draw(c, words, colour); }
    }
}
