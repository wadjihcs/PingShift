using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Media;
using System.Windows.Threading;

namespace Skippr.Presentation.Start
{
    /// <summary>
    /// Shows the animation from a thread of its own. The window starts up behind it, and nothing that keeps the window's thread busy can hold up a picture.
    /// Its events come on the window's thread.
    /// </summary>
    class StartPlayer
    {
        readonly Dispatcher window = Dispatcher.CurrentDispatcher;
        readonly StartPicture picture;
        readonly StartClock clock;
        readonly WarmUp warmUp;
        volatile DispatcherFrame running;
        volatile bool stopped, skipped, windowIsDrawn;
        // Only the thread of the animation uses these.
        ContainerVisual all;
        DrawingVisual scene, curtain;
        TimeSpan? last;

        /// <summary>The place in the window where the pictures appear.</summary>
        public readonly HostVisual Place = new HostVisual();
        /// <summary>From here on its own pictures cover the window.</summary>
        public event Action Began = delegate { };
        public event Action Ended = delegate { };

        public StartPlayer(StartPicture picture, StartClock clock, WarmUp warmUp)
        {
            this.picture = picture;
            this.clock = clock;
            this.warmUp = warmUp;
        }

        public void Start()
        {
            var thread = new Thread(Run) { IsBackground = true, Name = "Start animation" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        /// <summary>The window behind has been drawn once, so the animation can begin.</summary>
        public void WindowIsDrawn() { windowIsDrawn = true; }

        public void Skip() { skipped = true; }

        /// <summary>Ends its thread. No event comes after this.</summary>
        public void Stop()
        {
            stopped = true;
            DispatcherFrame frame = running;
            if (frame != null) frame.Continue = false;
        }

        void Run()
        {
            Dispatcher here = Dispatcher.CurrentDispatcher;
            running = new DispatcherFrame();
            here.UnhandledException += GiveUp;
            all = new ContainerVisual();
            all.Children.Add(scene = new DrawingVisual());
            all.Children.Add(curtain = new DrawingVisual());
            using (DrawingContext c = curtain.RenderOpen()) Door.Shut(c);
            using (var target = new VisualTarget(Place) { RootVisual = all })
            {
                CompositionTarget.Rendering += Step;
                if (!stopped) Dispatcher.PushFrame(running);
                CompositionTarget.Rendering -= Step;
            }
            here.InvokeShutdown();
        }

        void Step(object sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == last) return;                    // WPF sometimes asks twice for the same picture
            double seconds = last == null ? 0 : (now - last.Value).TotalSeconds;
            last = now;
            if (curtain == null) clock.Pass(seconds);
            else if (skipped || warmUp.Pass(seconds, windowIsDrawn)) RaiseCurtain();
            else { Show(warmUp.Next()); return; }
            if (skipped) clock.Skip();
            Show(clock.Time);
            if (clock.Over) End();
        }

        void RaiseCurtain()
        {
            all.Children.Remove(curtain);
            curtain = null;
            Tell(() => Began());
        }

        void Show(double time) { using (DrawingContext c = scene.RenderOpen()) picture.Draw(c, time); }

        // The last picture stays until the window takes it away.
        void End()
        {
            CompositionTarget.Rendering -= Step;
            Tell(() => Ended());
        }

        // A mistake in a drawing must not close the app, which may be carrying a match.
        void GiveUp(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Trace.WriteLine(e.Exception);
            e.Handled = true;
            End();
        }

        void Tell(Action what) { window.BeginInvoke(DispatcherPriority.Send, new Action(() => { if (!stopped) what(); })); }
    }
}
