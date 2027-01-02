using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Skippr.Presentation.Start;
using Skippr.Presentation.Steel;

namespace Skippr.Tests.Fast
{
    public static class StartClockTests
    {
        /// <summary>How many seconds it takes until the end, at 60 pictures a second.</summary>
        static double Left(StartClock clock)
        {
            int pictures = 0;
            while (!clock.Over && pictures < 1000) { clock.Pass(1 / 60.0); pictures++; }
            return pictures / 60.0;
        }

        static void Near(double expected, double actual, string what) { Expect.True(Math.Abs(expected - actual) < 0.05, what + " takes " + expected + " s, not " + actual.ToString("0.00")); }

        public static void TheFirstStartIsLongAndTheOthersAreShort()
        {
            Near(4.43, Left(new StartClock(Plan.Long)), "the long one");
            Near(2.33, Left(new StartClock(Plan.Short)), "the short one");
            Near(0.66, Left(new StartClock(Plan.Long, true)), "only the end of the long one");
        }

        public static void ASlowPictureMakesItLongerAndNotJumpy()
        {
            var clock = new StartClock(Plan.Long);
            clock.Pass(0.7);
            Expect.Same(0.05, clock.Time, "the time after one very slow picture");
        }

        public static void SkippingLeavesOutTheLagButNeverTheNameAndTheDoor()
        {
            foreach (Plan plan in new[] { Plan.Long, Plan.Short })
            {
                var clock = new StartClock(plan);
                clock.Pass(0.02);
                clock.Skip();
                Near((plan.Rise.From - plan.Kick.From) / 4 + plan.Open.To - plan.Rise.From, Left(clock), "the rest after a click");
                var late = new StartClock(plan, true);
                late.Skip();
                Near(plan.Open.To - plan.Open.From, Left(late), "the door after a click");
            }
        }

        public static void ItBeginsWhenTheWindowIsDrawnAndPicturesComeQuickly()
        {
            var warmUp = new WarmUp(new[] { 1.0, 2.0 });
            Expect.SameList(new[] { 1.0, 2.0, 0.0 }, new[] { warmUp.Next(), warmUp.Next(), warmUp.Next() }, "what is drawn before it begins");
            for (int i = 0; i < 20; i++) Expect.True(!warmUp.Pass(0.01, false), "it waits for the window");
            for (int i = 0; i < 7; i++) Expect.True(!warmUp.Pass(0.01, true), "it waits for eight quick pictures");
            Expect.True(!warmUp.Pass(0.2, true), "a slow one starts the count again");
            Expect.Same(8, Enumerable.Range(1, 100).First(i => warmUp.Pass(0.01, true)), "quick pictures before it begins");
            Expect.True(new WarmUp(new[] { 1.0 }).Pass(3, false), "nobody waits longer than three seconds");
        }
    }
}

namespace Skippr.Tests.Animation
{
    using Skippr.Tests.Window;

    public static class StartAnimationTests
    {
        /// <summary>A window far outside the screen with a button under the animation.</summary>
        class Stage
        {
            public readonly StartAnimation Start;
            public readonly Grid Under = new Grid(), All = new Grid { Width = 1120, Height = 716 };
            public readonly System.Windows.Window Window;
            public int Ends;

            public Stage(bool accelerated = true)
            {
                Start = new StartAnimation(Screen.Theme, () => accelerated) { Behind = Under };
                Start.Ended += () => Ends++;
                Under.Children.Add(new Button { Content = "Under it" });
                All.Children.Add(Under);
                All.Children.Add(Start.View);
                Window = new System.Windows.Window { Content = All, Width = 1120, Height = 716, WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Left = -9000, WindowStartupLocation = WindowStartupLocation.Manual };
            }

            /// <summary>Waits until something is so, and says how many seconds that took.</summary>
            public static double Until(Func<bool> fact, string what)
            {
                DateTime from = DateTime.UtcNow;
                var frame = new DispatcherFrame();
                var look = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(5) };
                look.Tick += (o, e) => { if (fact() || DateTime.UtcNow > from.AddSeconds(20)) frame.Continue = false; };
                look.Start();
                Dispatcher.PushFrame(frame);
                look.Stop();
                Expect.True(fact(), what);
                return (DateTime.UtcNow - from).TotalSeconds;
            }

            public void Wait(double seconds)
            {
                DateTime end = DateTime.UtcNow.AddSeconds(seconds);
                Until(() => DateTime.UtcNow >= end, "time passes");
            }

            /// <summary>Presses a key in the window and says whether anything in it would have got the key.</summary>
            public bool Reaches(Key key)
            {
                var press = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(Under), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
                Under.Children[0].RaiseEvent(press);
                return !press.Handled;
            }

            public void Click()
            {
                var hit = (UIElement)All.InputHitTest(new Point(560, 350));
                hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
            }

            public bool Covers { get { return new[] { new Point(560, 350), new Point(5, 5), new Point(1000, 30) }.All(p => All.InputHitTest(p) == Start.View); } }
        }

        public static void ItTakesClicksAndKeysUntilTheEndAndThenGivesTheWindowBack()
        {
            var s = new Stage();
            s.Window.Show();
            Expect.True(!s.Covers && s.Reaches(Key.Tab), "the window works before it plays");
            s.Start.Play(false);
            s.Wait(0.3);
            Expect.True(s.Covers && s.Start.Playing, "it takes every click while it plays");
            Expect.True(!s.Reaches(Key.Tab) && !s.Reaches(Key.A), "it takes every key while it plays");
            Stage.Until(() => s.Ends > 0, "it ends");
            Expect.True(!s.Covers && s.Reaches(Key.Tab) && !s.Start.Playing, "the window works again");
            Expect.Same(Visibility.Collapsed, s.Start.View.Visibility);
            Expect.True(s.Under.CacheMode == null, "the window is drawn as always again");
            s.Wait(0.2);
            Expect.Same(1, s.Ends, "how often it says that it ended");
            s.Window.Close();
        }

