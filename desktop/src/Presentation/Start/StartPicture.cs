using System.Windows;
using System.Windows.Media;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Start
{
    /// <summary>The whole picture of the start animation. It depends only on the time, so the same second always looks the same.</summary>
    class StartPicture
    {
        static readonly Rect Scene = new Rect(Door.Size.Width / 2 - 330, Door.Level - 270, 640, 540);
        readonly Plan plan;
        readonly Counter counter;
        readonly Door door;
        readonly Name name;

        /// <summary>Only on the window's thread. Any one thread can draw it after that.</summary>
        public StartPicture(Plan plan, FontFamily font)
        {
            var glyphs = new Glyphs();
            this.plan = plan;
            counter = new Counter(glyphs, plan.Counts, font);
            door = new Door(plan);
            name = new Name(glyphs, plan, door);
        }

        public void Draw(DrawingContext c, double time)
        {
            door.Ground(c, time);
            if (time < plan.Tip.To) Lagging(c, new Moment(plan, time));
            door.Line(c, time);
            name.Draw(c, time);
        }

        void Lagging(DrawingContext c, Moment now)
        {
            Lag lag = now.Lag;
            if (lag.Force == 0) { Calm(c, now); return; }
            var whole = new DrawingGroup();
            using (DrawingContext w = whole.Open())
            {
                Calm(w, now);
                w.Blocks(lag.Seed + 0.05, 0.8 * lag.Force, Scene, Ink.Black);
            }
            c.Torn(whole.Frozen(), lag, Door.Size);
            // Grey and white while it lags. Blue only comes with Skippr.
            if (now.Blue) c.Blocks(lag.Seed + 0.21, 0.5 * lag.Force, Scene, Ink.LitFill, Ink.LitFill, Ink.WhiteFill);
            else c.Blocks(lag.Seed + 0.21, 0.5 * lag.Force, Scene, Ink.WhiteFill, Ink.Grey, Ink.Gun, Ink.Black);
        }

        void Calm(DrawingContext c, Moment now)
        {
            c.PushTransform(new TranslateTransform(Door.Size.Width / 2, Door.Level));
            c.PushTransform(new ScaleTransform(now.Scale, now.Scale));
            Rings.Draw(c, now);
            counter.Draw(c, now);
            c.Pop();
            c.Pop();
        }
    }
}
