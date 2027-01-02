using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Skippr.Presentation.Start
{
    /// <summary>
    /// The animation when the app opens. It lies over the whole window, and at its end it opens like a door onto what is under it. The window has to hide the
    /// name on its silver plate from Play to Ended, because the animation brings the name there.
    /// </summary>
    public class StartAnimation
    {
        /// <summary>It never keeps the window longer than this, whatever goes wrong.</summary>
        static readonly TimeSpan Longest = TimeSpan.FromSeconds(15);
        readonly Theme theme;
        readonly Func<bool> accelerated;
        readonly Cover cover = new Cover();
        readonly DispatcherTimer limit;
        Plan plan;
        Window window;
        StartPlayer player;
        Backdrop backdrop = new Backdrop(null);

        /// <summary>The View is gone, and nothing of the animation is left in memory.</summary>
        public event Action Ended = delegate { };

        public StartAnimation(Theme theme) : this(theme, () => RenderCapability.Tier >> 16 > 0) { }

        /// <summary>accelerated: whether the graphics card draws. Without it the pictures would come too slowly, so only the door opens.</summary>
        internal StartAnimation(Theme theme, Func<bool> accelerated)
        {
            this.theme = theme;
            this.accelerated = accelerated;
            limit = new DispatcherTimer { Interval = Longest };
            limit.Tick += (o, e) => End();
            cover.IsVisibleChanged += (o, e) => Look();
            cover.MouseDown += (o, e) =>
            {
                Skip();
                e.Handled = true;
            };
        }

        /// <summary>1120 wide and 716 high. Put it on top of everything in the window.</summary>
        public FrameworkElement View { get { return cover; } }

        /// <summary>
        /// Everything in the window that lies under the View. Its content has to end exactly at 1120 x 716 (ClipToBounds), and nothing in it should move by itself
        /// while this is Playing: then the pictures come four times as fast.
        /// </summary>
        public UIElement Behind { set { backdrop = new Backdrop(value); } }

        /// <summary>From Play until just before Ended.</summary>
        public bool Playing { get { return plan != null; } }

        /// <summary>Covers the window at once and plays as soon as the window can be seen. first: the long version, for the first start after installing.</summary>
        public void Play(bool first)
        {
            if (Playing) return;
            plan = first ? Plan.Long : Plan.Short;
            cover.Shut = true;
            cover.Visibility = Visibility.Visible;
            Look();
        }

        /// <summary>Leaves out what is left of the lag, and hurries until the name rises.</summary>
        public void Skip() { if (player != null) player.Skip(); }

        // Nobody has to wait for an animation that couldn't be seen: it ends as soon as the window is hidden or minimized, and doesn't start before the window is there.
        void Look()
        {
            if (!Playing) return;
            if (window == null && (window = Window.GetWindow(cover)) != null)
            {
                window.StateChanged += OnStateChanged;
                window.PreviewKeyDown += OnKey;
            }
            bool seen = cover.IsVisible && (window == null || window.WindowState != WindowState.Minimized);
            if (seen && player == null) Begin();
            else if (!seen && player != null) End();
        }

        void OnStateChanged(object sender, EventArgs e) { Look(); }

        void Begin()
        {
            bool whole = accelerated();
            StartPlayer mine = player = new StartPlayer(new StartPicture(plan, theme.Text), new StartClock(plan, !whole), new WarmUp(whole ? plan.Samples : new double[0]));
            player.Began += () => cover.Shut = false;
            player.Ended += End;
            cover.Picture = player.Place;
            player.Start();
            limit.Start();
            // The window's first drawing comes before this.
            cover.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (player != mine) return;
                backdrop.Keep();
                mine.WindowIsDrawn();
            }));
        }

        void End()
        {
            limit.Stop();
            player.Stop();
            player = null;
            plan = null;
            if (window != null)
            {
                window.StateChanged -= OnStateChanged;
                window.PreviewKeyDown -= OnKey;
                window = null;
            }
            cover.Visibility = Visibility.Collapsed;
            cover.Picture = null;
            backdrop.Drop();
            Ended();
        }

        // The window behind gets no key. Alt and F4 still close it.
        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.System) return;
            if (e.Key == Key.Escape || e.Key == Key.Enter || e.Key == Key.Space) Skip();
            e.Handled = true;
        }
    }
}
