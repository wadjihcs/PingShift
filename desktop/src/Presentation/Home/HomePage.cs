using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using Skippr.Presentation.Steel;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Home
{
    /// <summary>The first page: the map with the two routes to the match server.</summary>
    public class HomePage : IPage, IMoves
    {
        const string Pc = "Your PC", Server = Skippr.Domain.Product.Name + " server", Match = "Match server";

        readonly Theme theme;
        readonly Place home;
        readonly Map map = new Map { Width = 742, Height = 526 };
        readonly Trail normal, skippr;
        readonly Part greyRings, blueRings, blueBends, aim, blueMark;
        readonly Label normalChip, skipprChip, first, last;
        readonly ScaleTransform aimed = new ScaleTransform(1.5, 1.5);
        Place server;
        Plan plan;
        RouteState shown;
        bool moving;

        public HomePage(Theme theme, IAssets assets) : this(theme, assets, Country.Here) { }

        internal HomePage(Theme theme, IAssets assets, Country country)
        {
            this.theme = theme;
            home = Places.Pc(country);
            Brush blue = theme.Paint(Tone.Blue), white = theme.Paint(Tone.White), black = theme.Paint(Tone.Black);
            map.Background = black;
            Add(new Ground(assets, theme.Text));
            greyRings = Add(new Part(c => c.Rings(plan.Pc, Steel.Draw.Line("#9CA1AF", 1, 0.2)), 0.4));
            blueRings = Add(new Part(c => c.Rings(plan.Pc, Steel.Draw.Line("#3350FF", 1, 0.5)), 0.4));
            normal = Add(new Trail(5, 11, 9, 50, PenLineJoin.Miter, null));
            normal.Show(true);
            skippr = Add(new Trail(3, 26, 16, 190, PenLineJoin.Bevel, new Pen(blue, 12) { LineJoin = PenLineJoin.Bevel }.Frozen()));
            Add(new Etching(c => c.Bends(plan.Normal.Bends, false)));
            blueBends = Add(new Part(c => c.Bends(plan.Skippr.Bends.Where(p => p != plan.Server), true), 0.3, 0.4));
            first = Add(new Label((c, words, colour) => c.Beside(theme.Text, words, plan.First, colour), 0.4));
            last = Add(new Label((c, words, colour) => c.Beside(theme.Text, words, plan.Last, colour), 0.4));
            aim = Add(new Part(c => c.Aim(plan.Server), 0.2, 0.45));
            aim.RenderTransform = aimed;
            Add(new Etching(DrawPlaces));
            blueMark = Add(new Part(c => c.Mark(plan.Server, blue, theme.Paint(Tone.PureWhite))));
            normalChip = Add(new Label((c, words, colour) => c.Chip(theme.Text, words, plan.NormalChip, theme.Paint(Tone.Gun), colour)));
            skipprChip = Add(new Label((c, words, colour) => c.Chip(theme.Text, words, w => plan.SkipprChip, blue, colour)));
            View = new UserControl { Content = map, Width = map.Width, Height = map.Height, Focusable = false, IsTabStop = false };
            AutomationProperties.SetName(View, Title);
            Lay(Places.Server(""));
        }

        public string Title { get { return "Home"; } }
        public FrameworkElement View { get; private set; }

        /// <summary>Whether the dashes may run.</summary>
        public bool Moving
        {
            set
            {
                moving = value;
                Run();
            }
        }

        public void Draw(Status s)
        {
            Place there = Places.Server(s.Access.Server.City);
            if (there.Name != server.Name) Lay(there);
            bool carried = shown != null && shown.Carries;
            shown = new RouteState(s);

            Brush white = theme.Paint(Tone.White), quiet = theme.Paint(Tone.Quiet);
            normal.Look(shown.Dimmed ? Steel.Draw.Paint("#7C8292") : white, true);
            skippr.Look(white, shown.Carries);
            skippr.Show(shown.Ready);
            greyRings.Show(!shown.Ready);
            foreach (Part p in new[] { blueRings, blueBends, blueMark }) p.Show(shown.Ready);
            normalChip.Say(shown.NormalChip, shown.Usual ? quiet : white);
            skipprChip.Say(shown.SkipprChip, white);
            first.Say(shown.First, quiet);
            last.Say(shown.Last, quiet);
            aim.Show(shown.Carries);
            if (carried != shown.Carries) foreach (DependencyProperty side in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) aimed.Glide(side, shown.Carries ? 1 : 1.5, 0.5, Motion.Out, shown.Carries ? 0.45 : 0);
            AutomationProperties.SetName(map, shown.Spoken);
            Run();
        }

        // What runs is the way the match takes. The other route stands still.
        void Run()
        {
            normal.Running = moving && shown != null && shown.Normal;
            skippr.Running = moving && shown != null && shown.Carries;
        }

        void Lay(Place there)
        {
            server = there;
            Point to = Places.Beside(server.At, 50, Places.Match.At), from = Places.Beside(home.At, 90, to, Places.Match.At);
            plan = Plan.For(from, to, Places.Match.At, Signs.Width(theme.Text, Pc, home.Name), Signs.Width(theme.Text, Server, server.Name), Signs.Width(theme.Text, Match, Places.Match.Name));
            normal.Road = plan.Normal;
            skippr.Road = plan.Skippr;
            aimed.CenterX = plan.Server.X;
            aimed.CenterY = plan.Server.Y;
            foreach (UIElement part in map.Children) if (!(part is Ground)) part.InvalidateVisual();
        }

        void DrawPlaces(DrawingContext c)
        {
            Brush white = theme.Paint(Tone.White), black = theme.Paint(Tone.Black);
            c.Mark(plan.Pc, white, black);
            c.Title(theme.Text, plan.PcName, Pc, home.Name);
            c.Mark(plan.Server, theme.Paint(Tone.Steel), black);
            c.Title(theme.Text, plan.ServerName, Server, server.Name);
            c.Mark(plan.Match, white, black);
            c.Title(theme.Text, plan.MatchName, Match, Places.Match.Name);
        }

        T Add<T>(T part) where T : UIElement
        {
            map.Children.Add(part);
            return part;
        }

        /// <summary>A canvas that a screen reader takes for a picture with a name.</summary>
        class Map : Canvas
        {
            protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }

            class Peer : FrameworkElementAutomationPeer
            {
                public Peer(Map owner) : base(owner) { }
                protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Image; }
            }
        }
    }
}
