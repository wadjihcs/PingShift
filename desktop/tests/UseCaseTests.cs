using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Tests.Fast
{
    public static class SwitchTests
    {
        public static async Task ItTurnsOnAndOff()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            Expect.SameList(new[] { "Starting: Finding the fastest routes.", "Starting: Almost there.", "On: " }, pc.Seen);
            Expect.Same(77, pc.Tunnel.Relay, "the relay that the tunnel watches");
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now);
            Expect.True(!pc.Tunnel.IsUp && !pc.Relay.Running, "nothing is left on");
        }

        public static async Task WithoutAServerOrKeyNothingHappens()
        {
            foreach (Access a in new[] { Some.Access(""), Some.Access(keyError: "damaged") })
            {
                var pc = new FakePc(a);
                await pc.Switch.Press();
                Expect.Same("Off: ", pc.Now);
                Expect.Same(null, pc.Relay.For, "the relay");
            }
        }

        public static async Task TheFirstTimeItIsInstalled()
        {
            var pc = new FakePc();
            pc.Tunnel.Installed = false;
            await pc.Switch.Press();
            Expect.True(pc.Seen.Contains("Starting: First time only: say yes to Windows."), "it says why Windows asks");
            Expect.Same("On: ", pc.Now);
            Expect.Same(1, pc.Tunnel.Installs, "installations");
        }

        static async Task Fails(string message, Action<FakePc> problem)
        {
            var pc = new FakePc();
            problem(pc);
            await pc.Switch.Press();
            Expect.Same("Off: " + message, pc.Now);
            Expect.True(!pc.Tunnel.IsUp && !pc.Relay.Running, "nothing is left on");
        }

        public static async Task EveryProblemBringsTheNormalRouteBack()
        {
            await Fails("pathrelay.exe is missing. It belongs in the same folder as Skippr.", pc => pc.Relay.CanStart = false);
            await Fails("The server didn't answer. Your game keeps its normal route.", pc => pc.Relay.Answers = false);
            await Fails("bad key", pc => { pc.Relay.Dies = true; pc.Relay.Error = "bad key"; });
            await Fails("Windows wasn't allowed to do it, so nothing changed.", pc => { pc.Tunnel.Installed = false; pc.Tunnel.Answer = Installation.Refused; });
            await Fails("Windows couldn't set up the relay. Restart your PC and try again.", pc => { pc.Tunnel.Installed = false; pc.Tunnel.Answer = Installation.Failed; });
            await Fails("Windows couldn't start the relay. Try again.", pc => pc.Tunnel.Works = false);
        }

        public static async Task ItAsksDuringAMatch()
        {
            var pc = new FakePc();
            pc.League.InMatch = true;
            pc.User.Answer = false;
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now, "after no");
            pc.User.Answer = true;
            await pc.Switch.Press();
            Expect.Same("On: ", pc.Now, "after yes");
            Expect.Same("You're in a match. Turning the relay on can disconnect you for a moment. Turn it on now?", pc.User.Questions.Last());
        }

        public static async Task AnotherTunnelComesFirst()
        {
            var pc = new FakePc();
            pc.Others.Name = "ShadowPing";
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now);
            Expect.Same("ShadowPing", pc.Switch.Other);
        }

        public static async Task ARelayThatWasLeftOnIsPickedUpWithoutQuestions()
        {
            var pc = new FakePc();
            await pc.Switch.Resume();
            Expect.Same(0, pc.Seen.Count, "changes when nothing was left on");
            pc.Tunnel.IsUp = pc.League.InMatch = true;
            await pc.Switch.Resume();
            Expect.Same("On: ", pc.Now);
            Expect.Same(0, pc.User.Questions.Count, "questions");
            var bare = new FakePc(Some.Access(""));
            bare.Tunnel.IsUp = true;
            await bare.Switch.Resume();
            Expect.True(!bare.Tunnel.IsUp, "without a server it is closed");
        }

        public static async Task IfWindowsDoesNotSwitchItOffItSaysSo()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            pc.Tunnel.Stuck = true;
            Expect.True(await pc.Switch.TurnOff(false), "removing it helps");
            Expect.Same(1, pc.Tunnel.Removals, "removals");
            Expect.True(pc.Seen.Contains("Stopping: Say yes to Windows to turn it off."), "it says why Windows asks");
            pc.Tunnel.Stuck = false;
            await pc.Switch.Press();
            pc.Tunnel.Stuck = pc.Tunnel.StuckForGood = true;
            Expect.True(!await pc.Switch.TurnOff(false), "it is still on");
            Expect.Same("On: It's still on, because Windows didn't switch it off.", pc.Now);
        }

        static async Task<FakePc> On()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            return pc;
        }

        public static async Task ADeadServerSwitchesItOff()
        {
            FakePc pc = await On();
            pc.Relay.Running = false;
            await pc.Switch.Watch(false, null, null);
            Expect.Same("Off: Your server stopped answering, so the relay was switched off. Your normal route is back.", pc.Now);
            Expect.SameList(new[] { "The relay was switched off: Your server stopped answering. Your normal route is back." }, pc.User.Told);
        }

        public static async Task IfThatFailsItIsNotTriedAgainAndAgain()
        {
            FakePc pc = await On();
            pc.Relay.Running = false;
            pc.Tunnel.Stuck = pc.Tunnel.StuckForGood = true;
            for (int i = 0; i < 3; i++) await pc.Switch.Watch(false, null, null);
            Expect.Same("NoReply: Your server stopped answering, but Windows didn't switch the relay off. Press the button to try again.", pc.Now);
            Expect.Same(1, pc.Tunnel.Removals, "permission prompts");
        }

        public static async Task ASilentMatchOnlyBlamesTheRelayIfItCarriesIt()
        {
            FakePc pc = await On();
            pc.Clock.Pass(21);
            await pc.Switch.Watch(true, "104.160.141.3", null);
            Expect.Same("On: It's on, but nothing is reaching your match yet.", pc.Now, "another server's match");
            await pc.Switch.Watch(true, "162.249.72.5", null);
            Expect.Same("Off: Your match got no answer through the relay, so the relay was switched off. Your normal route is back.", pc.Now, "a match on a server the relay takes");
        }

        public static async Task ASlowerRelayIsNotTurnedOn()
        {
            var pc = new FakePc();
            pc.Preferences.Normal = 64;
            pc.Relay.Times = new double?[] { null, 350 };
            await pc.Switch.Press();
            Expect.Same("Off: The relay would be slower now (350 ms, normally 64), so your game keeps its normal route.", pc.Now);
            Expect.Same(0, pc.Tunnel.Relay, "the relay that got the game's traffic");
            Expect.True(!pc.Relay.Running, "nothing is left on");
            pc.Relay.Times = new double?[] { 94, 350 };
            await pc.Switch.Press();
            Expect.Same("On: ", pc.Now, "the faster path counts");
        }

        public static async Task ALagRightNowCountsMoreThanTheAverage()
        {
            var pc = new FakePc();
            pc.Relay.Times = new double?[] { 110, 120 };
            for (int i = 0; i <= 30; i++)
            {
                pc.League.Match = Some.Match(pc.Clock.Now, 30, n => n > 24 ? 160 : 50);
                await pc.Overview.Refresh(true);
                pc.Clock.Pass(10);
            }
            Expect.Same(72.0, pc.Preferences.Normal, "the match's average");
            await pc.Switch.Press();
            Expect.Same("On: ", pc.Now, "faster than the last minute, slower than the average");
        }

        // One look every two seconds, as the app does it.
        static async Task Look(FakePc pc, double seconds, string match, double? ping)
        {
            for (double s = 0; s < seconds; s += 2) { pc.Clock.Pass(2); await pc.Switch.Watch(false, match, ping); }
        }

        public static async Task ItIsSwitchedOffWhenItBecomesFarSlower()
        {
            var pc = new FakePc();
            pc.Preferences.Normal = 64;
            await pc.Switch.Press();
            await Look(pc, 60, "162.249.72.5", 160);
            Expect.Same("On: ", pc.Now, "the normal route may be slow by now too");
            await Look(pc, 20, "162.249.72.5", 372);
            await Look(pc, 2, "162.249.72.5", 60);
            await Look(pc, 28, "162.249.72.5", 372);
            Expect.Same("On: ", pc.Now, "a short bad moment");
            await Look(pc, 2, "162.249.72.5", 372);
            Expect.Same("Off: Your ping through the relay was 372 ms, normally 64, so the relay was switched off. Your normal route is back.", pc.Now);
            Expect.SameList(new[] { "The relay was switched off: Your ping through the relay was 372 ms, normally 64. Your normal route is back." }, pc.User.Told);
        }

        public static async Task AMatchOnAnotherRouteSaysNothingAboutTheRelay()
        {
            FakePc pc = await On();
            await Look(pc, 60, "104.160.141.3", 372);
            Expect.Same("On: ", pc.Now);
            pc.Relay.Status = Some.Paths(350, 360);
            await Look(pc, 30, null, null);
            Expect.Same("Off: Your ping through the relay was 350 ms, so the relay was switched off. Your normal route is back.", pc.Now, "slow paths, without a match and without a normal ping");
        }
    }

    public static class OverviewTests
    {
        public static async Task ItLooksLessOftenOutOfSight()
        {
            var pc = new FakePc();
            for (int i = 0; i < 10; i++) await pc.Overview.Refresh(false);
            Expect.Same(2, pc.League.Reads, "looks out of sight");
            await pc.Overview.Refresh(true);
            Expect.Same(3, pc.League.Reads, "looks in sight");
        }

        public static async Task ItLearnsTheRunningMatchsServer()
        {
            var pc = new FakePc();
            pc.League.Server = "104.160.141.3";
            await pc.Overview.Refresh(true);
            Expect.Same(1, pc.Servers.All.Length, "servers before the match");
            pc.League.InMatch = true;
            await pc.Overview.Refresh(true);
            await pc.Switch.Press();
            Expect.SameList(new[] { "162.249.72.5", "104.160.141.3" }, pc.Relay.For, "what the relay takes");
        }

        public static async Task ItRemembersTheNormalPing()
        {
            var pc = new FakePc();
            for (int i = 0; i <= 7; i++)
            {
                pc.League.Match = Some.Match(pc.Clock.Now, 30, n => n > 23 ? 120 : 40);
                await pc.Overview.Refresh(true);
                Expect.Same(i < 6 ? 0.0 : 120.0, pc.Preferences.Normal, "after " + i * 10 + " seconds");
                pc.Clock.Pass(10);
            }
            await pc.Switch.Press();
            pc.League.Match = Some.Match(pc.Clock.Now, 30, n => 50);
            for (int i = 0; i < 10; i++) { await pc.Overview.Refresh(true); pc.Clock.Pass(2); }
            Expect.Same(120.0, pc.Overview.Now.Normal, "the relay's ping doesn't count");
        }

        public static async Task ItSaysWhenLeagueOpens()
        {
            var pc = new FakePc();
            await pc.Overview.Refresh(true);
            pc.League.IsOpen = true;
            for (int i = 0; i < 2; i++) await pc.Overview.Refresh(true);
            Expect.SameList(new[] { "League of Legends is open: Turn the relay on before champion select." }, pc.User.Told);
            pc.League.IsOpen = false;
            await pc.Overview.Refresh(true);
            pc.League.IsOpen = true;
            pc.Preferences.Notify = false;
            await pc.Overview.Refresh(true);
            Expect.Same(1, pc.User.Told.Count, "messages when they are off");
        }
    }

    public static class DiagnosisTests
    {
        static string Test(FakeProbe probe, int step, FakePc pc = null)
        {
            pc = pc ?? new FakePc();
            Finding f = new Diagnosis(probe, pc.Switch, pc.Connection).Steps[step].Run().Result;
            return f.Grade + " | " + f.Ping + " | " + f.Loss + " | " + f.Text;
        }

        public static void TheRouterAndTheProvider()
        {
            Expect.Same("Good | 2 ms | 0% | Good", Test(new FakeProbe(), 0));
            Expect.Same("Bad | – | – | No router found", Test(new FakeProbe { Address = null }, 0));
            Expect.Same("Bad | 12 ms | 0% | Your Wi-Fi or router is slow", Test(new FakeProbe { Times = Enumerable.Repeat(12.0, 10).ToArray() }, 0));
            Expect.Same("Good | 12 ms | 0% | Good", Test(new FakeProbe { Times = Enumerable.Repeat(12.0, 10).ToArray() }, 1));
            Expect.Same("Bad | 1 ms | 20% | The line to your provider is slow", Test(new FakeProbe { Times = new double[8] }, 1));
            Expect.Same("Fair | – | 100% | It doesn't answer pings", Test(new FakeProbe { Times = new double[0] }, 1));
            Expect.Same("Fair | – | – | It doesn't answer pings", Test(new FakeProbe { Next = null }, 1));
        }

        static FakeProbe Links(int fast, int slow, int dead)
        {
            return new FakeProbe { Links = new Queue<double?>(Enumerable.Repeat<double?>(40, fast).Concat(Enumerable.Repeat<double?>(130, slow)).Concat(Enumerable.Repeat<double?>(null, dead))) };
        }

        public static void TheLinksAbroad()
        {
            Expect.Same("Good | 40 to 130 ms | 0% | 12 of 16 routes are fast", Test(Links(12, 4, 0), 2));
            Expect.Same("Fair | 40 to 130 ms | 25% | 4 of 16 routes are fast. Your provider is crowded", Test(Links(4, 8, 4), 2));
            Expect.Same("Bad | 130 to 130 ms | 0% | 0 of 16 routes are fast. Your provider is crowded", Test(Links(0, 16, 0), 2));
            Expect.Same("Bad | – | 100% | Nothing abroad answers", Test(Links(0, 0, 16), 2));
        }

        public static async Task TheRelay()
        {
            Expect.Same("None | – | – | No server yet", Test(new FakeProbe(), 3, new FakePc(Some.Access(""))));
            var pc = new FakePc();
            Expect.Same("None | – | – | The relay is off", Test(new FakeProbe(), 3, pc));
            await pc.Switch.Press();
            Expect.Same("Good | 40 ms | – | Good", Test(new FakeProbe(), 3, pc));
            pc.Relay.Status = Some.Paths(null, 61);
            Expect.Same("Fair | 61 ms | – | Slow", Test(new FakeProbe(), 3, pc));
            pc.Relay.Status = Some.Paths(null, null);
            Expect.Same("Bad | – | 100% | It doesn't answer", Test(new FakeProbe(), 3, pc));
        }
    }
}