        public static void AClickOrEscapeMakesItShorter()
        {
            foreach (bool click in new[] { true, false })
            {
                var s = new Stage();
                s.Window.Show();
                s.Start.Play(true);
                s.Wait(0.2);
                if (click) s.Click();
                else s.Reaches(Key.Escape);
                double left = Stage.Until(() => s.Ends > 0, "it ends");
                Expect.True(left > 1.2 && left < 2.5, "1.5 s are left of the long one, not " + left.ToString("0.0"));
                s.Window.Close();
            }
        }

        public static void ItWaitsUntilTheWindowIsThere()
        {
            var s = new Stage();
            s.Start.Play(false);
            s.Wait(0.3);
            Expect.True(s.Start.Playing && s.Ends == 0, "it waits");
            s.Window.Show();
            double took = Stage.Until(() => s.Ends > 0, "it ends");
            Expect.True(took > 2.3 && took < 4, "the whole short one plays once the window is shown, which takes 2.3 s and a moment, not " + took.ToString("0.0"));
            s.Window.Close();
        }

        public static void HidingOrMinimizingTheWindowEndsIt()
        {
            foreach (Action<System.Windows.Window> leave in new Action<System.Windows.Window>[] { w => w.Hide(), w => w.WindowState = WindowState.Minimized })
            {
                var s = new Stage();
                s.Window.Show();
                s.Start.Play(true);
                s.Wait(0.3);
                leave(s.Window);
                Expect.Same(1, s.Ends, "how often it ended when the window was left");
                s.Window.Show();
                s.Window.WindowState = WindowState.Normal;
                s.Wait(0.1);
                Expect.True(!s.Covers && !s.Start.Playing, "the window is free when it comes back");
                s.Window.Close();
            }
        }

        public static void WithoutAGraphicsCardOnlyTheDoorOpens()
        {
            var s = new Stage(false);
            s.Window.Show();
            s.Start.Play(true);
            double took = Stage.Until(() => s.Ends > 0, "it ends");
            Expect.True(took > 0.6 && took < 2, "only the door opens, which takes 0.7 s and not " + took.ToString("0.0"));
            s.Window.Close();
        }

        public static void NothingOfItStaysInMemory()
        {
            var s = new Stage(false);
            s.Window.Show();
            WeakReference place = Played(s);
            s.Wait(0.3);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Expect.True(!place.IsAlive, "its pictures are gone");
            s.Window.Close();
        }

        // In a function of its own, or this one's variables would keep them.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference Played(Stage s)
        {
            s.Start.Play(false);
            var place = new WeakReference(VisualTreeHelper.GetChild(s.Start.View, 0));
            Stage.Until(() => s.Ends > 0, "it ends");
            return place;
        }

        /// <summary>How much of each pixel a drawing covers, 0 to 255.</summary>
        static byte[] Covered(Action<DrawingContext> draw)
        {
            var visual = new DrawingVisual();
            using (DrawingContext c = visual.RenderOpen()) draw(c);
            var picture = new RenderTargetBitmap(1120, 716, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            var pixels = new byte[1120 * 716 * 4];
            picture.CopyPixels(pixels, 1120 * 4, 0);
            return Enumerable.Range(0, 1120 * 716).Select(i => pixels[i * 4 + 3]).ToArray();
        }

        static byte[] Covered(Plan plan, double time) { return Covered(c => new StartPicture(plan, Screen.Theme.Text).Draw(c, time)); }

        public static void TheWindowIsHiddenUntilTheDoorOpensOntoIt()
        {
            foreach (Plan plan in new[] { Plan.Long, Plan.Short })
            {
                foreach (double time in new[] { 0, plan.Kick.From - 0.02, plan.Tip.To, plan.Hit.From + 0.05, plan.Open.From })
                    Expect.True(Covered(plan, time).All(a => a > 250), "nothing of the window shows at " + time);
                byte[] half = Covered(plan, (plan.Open.From + plan.Open.To) / 2 - 0.05);
                Expect.True(half[350 * 1120 + 560] == 0 && half[5 * 1120 + 700] == 255 && half[690 * 1120 + 560] == 255, "the door opens from the middle");
                // The plate shows its own name from then on, 34 high at 36,36.
                byte[] plate = Covered(c =>
                {
                    c.PushTransform(new MatrixTransform(0.34, 0, 0, 0.34, 36, 36));
                    c.Word("SKIPPR", Brushes.Black);
                });
                Expect.True(Covered(plan, plan.Open.To).Zip(plate, (a, b) => Math.Abs(a - b)).Max() < 40, "at the end only the name is left, exactly where the plate has it");
            }
        }

        public static void TheStartAnimationLeavesTheWindowAsItIs()
        {
            using (var s = new Screen())
            {
                s.Main.Draw(States.All["off"]);
                Screen.Pass(1);
                byte[] before = Screen.Dots(s.Whole);
                s.Main.Greet(false);
                Screen.Pass(0.1);
                Expect.True(!Screen.Dots(s.Whole).SequenceEqual(before), "it covers the window");
                // It is over after 3 seconds, and this lets the window's thread rest meanwhile.
                DateTime end = DateTime.UtcNow.AddSeconds(4.5);
                Stage.Until(() => DateTime.UtcNow > end, "time passes");
                Expect.True(Screen.Dots(s.Whole).SequenceEqual(before), "then everything is there again");
            }
        }
    }
}
