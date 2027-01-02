using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Skippr.Domain;
using Skippr.Presentation.Steel;
using Skippr.UseCases;

namespace Skippr.Presentation.Instruments
{
    /// <summary>The button that turns Skippr on and off. Around its knob it shows the state: grey, white while it connects, and blue only while Skippr is on and works.</summary>
    class Dial : Button
    {
        const int Routes = 20;
        const string White = "#F1F3F9", Lit = "#3350FF", Rest = "#4A4E5B";
        public static readonly Point Middle = new Point(126, 126);

        readonly Lights ticks = new Lights(60, i => i % 15 == 0 ? new Rect(124.8, 12, 2.4, 14) : new Rect(124.8, 15, 2.4, 9), "#3B3F4B");
        readonly Lights routes = new Lights(Routes, i => new Rect(124.3, 33.8, 3.4, 3.4), Rest);
        readonly Ring outer = new Ring(94, 1.5, 2.6), inner = new Ring(87, 3, -1.6);
        readonly SolidColorBrush fine = new SolidColorBrush(Draw.Colour("#343843"));
        readonly Knob knob = new Knob();
        string looks;
        bool ready;

        /// <summary>It was pressed, and something can be done about it.</summary>
        public event Action Pressed = delegate { };

        public Dial(Style style)
        {
            Style = style;
            Width = Height = 2 * Middle.X;
            Canvas.SetLeft(this, 56);
            Canvas.SetTop(this, 132);
            var dashes = new Pen(fine, 3) { DashCap = PenLineCap.Flat, DashStyle = new DashStyle(new[] { 1 / 3.0, 2.473 / 3 }, 0) };
            var face = new Canvas();
            foreach (UIElement part in new UIElement[] { new Etching(DrawMetal), ticks, new Etching(c => c.DrawEllipse(null, dashes, Middle, 99.5, 99.5)), routes, outer, inner, knob }) face.Children.Add(part);
            Content = face;
            Click += (o, e) => { if (ready) Pressed(); };
        }

        static void DrawMetal(DrawingContext c)
        {
            c.DrawEllipse(Metal.Well(Around(125)), null, Middle, 125, 125);
            c.DrawEllipse(Draw.Paint("#06070B"), null, Middle, 118, 118);
            for (int i = 0; i < 48; i++) c.DrawLine(Draw.Line("#14161D", 1, 0.55), Middle + Way(i * 7.5) * (i % 4 == 0 ? 119.5 : 121), Middle + Way(i * 7.5) * 123.5);
        }

        /// <summary>The box around a circle in the dial's middle.</summary>
        public static Rect Around(double radius) { return new Rect(Middle.X - radius, Middle.Y - radius, 2 * radius, 2 * radius); }

        public static Etching Disc(Brush brush, double radius) { return new Etching(c => c.DrawEllipse(brush, null, Middle, radius, radius)); }

        public static Vector Way(double degrees) { return new Vector(Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180)); }

        public void Show(Status s)
        {
            bool silent = s.State == RelayState.NoReply, on = s.TurnedOn && !silent, connecting = s.State == RelayState.Starting && !s.TurnedOn;
            ready = Wording.CanPress(s);
            // While something is still being done a press is only ignored: a button that is turned off would lose the keyboard.
            IsEnabled = ready || s.State.IsWaiting();
            Cursor = ready ? Cursors.Hand : null;
            AutomationProperties.SetName(this, Wording.Action(s));
            string[] colours = on ? Colours(s.Paths) : Enumerable.Repeat(connecting ? White : Rest, Routes).ToArray();
            routes.Show(i => colours[i], 0.018);
            string now = string.Join(" ", Wording.Button(s), silent, on, connecting, ready || on);
            if (now == looks) return;
            looks = now;
            ticks.Show(i => on ? Lit : connecting ? White : silent ? "#6B7080" : "#3B3F4B", connecting ? 0.024 : 0);
            fine.Tint(on ? "#2A3CC4" : "#343843", 0.4);
            double share = on || silent ? 1 : connecting ? 0.55 : 0;
            outer.Show(share, on ? Lit : White, connecting);
            inner.Show(share, on ? Lit : White, connecting);
            knob.Show(Wording.Button(s), on ? "#1A1AF5" : silent ? White : null, on ? "#FFFFFF" : ready ? "#14161D" : Rest, !ready && !on);
            Feel();
        }

        /// <summary>A mark for each route, the fastest first. White ones are in use, and grey ones don't answer.</summary>
        static string[] Colours(PathStatus paths)
        {
            if (paths == null) return Enumerable.Repeat(Lit, Routes).ToArray();
            List<Route> all = Route.Sorted(paths);
            return Enumerable.Range(0, Routes).Select(i => i >= all.Count || all[i].Time == null ? Rest : all[i].Used ? "#FFFFFF" : Lit).ToArray();
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == IsPressedProperty || e.Property == IsMouseOverProperty) Feel();
        }

        // Only a knob that does something gives way.
        void Feel()
        {
            knob.Pressed = ready && IsPressed;
            knob.Hovered = ready && IsMouseOver;
        }
    }
}
