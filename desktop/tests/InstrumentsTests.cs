using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Skippr.Domain;
using Skippr.Presentation.Instruments;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Tests.Window
{
    /// <summary>The dial, the ping display and the last minutes, as the user sees them.</summary>
    public static class InstrumentsTests
    {
        static readonly Rect Lid = new Rect(130, 205, 100, 30), Mark = new Rect(356, 236, 10, 44), Display = new Rect(200, 500, 120, 30), Bars = new Rect(393, 622, 190, 50);

        static Status In(RelayState state, bool live, params double[] pings)
        {
            return new Status
            {
                State = state, TurnedOn = state.IsTurnedOn(), Access = new Access(new RelayServer("203.0.113.7", "Brussels"), null), HasLog = true, Normal = 129, Live = live && pings.Length > 0,
                Match = pings.Length == 0 ? null : new MatchReadings(DateTime.UtcNow, pings.Select(p => new Sample { Ping = p, Jitter = 3, Sent = 300 })),
                Carried = pings.Length == 0 ? null : pings.Select(p => (bool?)(state == RelayState.On)).ToArray()
            };
        }

        static InstrumentPanel Show(Status s)
        {
            var panel = new InstrumentPanel(Screen.Theme);
            // WPF only moves what belongs to a window. This one is never shown.
            new HwndSource(0, 0, 0, 0, 0, "", IntPtr.Zero) { RootVisual = panel.View };
            panel.Draw(s);
            return panel;
        }

        static List<string> Words(InstrumentPanel p) { return Screen.All<TextBlock>(p.View).Select(t => t.Text).ToList(); }

        static Button Dial(InstrumentPanel p) { return Screen.All<Button>(p.View).Single(); }

        // The share of an area that has a colour, after everything has come to rest.
        static double Share(InstrumentPanel p, Rect area, Func<Color, bool> has)
        {
            p.View.Measure(new Size(1120, 716));
            p.View.Arrange(new Rect(0, 0, 1120, 716));
            p.View.UpdateLayout();
            var picture = new RenderTargetBitmap(1120, 716, 96, 96, PixelFormats.Pbgra32);
            picture.Render(p.View);
            int wide = (int)area.Width, high = (int)area.Height;
            var dots = new byte[wide * high * 4];
            picture.CopyPixels(new Int32Rect((int)area.X, (int)area.Y, wide, high), dots, wide * 4, 0);
            return Enumerable.Range(0, wide * high).Count(i => has(Color.FromRgb(dots[4 * i + 2], dots[4 * i + 1], dots[4 * i]))) / (double)(wide * high);
        }

        static bool Blue(Color c) { return c.B > 200 && c.R < 90; }
        static bool Silver(Color c) { return c.R > 150 && c.G > 150; }

        public static void OnlyWhatSkipprReallyDoesIsBlue()
        {
            var all = new[] { In(RelayState.Off, true, 129), In(RelayState.Standby, true, 129), In(RelayState.On, true, 89), In(RelayState.NoReply, true, 89), In(RelayState.On, true, 89), In(RelayState.Standby, true, 129) };
            all[4].Silent = all[5].NoAnswer = true;
            List<InstrumentPanel> panels = all.Select(Show).ToList();
            Screen.Wait(Task.Delay(800));
            Func<Rect, string> blue = area => string.Join(" ", panels.Select(p => Share(p, area, Blue) > 0.3 ? "blue" : "-"));
            Expect.Same("- blue blue - blue -", blue(Lid), "the dial when off, on the normal route, carrying, without an answer, when nothing reaches the match, and while the server is silent");
            Expect.Same("- blue blue - blue -", blue(Mark), "the line to the screen");
            Expect.Same("- - blue - - -", blue(Display), "the ping display");
        }

        public static void TheDialStaysOnWhileTheMatchChangesItsWay()
        {
            Status changing = In(RelayState.Starting, true, 129);
            InstrumentPanel connecting = Show(changing);
            changing.TurnedOn = true;
            InstrumentPanel on = Show(changing);
            Screen.Wait(Task.Delay(500));
            Expect.True(Share(on, Lid, Blue) > 0.5, "the dial is still blue");
            Expect.True(Share(connecting, Lid, Blue) < 0.1, "it isn't yet while Skippr connects for the first time");
        }

        public static void TheDialOnlyListensWhenAPressDoesSomething()
        {
            InstrumentPanel p = Show(In(RelayState.Off, true, 129));
            int presses = 0;
            p.Pressed += () => presses++;
            Func<RelayState, string, int> press = (state, server) =>
            {
                Status s = In(state, true, 129);
                s.Access = new Access(new RelayServer(server, ""), null);
                p.Draw(s);
                presses = 0;
                Dial(p).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                return presses;
            };
            Expect.Same(1, press(RelayState.Off, "203.0.113.7"), "presses while off");
            Expect.Same("Turn on Skippr", AutomationProperties.GetName(Dial(p)));
            Expect.Same(1, press(RelayState.Starting, "203.0.113.7"), "presses while it connects");
            Expect.Same("Cancel connecting", AutomationProperties.GetName(Dial(p)));
            Expect.Same(0, press(RelayState.Stopping, "203.0.113.7"), "presses while it turns off");
            Expect.True(Dial(p).IsEnabled, "the dial keeps the keyboard while it turns off");
            Expect.Same(0, press(RelayState.Off, ""), "presses without a server");
            Expect.True(!Dial(p).IsEnabled, "without a server the dial is turned off");
            Status other = In(RelayState.Off, true, 129);
            other.Other = "ShadowPing";
            p.Draw(other);
            Expect.True(!Dial(p).IsEnabled, "and while another program is on");
        }

        public static void WithoutAMatchThereAreNoNumbers()
        {
            InstrumentPanel p = Show(In(RelayState.Off, false));
            Expect.SameList(new string[0], Words(p).Where(w => w == "ms" || w.Contains("0")), "numbers");
            Expect.Same(3, Words(p).Count(w => w == "\u2013"), "dashes for the facts");
            p.Draw(In(RelayState.Off, true, 89, 120, 131));
            Expect.SameList(new[] { "ms", "89 to 131 ms", "3 ms", "0 %" }, Words(p).Where(w => w.EndsWith("ms") || w.EndsWith("%")), "numbers once there is a match");
        }

        public static void ABadEveningStaysInsideTheStrip()
        {
            InstrumentPanel p = Show(In(RelayState.Off, true, Enumerable.Range(0, 30).Select(i => i == 20 ? 343.0 : 120).ToArray()));
            InstrumentPanel few = Show(In(RelayState.Off, true, 343, 343, 343));
            Screen.Wait(Task.Delay(800));
            Expect.True(Share(p, new Rect(393, 619, 190, 7), Silver) == 0, "nothing reaches the edge");
            Expect.True(Share(p, new Rect(523, 630, 4, 40), Silver) > 0.9 && Share(p, new Rect(460, 622, 40, 30), Silver) == 0, "the high bar stands out");
            Expect.True(Share(few, new Rect(397, 640, 17, 30), Silver) > 0.5 && Share(few, new Rect(420, 620, 165, 54), Silver) == 0, "three readings stand at the left");
        }

        public static void ALongTextCanBeReadInFull()
        {
            Status s = In(RelayState.Off, true, 129);
            s.Message = "The Skippr server didn't answer. Your game keeps its normal route.";
            InstrumentPanel p = Show(s);
            Func<object> tip = () => Screen.All<TextBlock>(p.View).Single(t => t.Name == "Line").ToolTip;
            Expect.True(tip() == null, "two lines fit");
            s.Message = "The Skippr server stopped answering, so Skippr was turned off. Your normal route is back.";
            p.Draw(s);
            Expect.Same<object>(s.Message, tip(), "the whole text under the mouse");
        }
    }
}
