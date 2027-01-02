using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.Games;
using Skippr.Presentation;
using Skippr.Presentation.Home;
using Skippr.Presentation.Pages;
using Skippr.Presentation.Shell;
using Skippr.Presentation.Tray;
using Skippr.UseCases;

namespace Skippr.Tests.Window
{
    /// <summary>The real window and its pages with nothing real behind them. It opens far outside the screen and leaves the keyboard alone.</summary>
    class Screen : IDisposable
    {
        static Theme theme;
        static readonly EmbeddedAssets Assets = new EmbeddedAssets();
        public readonly FakePc Pc = new FakePc();
        public readonly IPage[] Pages;
        public readonly GamesPage Games;
        public readonly TestPage Test;
        public readonly MainWindow Main;

        /// <summary>The look, which can only be made once.</summary>
        public static Theme Theme
        {
            get
            {
                if (theme != null) return theme;
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                return theme = new Theme(Assets);
            }
        }

        public Screen()
        {
            Games = new GamesPage(Theme, new GameFinder(new RiotGames(), new SteamGames()));
            Test = new TestPage(Theme, new Diagnosis(new FakeProbe { Links = new Queue<double?>(Enumerable.Range(0, 16).Select(i => (double?)(i < 6 ? 41 : 128))) }, Pc.Switch, Pc.Connection), new Report(Pc.Clock, "Skippr"), new FakeClipboard());
            Pages = new IPage[] { new HomePage(Theme, Assets), Games, new RoutesPage(Theme), Test, new SettingsPage(Theme, Pc.Preferences, new FakeAutoStart()) };
            Main = new MainWindow(Theme, Assets, Pages);
            System.Windows.Window w = Main.Window;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = -9000;
            w.Width = 1120;
            w.Height = 716;
            w.ShowActivated = w.ShowInTaskbar = false;
            w.Show();
        }

        public void Dispose() { Main.Window.Close(); }

        /// <summary>Everything in the window, in its real size.</summary>
        public FrameworkElement Whole { get { return (FrameworkElement)((Viewbox)Main.Window.Content).Child; } }

        /// <summary>The pages that can be seen right now.</summary>
        public string Shown { get { return string.Join(" and ", Pages.Where(p => p.View.Visibility == Visibility.Visible).Select(p => p.Title)); } }

        /// <summary>Lets the window work for a while, so that what moves arrives.</summary>
        public static void Pass(double seconds) { Wait(Task.Delay(TimeSpan.FromSeconds(seconds))); }

        /// <summary>What is in a window, with the window's own look. A window that isn't open can't be drawn, but this can.</summary>
        public static Border Inside(System.Windows.Window window)
        {
            var content = (UIElement)window.Content;
            window.Content = null;
            var inside = new Border { Child = content, Background = window.Background, UseLayoutRounding = true };
            TextElement.SetForeground(inside, window.Foreground);
            TextElement.SetFontFamily(inside, window.FontFamily);
            TextElement.SetFontSize(inside, window.FontSize);
            return inside;
        }

        public static void Wait(Task task)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            while (!task.IsCompleted && DateTime.UtcNow < end) Dispatcher.CurrentDispatcher.Invoke(() => Thread.Sleep(5), DispatcherPriority.Background);
            task.Wait(0);
            Expect.True(task.IsCompleted, "it ended in time");
        }

        public static RenderTargetBitmap Picture(FrameworkElement what)
        {
            var image = new RenderTargetBitmap((int)what.ActualWidth, (int)what.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(what);
            return image;
        }

        /// <summary>The same as plain numbers, to compare.</summary>
        public static byte[] Dots(FrameworkElement what)
        {
            RenderTargetBitmap image = Picture(what);
            var dots = new byte[image.PixelHeight * image.PixelWidth * 4];
            image.CopyPixels(dots, image.PixelWidth * 4, 0);
            return dots;
        }

        public void Shoot(string name) { Save(name, Picture(Whole)); }

        /// <summary>Draws something that is already on a shown window.</summary>
        public static void Shoot(string name, FrameworkElement what) { Save(name, Picture(what)); }

        public static void Shoot(string name, FrameworkElement what, double width, double height)
        {
            what.Measure(new Size(width, height));
            what.Arrange(new Rect(0, 0, width, double.IsInfinity(height) ? what.DesiredSize.Height : height));
            what.UpdateLayout();
            Save(name, Picture(what));
        }

        static void Save(string name, BitmapSource image)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            string folder = Directory.CreateDirectory(Path.Combine(Run.Folder, "pictures")).FullName;
            using (FileStream f = File.Create(Path.Combine(folder, name + ".png"))) png.Save(f);
        }

