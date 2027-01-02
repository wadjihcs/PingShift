using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Skippr.Presentation.Steel;

namespace Skippr.Presentation.Shell
{
    /// <summary>The window's screen. It shows one page, and a metal blade wipes to the next one.</summary>
    class Screen : Canvas
    {
        const double Before = -180, Behind = 790, Seconds = 0.46;
        static readonly Point[] Edge = Draw.Corners(27, -3, 129, -3, 129, 131.24, 99, 161.24, 99, 348.76, 129, 378.76, 129, 529, 27, 529, 27, 381.24, -3, 351.24, -3, 158.76, 27, 128.76);

        readonly List<IPage> pages;
        readonly TranslateTransform moved = new TranslateTransform();
        readonly Geometry right, left;              // what lies to the right and to the left of the blade's middle line
        readonly Etching blade;
        IPage shown, old;
        bool moving;

        public Screen(IEnumerable<IPage> pages)
        {
            this.pages = pages.ToList();
            Width = Machine.Screen.Width;
            Height = Machine.Screen.Height;
            Clip = Machine.Opening;
            right = Side("M78 0V130L48 160V350L78 380V526H1100V0Z");
            left = Side("M78 0V130L48 160V350L78 380V526H-900V0Z");
            foreach (IPage p in this.pages) { p.View.Visibility = Visibility.Collapsed; Children.Add(p.View); }
            blade = new Etching(DrawBlade) { RenderTransform = moved, Visibility = Visibility.Collapsed };
            Children.Add(blade);
            // The silver plate stands in front of the screen and throws its shade on it.
            var shade = new LinearGradientBrush(Color.FromArgb(153, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 0).Frozen();
            Children.Add(new Etching(c => c.DrawRectangle(shade, null, new Rect(0, 0, 34, Height))));
        }

        // It moves along with the blade, so it isn't frozen.
        Geometry Side(string path)
        {
            Geometry g = Geometry.Parse(path).Clone();
            g.Transform = moved;
            return g;
        }

        static void DrawBlade(DrawingContext c)
        {
            c.Plate(Edge, Metal.Gun, new Bevel(3, "#0E0F13", "#787E8D", true));
            c.DrawGeometry(null, Draw.Line("#1A1AF5", 5), Draw.Shape("M78 0V130L48 160V350L78 380V526"));
        }

        /// <summary>Whether what moves for ever on the page may move.</summary>
        public bool Moving
        {
            set
            {
                moving = value;
                foreach (IPage p in pages) if (p is IMoves) ((IMoves)p).Moving = value && p == shown;
            }
        }

        /// <summary>Changes to a page, at once or with the blade. A change that still runs is finished first.</summary>
        public void Show(IPage page, bool atOnce)
        {
            if (page == shown) return;
            Finish();
            bool forward = pages.IndexOf(page) > pages.IndexOf(shown);
            old = shown;
            shown = page;
            page.View.Visibility = Visibility.Visible;
            Moving = moving;
            if (atOnce || old == null) { Finish(); return; }
            foreach (IPage p in pages) SetZIndex(p.View, p == page ? 1 : 0);
            SetZIndex(blade, 2);
            SetZIndex(Children[Children.Count - 1], 3);
            page.View.Clip = forward ? right : left;
            blade.Visibility = Visibility.Visible;
            var wipe = new DoubleAnimation(forward ? Behind : Before, forward ? Before : Behind, TimeSpan.FromSeconds(Seconds)) { EasingFunction = Motion.Move };
            wipe.Completed += (o, e) => { if (shown == page) Finish(); };
            moved.BeginAnimation(TranslateTransform.XProperty, wipe);
            if (page is IArrives) ((IArrives)page).Arrive(forward);
        }

        void Finish()
        {
            if (old != null) old.View.Visibility = Visibility.Collapsed;
            if (shown != null) shown.View.Clip = null;
            old = null;
            blade.Visibility = Visibility.Collapsed;
            moved.BeginAnimation(TranslateTransform.XProperty, null);
        }
    }
}
