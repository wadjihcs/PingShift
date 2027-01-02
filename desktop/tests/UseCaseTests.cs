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
            Expect.SameList(new[] { "Starting: Finding the fastest routes.", "Standby: " }, pc.Seen);
            Expect.Same(0, pc.Tunnel.Relay, "the relay that got the game's traffic without a match");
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
            Expect.Same("Standby: ", pc.Now);
            Expect.Same(1, pc.Tunnel.Installs, "installations");
        }

        public static async Task PressingAgainCancels()
        {
            var pc = new FakePc();
            pc.Relay.Answers = false;
            var wait = new TaskCompletionSource<bool>();
            pc.Clock.Slow = wait;
            Task turningOn = pc.Switch.Press();
            Expect.Soon(() => pc.Now == "Starting: Finding the fastest routes.", 5, "it is turning on");
            await pc.Switch.Press();
            Expect.Same("Stopping: ", pc.Now);
            await pc.Switch.Press();
            wait.SetResult(true);
            await turningOn;
            Expect.Same("Off: ", pc.Now, "without a complaint");
            Expect.True(!pc.Relay.Running && !pc.Tunnel.IsUp, "nothing is left on");
            pc.Relay.Answers = true;
            await pc.Switch.Press();
            Expect.Same("Standby: ", pc.Now, "the next press");
        }

        public static async Task ItIsTurnedOnUntilTheUserOrAProblemTurnsItOff()
        {
            var pc = new FakePc();
            var seen = new List<string>();
            pc.Switch.Changed += () => seen.Add(pc.Switch.State + " " + pc.Switch.TurnedOn);
            await pc.Switch.Press();
            await pc.Play(72, 113);
            pc.League.InMatch = false;
            await pc.Overview.Refresh(true);
            await pc.Switch.Press();
            Expect.SameList(new[] { "Starting False", "Standby True", "Starting True", "On True", "Stopping True", "Standby True", "Stopping False", "Off False" }, seen.Where((x, i) => i == 0 || x != seen[i - 1]));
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
            await Fails("A part of Skippr is missing. Install it again.", pc => pc.Relay.CanStart = false);
            await Fails("The Skippr server didn't answer. Your game keeps its normal route.", pc => pc.Relay.Answers = false);
            await Fails("bad key", pc => { pc.Relay.Dies = true; pc.Relay.Error = "bad key"; });
            await Fails("You didn't say yes to Windows, so nothing changed. Try again.", pc => { pc.Tunnel.Installed = false; pc.Tunnel.Answer = Installation.Refused; });
            await Fails("Windows couldn't set up Skippr. Restart your PC and try again.", pc => { pc.Tunnel.Installed = false; pc.Tunnel.Answer = Installation.Failed; });
        }

        public static async Task OnlyTurningItOffDuringAMatchAsks()
        {
            FakePc pc = await FakePc.OnRelay();
            Expect.Same(0, pc.User.Questions.Count, "questions so far");
            pc.User.Answer = false;
            await pc.Switch.Press();
            Expect.Same("On: ", pc.Now, "after no");
            pc.User.Answer = true;
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now, "after yes");
            Expect.Same("You're in a match. Turning Skippr off can disconnect you for a moment. Turn it off now?", pc.User.Questions.Last());
            await pc.Switch.Press();
            await pc.Switch.Press();
            Expect.Same(2, pc.User.Questions.Count, "questions while the game is on its normal route");
        }

        public static async Task AnotherTunnelComesFirst()
        {
            var pc = new FakePc();
            pc.Others.Name = "ShadowPing";
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now);
            Expect.Same("ShadowPing", pc.Switch.Other);
            pc.Others.Name = null;
            await pc.Switch.LookForOthers();
            await pc.Switch.Press();
            pc.Others.Name = "ShadowPing";
            await pc.Play(80, 113);
            Expect.Same("Standby: ShadowPing carries your game right now.", pc.Now, "turned on later");
            Expect.Same(0, pc.Tunnel.Relay, "the relay that got the game's traffic");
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
            FakePc pc = await FakePc.OnRelay();
            pc.Tunnel.Stuck = true;
            Expect.True(await pc.Switch.TurnOff(false), "removing it helps");
            Expect.Same(1, pc.Tunnel.Removals, "removals");
            Expect.True(pc.Seen.Contains("Stopping: Say yes to Windows to turn it off."), "it says why Windows asks");
            pc = await FakePc.OnRelay();
            pc.Tunnel.Stuck = pc.Tunnel.StuckForGood = true;
            Expect.True(!await pc.Switch.TurnOff(false), "it is still on");
            Expect.Same("On: It's still on, because Windows didn't turn it off.", pc.Now);
        }

        const string Riot = "162.249.72.5";

        public static async Task ADeadServerSwitchesItOff()
        {
            FakePc pc = await FakePc.OnRelay();
            pc.Relay.Running = false;
            await pc.Switch.Watch(true, Riot, null);
            Expect.Same("Off: The Skippr server stopped answering. Your normal route is back.", pc.Now);
            Expect.SameList(new[] { "Skippr was turned off: The Skippr server stopped answering. Your normal route is back." }, pc.User.Told);
        }

        public static async Task IfThatFailsItIsNotTriedAgainAndAgain()
        {
            FakePc pc = await FakePc.OnRelay();
            pc.Relay.Running = false;
            pc.Tunnel.Stuck = pc.Tunnel.StuckForGood = true;
            for (int i = 0; i < 3; i++) await pc.Switch.Watch(true, Riot, null);
            Expect.Same("NoReply: The Skippr server stopped answering. Press the button to turn it off.", pc.Now);
            Expect.Same(1, pc.Tunnel.Removals, "permission prompts");
        }

        public static async Task ASilentMatchOnlyBlamesTheRelayIfItCarriesIt()
        {
            FakePc pc = await FakePc.OnRelay();
            Expect.True(pc.Overview.Now.Carries, "it carries the match");
            pc.Clock.Pass(21);
            await pc.Switch.Watch(true, "104.160.141.3", null);
            Expect.Same("On: Your match isn't using Skippr yet.", pc.Now, "another server's match");
            Expect.True(!pc.Overview.Now.Carries, "and the window doesn't say that it does");
            await pc.Switch.Watch(true, Riot, null);
            Expect.Same("Off: Your match got no answer through Skippr. Your normal route is back.", pc.Now, "a match on a server the relay takes");
        }
    }

    /// <summary>While it is turned on, every match gets the faster way. The relay's fastest path takes 40 ms here, so 50 to Riot.</summary>
    public static class FasterWayTests
    {
        public static async Task AMatchStartsOnTheNormalRouteAndChangesIfTheRelayIsFaster()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            await pc.Play(60, 113);
            Expect.Same("Standby: Measuring your normal route for a minute.", pc.Now);
            Expect.Same(0, pc.Tunnel.Relay, "the relay that got the game's traffic so far");
            await pc.Play(12, 113);
            Expect.Same("On: ", pc.Now);
            Expect.Same(77, pc.Tunnel.Relay, "the relay that the tunnel watches");
            Expect.Same(0, pc.User.Questions.Count + pc.User.Told.Count, "nothing pops up over the game");
        }

        public static async Task AFasterNormalRouteStays()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            await pc.Play(300, 52);
            Expect.Same("Standby: Both ways are about as fast: normal takes 52 ms, and Skippr would take 50.", pc.Now, "2 ms aren't worth a change");
            await pc.Play(300, 40);
            Expect.Same("Standby: Your normal route takes 40 ms, and Skippr would take 50.", pc.Now);
            Expect.Same(0, pc.Tunnel.Relay, "the relay that got the game's traffic");
            await pc.Play(12, 160);
            Expect.Same("On: ", pc.Now, "once the normal route gets slow");
        }

        public static async Task TheNormalRouteTakesOverWhenTheRelayGetsSlower()
        {
            FakePc pc = await FakePc.OnRelay();
            await pc.Play(60, 128);
            Expect.Same("On: ", pc.Now, "a little slower");
            await pc.Play(20, 200);
            await pc.Play(2, 60);
            await pc.Play(28, 200);
            Expect.Same("On: ", pc.Now, "a short bad moment");
            await pc.Play(2, 200);
            Expect.Same("Standby: Your ping through Skippr was 200 ms, normally 113. Your normal route took over.", pc.Now);
            Expect.True(!pc.Tunnel.IsUp, "the game is on its normal route");
            await pc.Play(60, 150);
            Expect.Same("Standby: Measuring your normal route for a minute.", pc.Now, "it is measured anew");
            await pc.Play(12, 150);
            Expect.Same("On: ", pc.Now, "the relay is faster again");
        }

        public static async Task NothingRunsOutsideAMatch()
        {
            FakePc pc = await FakePc.OnRelay();
            Expect.True(pc.Overview.Now.Live, "the match runs");
            pc.League.InMatch = false;
            for (int i = 0; i < 3; i++) await pc.Overview.Refresh(true);
            Expect.Same("Standby: ", pc.Now, "it waits for the next match");
            Expect.True(!pc.Overview.Now.Live, "the last reading of a match that is over isn't the ping right now");
            Expect.True(!pc.Relay.Running && !pc.Tunnel.IsUp, "nothing measures or carries anything");
        }

        public static async Task AServerThatIsBackIsUsedAgain()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            pc.Relay.Answers = false;
            await pc.Play(4, 113);
            Expect.Same("Standby: Finding the fastest routes.", pc.Now, "a match that has just begun");
            Expect.True(pc.Overview.Now.Works, "a moment without an answer says nothing yet");
            await pc.Play(86, 113);
            Expect.Same("Standby: The Skippr server doesn't answer, so your game keeps its normal route.", pc.Now);
            Expect.True(!pc.Overview.Now.Works, "then it doesn't work");
            pc.Relay.Stop();
            await pc.Play(2, 113);
            Expect.True(!pc.Overview.Now.Works, "nor while it is started anew");
            pc.Relay.Answers = true;
            await pc.Play(12, 113);
            Expect.Same("On: ", pc.Now);
            Expect.True(pc.Overview.Now.Works, "it works again");
        }

        public static async Task ANewMatchServerIsTakenToo()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            pc.League.Server = "104.160.141.3";
            await pc.Play(72, 113);
            Expect.Same("On: ", pc.Now);
            Expect.SameList(new[] { "162.249.72.5", "104.160.141.3" }, pc.Relay.For, "what the relay takes");
        }

        public static async Task WindowsIsNeverAskedDuringAMatch()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            pc.Tunnel.Works = false;
            await pc.Play(72, 113);
            Expect.Same("Off: Windows couldn't change your route. Try again.", pc.Now);
            Expect.SameList(new[] { "Skippr didn't take over: Windows couldn't change your route. Try again." }, pc.User.Told);
            Expect.Same(0, pc.Tunnel.Installs, "permission prompts during the match");
            pc.Tunnel.Works = true;
            await pc.Switch.Press();
            Expect.Same(1, pc.Tunnel.Installs, "it is repaired when the user turns it on again");
        }
    }

    /// <summary>While the relay carries a match, the normal route can't be measured. So now and then the match goes back to it for a moment.</summary>
    public static class LookBackTests
    {
        // The relay is worth it, and League shows 75 ms through it.
        static async Task<FakePc> OnRelay(double path = 65)
        {
            FakePc pc = await FakePc.OnRelay();
            pc.Relay.Status = new PathStatus { InUse = new List<double?> { path }, All = new List<double?> { path }, Open = 1002, Received = pc.Relay.Status.Received };
            return pc;
        }

        public static async Task ANormalRouteThatRecoveredIsTakenAgain()
        {
            FakePc pc = await OnRelay();
            await pc.Measured(110, 48, 75);
            Expect.Same("On: ", pc.Now, "before the first look");
            await pc.Measured(120, 48, 75);
            Expect.Same("Standby: Your normal route takes 48 ms, and Skippr would take 75.", pc.Now);
            Expect.True(!pc.Tunnel.IsUp, "the game is on its normal route");
        }

        public static async Task ABadEveningCostsTwoShortLooksAMatch()
        {
            FakePc pc = await OnRelay();
            await pc.Measured(40 * 60, 113, 75);
            Expect.Same("On: ", pc.Now);
            Expect.Same(2, pc.Tunnel.Downs, "looks: after 2 minutes, then every 20");
            Expect.True(pc.OnNormal <= 2 * 12, "on the slow route for " + pc.OnNormal + " s");
            Expect.Same(0, pc.User.Questions.Count + pc.User.Told.Count, "nothing pops up over the game");
        }

        public static async Task WithNothingToWinItIsLeftAlone()
        {
            FakePc pc = await OnRelay();
            await pc.Measured(40 * 60, 45, 68);
            Expect.Same(0, pc.Tunnel.Downs, "looks");
        }

        // Takes a match to the moment in which its first look has begun.
        static async Task<FakePc> Looking(double path = 65)
        {
            FakePc pc = await OnRelay(path);
            for (int i = 0; i < 100 && pc.Tunnel.IsUp; i++) await pc.Measured(2, 113, 75);
            Expect.Same("Standby: Looking at your normal route for a few seconds.", pc.Now);
            Expect.True(pc.Relay.Running, "the relay waits");
            return pc;
        }

        public static async Task ATieGivesTheMatchBackToTheRelay()
        {
            FakePc pc = await Looking();
            await pc.Measured(12, 72, 75);
            Expect.Same("On: ", pc.Now, "3 ms aren't worth it");
        }

        public static async Task OneGoodMomentIsNotEnough()
        {
            FakePc pc = await Looking();
            await pc.Measured(12, 48, 75);
            Expect.True(!pc.Tunnel.IsUp, "one good reading isn't enough to stay, but enough to go on looking");
            await pc.Measured(10, 113, 75);
            Expect.Same("On: ", pc.Now);
        }

        public static async Task ARouteThatGetsWorseAgainGivesTheMatchBackSoon()
        {
            FakePc pc = await Looking();
            await pc.Measured(150, 48, 75);
            Expect.True(!pc.Tunnel.IsUp, "it stays");
            await pc.Measured(10, 113, 75);
            Expect.True(!pc.Tunnel.IsUp, "one bad reading can be chance");
            await pc.Measured(12, 113, 75);
            Expect.Same("On: ", pc.Now);
            await pc.Measured(19 * 60, 48, 75);
            Expect.Same("On: ", pc.Now, "the next look comes after twenty minutes");
        }

        public static async Task TheRelayIsThenComparedWithWhatTheLookFound()
        {
            FakePc pc = await Looking();
            await pc.Measured(30, 85, 75);
            Expect.Same("On: ", pc.Now);
            await pc.Measured(50, 85, 105);
            Expect.True(pc.Seen.Contains("Standby: Your ping through Skippr was 105 ms, normally 85. Your normal route took over."), "it was compared with the 113 ms from before the look");
        }

        public static async Task WithoutReadingsItEndsAfterHalfAMinute()
        {
            FakePc pc = await Looking();
            pc.League.Match = null;
            for (int i = 0; i < 14; i++) { pc.Clock.Pass(2); await pc.Overview.Refresh(true); }
            Expect.True(!pc.Tunnel.IsUp, "it waits for a reading");
            pc.Clock.Pass(2);
            await pc.Overview.Refresh(true);
            Expect.Same("On: ", pc.Now);
        }

        public static async Task IfWindowsKeepsTheRelayNothingChanges()
        {
            FakePc pc = await OnRelay();
            pc.Tunnel.Stuck = true;
            await pc.Measured(12 * 60, 113, 75);
            Expect.Same("On: ", pc.Now);
            Expect.Same(1, pc.Tunnel.Downs, "tries");
            Expect.Same(0, pc.Tunnel.Removals, "permission prompts during the match");
        }

        public static async Task ADeadServerDoesNotGetTheMatchBack()
        {
            FakePc pc = await Looking();
            pc.Relay.Answers = false;
            await pc.Measured(120, 113, 75);
            Expect.Same("Standby: The Skippr server doesn't answer, so your game keeps its normal route.", pc.Now);
            pc.Relay.Answers = true;
            await pc.Measured(12, 113, 75);
            Expect.Same("On: ", pc.Now, "once it is back");
        }

        public static async Task TheEndOfTheMatchEndsIt()
        {
            FakePc pc = await Looking();
            pc.League.InMatch = false;
            await pc.Overview.Refresh(true);
            Expect.Same("Standby: ", pc.Now);
            Expect.True(!pc.Relay.Running && !pc.Tunnel.IsUp, "nothing measures or carries anything");
            await pc.Measured(40, 113, 75);
            Expect.Same("Standby: Measuring your normal route for a minute.", pc.Now, "the next match begins as usual");
            await pc.Measured(32, 113, 75);
            Expect.Same("On: ", pc.Now);
            pc.Relay.Status.InUse = new List<double?> { 65 };
            await pc.Measured(180, 113, 75);
            Expect.Same(2, pc.Tunnel.Downs, "the next match has its own first look");
        }

        public static async Task AnEstimateDoesNotUndoWhatTheLookFound()
        {
            FakePc pc = await Looking(50);
            await pc.Measured(5 * 60, 68, 75);
            Expect.Same("Standby: Your normal route takes 68 ms, and Skippr would take 75.", pc.Now, "the path alone promises 60");
            await pc.Measured(90, 84, 75);
            Expect.Same("On: ", pc.Now, "once it takes longer than the relay did");
        }

        public static async Task ALogThatFallsSilentAfterARelapseIsNoProblem()
        {
            FakePc pc = await Looking();
            await pc.Measured(40, 48, 75);
            pc.Relay.Answers = false;
            await pc.Measured(30, 113, 75);
            pc.League.Match = null;
            await pc.Overview.Refresh(true);
            Expect.Same("Standby: The Skippr server doesn't answer, so your game keeps its normal route.", pc.Now);
        }

        public static async Task TurningItOffWhileALookBeginsTurnsItOff()
        {
            FakePc pc = await OnRelay();
            var slow = new TaskCompletionSource<bool>();
            pc.Tunnel.Slow = slow;
            Task match = pc.Measured(200, 113, 75);
            Expect.Soon(() => pc.Tunnel.Downs == 1, 5, "the look is beginning");
            await pc.Switch.Press();
            slow.SetResult(true);
            await match;
            Expect.Same("Off: ", pc.Now);
            Expect.True(!pc.Relay.Running, "nothing measures");
        }

        public static async Task OneBadMomentDoesNotRaiseTheLimit()
        {
            FakePc pc = await Looking();
            await pc.Measured(30, 192, 75);
            Expect.Same("On: ", pc.Now);
            await pc.Measured(50, 192, 140);
            Expect.True(pc.Seen.Contains("Standby: Your ping through Skippr was 140 ms, normally 113. Your normal route took over."), "it was compared with one reading");
        }

        public static async Task ARelayThatCannotComeBackIsReported()
        {
            FakePc pc = await Looking();
            pc.Tunnel.Works = false;
            await pc.Measured(30, 113, 75);
            Expect.Same("Off: Windows couldn't change your route. Try again.", pc.Now);
            Expect.Same(1, pc.User.Told.Count, "messages");
            Expect.Same(0, pc.Tunnel.Installs + pc.Tunnel.Removals, "permission prompts during the match");
        }

        public static async Task TheButtonEndsIt()
        {
            FakePc pc = await Looking();
            await pc.Switch.Press();
            Expect.Same("Off: ", pc.Now);
            Expect.Same(0, pc.User.Questions.Count, "questions while the game is on its normal route");
            await pc.Switch.Press();
            await pc.Measured(40, 113, 75);
            Expect.Same("Standby: Measuring your normal route for a minute.", pc.Now, "after it is turned on again");
        }
    }

    /// <summary>What it takes to say later whether Skippr helps: both ways' ping at every reading, and a look at the normal route.</summary>
    public static class ProofTests
    {
        // A match that Skippr takes over, and in which it has the better ping the whole time.
        static async Task<FakePc> Match(int evenings, DateTime? last = null, DateTime? now = null)
        {
            var pc = new FakePc();
            pc.Preferences.Evenings = evenings;
            pc.Preferences.LastLook = last;
            pc.Clock.Now = now ?? pc.Clock.Now;
            await pc.Switch.Press();
            await pc.Measured(90, 113, 57);
            Expect.Same("On: ", pc.Now, "the relay is faster");
            return pc;
        }

        public static async Task EveryReadingIsNotedWithBothWays()
        {
            FakePc pc = await Match(8);
            await pc.Measured(60, 113, 57);
            Expect.Same(15, pc.Notes.All.Count, "notes, one for each of League's readings");
            Expect.SameList(pc.Notes.All.Select(n => n.Written).Distinct(), pc.Notes.All.Select(n => n.Written), "no reading is noted twice");
            Note first = pc.Notes.All[2], last = pc.Notes.All.Last();
            Expect.Same("Normal 113 40 45", first.Way + " " + first.Reading.Ping + " " + first.First + " " + first.Second, "on the normal route, with what Skippr would take to its server");
            Expect.Same("Skippr 57 40 45", last.Way + " " + last.Reading.Ping + " " + last.First + " " + last.Second);
            Note changed = pc.Notes.All.First(n => n.Way == Way.Skippr);
            Expect.True(changed.Since <= 10 && last.Since > 50, "it says how long the match has taken that way: " + changed.Since + ", " + last.Since);
        }

        public static async Task ThePathsAreTheAverageOfTheTimeBetweenTwoReadings()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            await pc.Measured(20, 50, 50);
            Action<double?[], double?[], bool[]> say = (used, all, google) => pc.Relay.Status = new PathStatus { InUse = used.ToList(), All = all.ToList(), Detours = google, Open = 1002 };
            double?[] direct = Enumerable.Repeat((double?)130, 15).ToArray();
            say(new double?[] { 80, 120 }, direct.Concat(new double?[] { 120, 80, null }).ToArray(), new[] { true, false });
            await pc.Measured(4, 50, 50);
            say(new double?[] { 90, null }, direct.Concat(new double?[] { null, 90, null }).ToArray(), new[] { true, false });
            await pc.Measured(6, 50, 50);
            Note n = pc.Notes.All.Last();
            Expect.Same("86 120 126 86 1", n.First + " " + n.Second + " " + n.Direct + " " + n.Google + " " + n.ThroughGoogle, "two looks at 80 and three at 90");
        }

        public static async Task OnePathAloneIsNoSecondOne()
        {
            var pc = new FakePc();
            pc.Relay.Times = new double?[] { 40 };
            await pc.Switch.Press();
            await pc.Measured(20, 50, 50);
            Expect.Same("40 ", pc.Notes.All.Last().First + " " + pc.Notes.All.Last().Second);
        }

        public static async Task WithoutTheRelayOnlyLeaguesPingIsNoted()
        {
            var pc = new FakePc();
            await pc.Measured(40, 50, 50);
            Expect.True(pc.Notes.All.Count == 4 && pc.Notes.All.All(n => n.Way == Way.Normal && n.First == null), "Skippr is off");
            pc.Others.Name = "ShadowPing";
            await pc.Measured(20, 50, 50);
            Expect.Same(Way.Other, pc.Notes.All.Last().Way);
        }

        public static async Task AFirstLookComesEvenWithNothingToWin()
        {
            FakePc pc = await Match(3);
            await pc.Measured(40 * 60, 113, 57);
            Expect.Same(1, pc.Tunnel.Downs, "looks: only the first one is for the proof");
            Expect.Same(4, pc.Preferences.Evenings, "counted");
            Expect.True(pc.OnNormal <= 90 + 12, "on the slow route for " + pc.OnNormal + " s, and it began with up to 90");
            Note look = pc.Notes.All.SkipWhile(n => n.Way == Way.Normal).First(n => n.Way == Way.Normal);
            Expect.True(look.Since >= 7 && look.Reading.Ping > 100, "nearly all of its ten seconds belong to the normal route: " + look.Since + " s, " + look.Reading.Ping + " ms");
        }

        public static async Task AfterEightEveningsThereAreNoMoreOfThem()
        {
            FakePc pc = await Match(7);
            await pc.Measured(5 * 60, 113, 57);
            Expect.Same(8, pc.Preferences.Evenings);
            pc = await Match(8);
            await pc.Measured(40 * 60, 113, 57);
            Expect.Same(0, pc.Tunnel.Downs, "looks");
        }

        public static async Task ALookWithoutAReadingProvesNothing()
        {
            FakePc pc = await Match(3);
            for (int i = 0; i < 100 && pc.Tunnel.IsUp; i++) await pc.Measured(2, 113, 57);
            pc.League.Match = null;
            for (int i = 0; i < 40 && !pc.Tunnel.IsUp; i++)
            {
                pc.Clock.Pass(2);
                await pc.Overview.Refresh(true);
            }
            Expect.True(pc.Tunnel.IsUp, "the relay has it again");
            Expect.Same(3, pc.Preferences.Evenings);
        }

        public static async Task AnEveningCountsOnce()
        {
            DateTime last = new DateTime(2027, 1, 2, 21, 0, 0, DateTimeKind.Local).ToUniversalTime();
            foreach (double later in new[] { 0.5, 6.5, 7.5, 24 })       // at 21:30 and 3:30 in the same night, at 4:30, and the next evening
            {
                FakePc pc = await Match(3, last, last.AddHours(later));
                await pc.Measured(5 * 60, 113, 57);
                int more = later < 7 ? 0 : 1;
                Expect.Same(more, pc.Tunnel.Downs, "looks " + later + " hours after the last one");
                Expect.Same(3 + more, pc.Preferences.Evenings, "evenings " + later + " hours after the last one");
                Expect.True(more == 0 ? pc.Preferences.LastLook == last : pc.Preferences.LastLook > last.AddHours(later), "when it was: " + pc.Preferences.LastLook);
            }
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

        public static async Task ItRemembersWhichReadingsCameThroughSkippr()
        {
            FakePc pc = new FakePc();
            await pc.Measured(40, 113, 75);
            Expect.Same("n,n,n,n", Carried(pc), "without Skippr");
            await pc.Switch.Press();
            await pc.Measured(80, 113, 75);
            Expect.Same("n,n,n,n,n,n,n,n,y,y,y,y", Carried(pc));
            pc.League.InMatch = false;
            pc.Clock.Pass(300);
            await pc.Overview.Refresh(true);
            Expect.Same("n,n,n,n,n,n,n,n,y,y,y,y", Carried(pc), "after the match");
            pc.League.Match = Some.Match(pc.Clock.Now, 3, n => 50);
            await pc.Overview.Refresh(true);
            Expect.Same("-,-,n", Carried(pc), "a new match that the app joined late");
        }

        static string Carried(FakePc pc) { return string.Join(",", pc.Overview.Now.Carried.Select(c => c == null ? "-" : c.Value ? "y" : "n")); }

        public static async Task ItLearnsTheRunningMatchsServer()
        {
            var pc = new FakePc();
            pc.League.Server = "104.160.141.3";
            await pc.Overview.Refresh(true);
            Expect.Same(1, pc.Servers.All.Length, "servers before the match");
            pc.League.InMatch = true;
            await pc.Overview.Refresh(true);
            Expect.SameList(new[] { "162.249.72.5", "104.160.141.3" }, pc.Servers.All, "servers during it");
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
            await pc.Play(72, 120);
            await pc.Play(120, 50);
            Expect.Same("On: ", pc.Now);
            Expect.Same(120.0, pc.Overview.Now.Normal, "the relay's ping doesn't count");
        }

        public static async Task ItSaysWhenLeagueOpens()
        {
            var pc = new FakePc();
            await pc.Overview.Refresh(true);
            pc.League.IsOpen = true;
            for (int i = 0; i < 2; i++) await pc.Overview.Refresh(true);
            Expect.SameList(new[] { "League of Legends is open: Turn Skippr on before champion select." }, pc.User.Told);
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
            Expect.Same("Good | 2 ms | 0 % | Good", Test(new FakeProbe(), 0));
            Expect.Same("Bad | – | – | No router found", Test(new FakeProbe { Address = null }, 0));
            Expect.Same("Bad | 12 ms | 0 % | Your Wi-Fi or router is slow", Test(new FakeProbe { Times = Enumerable.Repeat(12.0, 10).ToArray() }, 0));
            Expect.Same("Good | 12 ms | 0 % | Good", Test(new FakeProbe { Times = Enumerable.Repeat(12.0, 10).ToArray() }, 1));
            Expect.Same("Good | 1 ms | 10 % | Good", Test(new FakeProbe { Times = new double[9] }, 1), "one ping can always get lost");
            Expect.Same("Bad | 1 ms | 20 % | Packets get lost there", Test(new FakeProbe { Times = new double[8] }, 1));
            Expect.Same("Fair | – | 100 % | It doesn't answer pings", Test(new FakeProbe { Times = new double[0] }, 1));
            Expect.Same("Fair | – | – | It doesn't answer pings", Test(new FakeProbe { Next = null }, 1));
        }

        static FakeProbe Links(int fast, int slow, int dead)
        {
            return new FakeProbe { Links = new Queue<double?>(Enumerable.Repeat<double?>(40, fast).Concat(Enumerable.Repeat<double?>(130, slow)).Concat(Enumerable.Repeat<double?>(null, dead))) };
        }

        public static void TheLinksAbroad()
        {
            Expect.Same("Good | 40 to 130 ms | 0 % | Good", Test(Links(12, 4, 0), 2));
            Expect.Same("Fair | 40 to 130 ms | 25 % | Only 4 of 16 are fast", Test(Links(4, 8, 4), 2));
            Expect.Same("Bad | 130 to 130 ms | 0 % | Only 0 of 16 are fast", Test(Links(0, 16, 0), 2));
            Expect.Same("Bad | – | 100 % | Nothing abroad answers", Test(Links(0, 0, 16), 2));
        }

        public static async Task TheRelay()
        {
            Expect.Same("None | – | – | No server yet", Test(new FakeProbe(), 3, new FakePc(Some.Access(""))));
            var pc = new FakePc();
            Expect.Same("None | – | – | Turn Skippr on to test it", Test(new FakeProbe(), 3, pc));
            await pc.Switch.Press();
            Expect.Same("Good | 40 ms | – | Good", Test(new FakeProbe(), 3, pc));
            pc.Relay.Status = Some.Paths(null, 90);
            Expect.Same("Good | 90 ms | – | Good", Test(new FakeProbe(), 3, pc));
            pc.Relay.Status = Some.Paths(null, 91);
            Expect.Same("Fair | 91 ms | – | Slow", Test(new FakeProbe(), 3, pc));
            pc.Relay.Status = Some.Paths(null, null);
            Expect.Same("Bad | – | 100 % | It doesn't answer", Test(new FakeProbe(), 3, pc));
            pc.Relay.Stop();
            Expect.Same("None | – | – | It is tested during a match", Test(new FakeProbe(), 3, pc));
        }
    }
}