        /// <summary>All controls of a kind in a page.</summary>
        public static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                var found = child as T;
                if (found != null) yield return found;
                var next = child as DependencyObject;
                if (next != null) foreach (T deeper in All<T>(next)) yield return deeper;
            }
        }
    }

    /// <summary>A status for each thing the window can say. The numbers are made up.</summary>
    static class States
    {
        static readonly DateTime Now = DateTime.UtcNow;
        // A bad evening on the normal route, and one that Skippr takes over after two minutes.
        static readonly MatchReadings Slow = Some.Match(Now, 30, i => 121 + i * 7 % 21, 18, i => i == 5 ? 9 : 0), Fast = Some.Match(Now, 30, i => i <= 12 ? 126 + i * 5 % 9 : 86 + i * 3 % 7, 3, i => i == 9 ? 3 : 0);
        static readonly double?[] Routes = { 79, 80, 84, 88, 121, 122, 124, 126, 129, 131, 133, 137, 140, 144, 149, 152, 158, 163, 170, null };

        static Status On(RelayState state, string message = "")
        {
            return new Status
            {
                Access = Some.Access(city: "Brussels"), HasLog = true, Installed = true, Normal = 129, Live = true, State = state, TurnedOn = true, Message = message == "" ? null : message,
                Match = Fast, Carried = Enumerable.Range(1, 30).Select(i => (bool?)(i > 12)).ToArray(), Paths = new PathStatus { InUse = new List<double?> { 79, 80 }, All = Routes.ToList(), Open = 1002, Received = 1 }
            };
        }

        static Status Off(RelayState state = RelayState.Off, string message = null)
        {
            return new Status { Access = Some.Access(city: "Brussels"), HasLog = true, Installed = true, Normal = 129, Live = true, State = state, Message = message, Match = Slow, Carried = Enumerable.Repeat((bool?)false, 30).ToArray() };
        }

        static Status With(Status s, Action<Status> change)
        {
            change(s);
            return s;
        }

        static void WithoutMatch(Status s)
        {
            s.Match = null;
            s.Carried = null;
            s.Live = false;
        }

        public static readonly Dictionary<string, Status> All = new Dictionary<string, Status>
        {
            { "off", Off() },
            { "off-after-a-match", With(Off(), s => s.Live = false) },
            { "off-never-played", With(Off(), WithoutMatch) },
            { "off-no-answer", Off(message: "The Skippr server didn't answer. Your game keeps its normal route.") },
            { "another-program", With(Off(), s => s.Other = "ShadowPing") },
            { "no-server", With(Off(), s => s.Access = Some.Access("")) },
            { "connecting", Off(RelayState.Starting) },
            { "ready", With(On(RelayState.Standby), s => { WithoutMatch(s); s.Paths = null; }) },
            { "normal-is-faster", With(On(RelayState.Standby, "Your normal route takes 68 ms, and Skippr would take 89."), s => { s.Match = Some.Match(Now, 30, i => 66 + i % 4); s.Carried = new bool?[30]; }) },
            { "on", On(RelayState.On) },
            { "on-through-google", With(On(RelayState.On), s => s.Paths = new PathStatus { InUse = new List<double?> { 72, 79 }, Detours = new[] { true, false }, All = Routes.Take(16).Concat(new double?[] { 72, 74, 76, null }).ToList() }) },
            { "server-is-silent", With(On(RelayState.Standby, "The Skippr server doesn't answer, so your game keeps its normal route."), s => { s.NoAnswer = true; s.Carried = new bool?[30]; s.Paths = null; }) },
            { "no-reply", On(RelayState.NoReply, "The Skippr server stopped answering. Press the button to turn it off.") }
        };
    }

    public static class WindowTests
    {
        [DllImport("user32.dll")]
        static extern int GetWindowRgn(IntPtr window, IntPtr region);
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);
        [DllImport("gdi32.dll")]
        static extern bool PtInRegion(IntPtr region, int x, int y);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr thing);

        public static void TheMenuOpensThePages()
        {
            using (var s = new Screen())
            {
                List<RadioButton> menu = Screen.All<RadioButton>(s.Whole).ToList();
                Expect.SameList(new[] { "Home", "Games", "Routes", "Test", "Settings" }, menu.Select(b => (string)b.Content));
                Expect.Same("Home", s.Shown, "at the start");
                menu[3].IsChecked = true;
                Screen.Pass(0.2);
                Expect.Same("Home and Test", s.Shown, "while the blade wipes");
                Screen.Pass(0.6);
                Expect.Same("Test", s.Shown, "afterwards");
                foreach (int i in new[] { 4, 0, 2 }) { menu[i].IsChecked = true; Screen.Pass(0.1); }
                Screen.Pass(0.7);
                Expect.Same("Routes", s.Shown, "after three quick clicks");
                Expect.True(s.Pages[2].View.Clip == null, "all of the page can be seen");
            }
        }

        // One dot of the picture, on the blue plates behind the window's right edge.
        static bool IsBlue(Screen s)
        {
            Screen.Pass(0.7);
            var dot = new byte[4];
            Screen.Picture(s.Whole).CopyPixels(new Int32Rect(1113, 640, 1, 1), dot, 4, 0);
            return dot[0] > 200 && dot[3] == 255;
        }

        public static void TheWindowIsBlueOnlyWhileSkipprIsOnAndWorks()
        {
            using (var s = new Screen())
            {
                Func<string, bool> blue = state => { s.Main.Draw(States.All[state]); return IsBlue(s); };
                Expect.SameList(new[] { false, true, true, false, false }, new[] { "connecting", "ready", "on", "no-reply", "off" }.Select(blue));
            }
        }

        // Whether clicks there reach the window. left and top are parts of its size.
        static bool IsInside(System.Windows.Window w, double left, double top)
        {
            IntPtr region = CreateRectRgn(0, 0, 0, 0);
            try
            {
                Expect.True(GetWindowRgn(new WindowInteropHelper(w).Handle, region) != 0, "the window has a shape");
                Matrix pixels = PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice;
                Point p = pixels.Transform(new Point(left * w.ActualWidth, top * w.ActualHeight));
                return PtInRegion(region, (int)p.X, (int)p.Y);
            }
            finally { DeleteObject(region); }
        }

        public static void TheWindowHasTheShapeOfItsMetal()
        {
            using (var s = new Screen())
            {
                System.Windows.Window w = s.Main.Window;
                // Three cut corners, a place that is inside at the full size only if the shape didn't shrink along, and the middle.
                Func<string> shape = () => string.Concat(new[] { IsInside(w, 0.005, 0.005), IsInside(w, 0.995, 0.03), IsInside(w, 0.02, 0.97), IsInside(w, 0.9, 0.93), IsInside(w, 0.5, 0.5) }.Select(x => x ? "#" : "."));
                Screen.Pass(0.1);
                Expect.Same("...##", shape());
                w.Width = 784;
                w.Height = 501;
                Screen.Pass(0.2);
                Expect.Same("...##", shape(), "a small window");
            }
        }

        public static void ThePagesOnlyMoveWhileTheWindowIsUsed()
        {
            using (var s = new Screen())
            {
                // It is open, but the user is somewhere else: most likely in the game.
                s.Main.Draw(States.All["on"]);
                Screen.Pass(0.9);
                byte[] first = Screen.Dots(s.Whole), second;
                Screen.Pass(0.5);
                second = Screen.Dots(s.Whole);
                Expect.True(first.SequenceEqual(second), "nothing moves");
            }
        }
    }

    /// <summary>The app as a whole, with a PC that doesn't exist behind it.</summary>
    public static class DesktopAppTests
    {
        static void Press(FrameworkElement inside, string name) { Screen.All<Button>(inside).Single(b => b.Name == name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }

        // The app without its icon in the tray. ended: how often it wanted to end.
        static MiniWindow Start(Screen s, Action ended)
        {
            var mini = new MiniWindow(Screen.Theme);
            App(s, mini, new FakeBoard()).Ended += ended;
            return mini;
        }

        static DesktopApp App(Screen s, MiniWindow mini, FakeBoard board)
        {
            var updates = new Updates(board, new FakeSetup(), s.Pc.League, s.Pc.User, s.Pc.User, s.Pc.Clock, new Version("0.7.0"));
            return new DesktopApp(s.Pc.Overview, s.Pc.Switch, updates, s.Pc.Preferences, s.Pc.User, s.Pc.User, s.Main, mini, new TrayIcon(EmbeddedAssets.Program));
        }

        public static void OnceEndedTheAppDoesNotStart()
        {
            foreach (bool open in new[] { true, false })
                using (var s = new Screen())
                {
                    s.Main.Window.Hide();
                    int ended = 0;
                    DesktopApp app = App(s, new MiniWindow(Screen.Theme), new FakeBoard { Last = FakeBoard.Says("0.7.0", true) });
                    app.Ended += () => ended++;
                    app.Run(open);
                    Screen.Pass(0.3);
                    app.Open();
                    Expect.True(ended == 1 && !s.Main.Window.IsVisible, "it ends without its window");
                    Expect.Same(open ? 1 : 0, s.Pc.User.Questions.Count, "goodbyes, which nobody needs each time Windows starts");
                    app.Leave();
                }
        }

        public static void ARunningAppTurnsSkipprOffAndEnds()
        {
            using (var s = new Screen())
            {
                int ended = 0;
                Screen.Wait(s.Pc.Switch.Press());
                Expect.True(s.Pc.Switch.TurnedOn, "Skippr is on");
                DesktopApp app = App(s, new MiniWindow(Screen.Theme), new FakeBoard { There = FakeBoard.Says("0.7.0", true) });
                app.Ended += () => ended++;
                app.Run(false);
                Screen.Pass(0.6);
                Expect.True(ended == 1 && !s.Pc.Switch.TurnedOn && !s.Main.Window.IsVisible && !s.Pc.Tunnel.IsUp, "it is off, and the window is gone");
                Expect.SameList(new[] { "Skippr has ended. Thank you for using it. Your game keeps its normal route, so you can remove Skippr." }, s.Pc.User.Questions, "the only question");
                app.Leave();
            }
        }

        public static void WhoTurnsItOnFromTheTrayHearsWhyItDidNotWork()
        {
            using (var s = new Screen())
            {
                MiniWindow mini = Start(s, () => { });
                s.Main.Window.Hide();
                s.Pc.Others.Name = "ShadowPing";
                Press(mini.Window, "Power");
                Screen.Pass(0.3);
                Expect.SameList(new[] { "Skippr is off: ShadowPing is on. Close it to use Skippr." }, s.Pc.User.Told);
            }
        }

        public static void QuittingWhileItConnectsWaitsForThat()
        {
            using (var s = new Screen())
            {
                int ended = 0;
                MiniWindow mini = Start(s, () => ended++);
                s.Pc.Relay.Answers = false;
                var wait = new TaskCompletionSource<bool>();
                s.Pc.Clock.Slow = wait;
                Press(mini.Window, "Power");
                Screen.Pass(0.2);
                Expect.Same(RelayState.Starting, s.Pc.Switch.State, "it connects");
                Press(mini.Window, "Quit");
                Screen.Pass(0.2);
                wait.SetResult(true);
                Screen.Pass(0.5);
                Expect.True(ended == 1 && s.Pc.Switch.State == RelayState.Off, "it ends once Skippr is off");
            }
        }
    }
}

namespace Skippr.Tests.Pictures
{
    using Skippr.Tests.Window;

    /// <summary>Draws every state and every page to pictures, to look at or to compare with older ones.</summary>
    public static class DrawnTests
    {
        public static void EveryStateAndPage()
        {
            using (var s = new Screen())
            {
                Screen.Wait(s.Games.Load());
                int number = 1;
                Action<string> shoot = name => s.Shoot(number++.ToString("00") + "-" + name);
                foreach (var state in States.All)
                {
                    s.Main.Draw(state.Value);
                    Screen.Pass(0.8);
                    shoot(state.Key);
                }
                foreach (string state in new[] { "off", "on" })
                {
                    s.Main.Draw(States.All[state]);
                    foreach (IPage page in s.Pages.Skip(1))
                    {
                        s.Main.Show(page);
                        Screen.Pass(1);
                        shoot(state + "-" + page.Title.ToLowerInvariant());
                    }
                }
                s.Main.Show(s.Test);
                ((Button)s.Test.View.Tag).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Screen.Pass(3);
                shoot("test-after-it-ran");
            }
        }
    }
}
