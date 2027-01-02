using System;
using System.Linq;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>
    /// The power button. While it is turned on, every match gets the faster way: it begins on the normal route, and changes to the relay
    /// if that is faster. The relay is switched off when it stops working.
    /// </summary>
    public class RelaySwitch
    {
        const string NormalAgain = ". Your normal route is back.";
        readonly RelayConnection connection;
        readonly NormalRoute normal;
        readonly Proof proof;
        readonly ILeague league;
        readonly IOtherTunnels others;
        readonly IPrompt prompt;
        readonly INotifier notifier;
        readonly IClock clock;
        readonly RelayHealth health = new RelayHealth();
        readonly SpeedCheck speed = new SpeedCheck();
        readonly LookBack look = new LookBack();
        // Right after the start, and when it is started anew, a few seconds without an answer are normal.
        static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
        DateTime answered;      // when the server last answered, or when nothing was asked of it
        bool asking;            // a question to the user is open
        bool cancelled;         // the button was pressed again before it was on

        public RelayState State { get; private set; }
        /// <summary>What there is to say about the state, or null if there is nothing special.</summary>
        public string Message { get; private set; }
        /// <summary>Another program that carries League's traffic, or null.</summary>
        public string Other { get; private set; }
        /// <summary>The way the match takes, or would take.</summary>
        public Way Way { get { return State.Carries() && !Silent ? Way.Skippr : Other != null ? Way.Other : Way.Normal; } }
        /// <summary>Whether the user has it turned on. That doesn't change while the match changes its way, but State does.</summary>
        public bool TurnedOn { get; private set; }
        /// <summary>A match runs, but its traffic doesn't come through the relay.</summary>
        public bool Silent { get { return State == RelayState.On && health.Silent; } }
        /// <summary>It is ready for the match, but the relay's server hasn't answered for a while.</summary>
        public bool NoAnswer { get { return State == RelayState.Standby && clock.Now - answered > Patience; } }
        public event Action Changed = delegate { };

        public RelaySwitch(RelayConnection connection, NormalRoute normal, Proof proof, ILeague league, IOtherTunnels others, IPrompt prompt, INotifier notifier, IClock clock)
        {
            this.connection = connection;
            this.normal = normal;
            this.proof = proof;
            this.league = league;
            this.others = others;
            this.prompt = prompt;
            this.notifier = notifier;
            this.clock = clock;
            connection.Progress += text => Set(State, text);
            Other = others.Find();
        }

        bool Ready { get { return connection.Access.Ready; } }

        public async Task LookForOthers() { Other = await Task.Run(() => others.Find()); }

        public async Task Press()
        {
            if (State.IsTurnedOn()) await TurnOff(true);
            else if (State == RelayState.Off && Ready) await TurnOn(false);
            else if (State == RelayState.Starting && !TurnedOn) Cancel();
        }

        // Without the relay, what TurnOn waits for ends by itself.
        void Cancel()
        {
            cancelled = true;
            Set(RelayState.Stopping, null);
            connection.Relay.Stop();
        }

        /// <summary>
        /// Picks up a relay that was left on by an app that was killed. A match may run through it, so it isn't switched off.
        /// </summary>
        public async Task Resume()
        {
            if (!connection.IsUp) return;
            if (Ready) await TurnOn(true); else await connection.Close();
        }

        async Task TurnOn(bool carrying)
        {
            await LookForOthers();
            if (Other != null || State != RelayState.Off) { Changed(); return; }
            State = RelayState.Starting;
            cancelled = false;
            look.Reset();
            string problem = await connection.Prepare();
            if (cancelled) await GiveUp(null);
            else if (problem != null) await GiveUp(problem);
            else if (carrying) await Carry(normal.Average);
            else Set(RelayState.Standby, null);
        }

        /// <summary>Gives the game to the relay. Returns false if that didn't work.</summary>
        async Task<bool> Carry(double beaten)
        {
            Set(RelayState.Starting, null);
            string problem = await connection.Carry();
            if (problem != null) { await GiveUp(problem); return false; }
            health.Start(connection.Relay.Status.Received, clock.Now);
            speed.Start(beaten, clock.Now);
            look.Carried(clock.Now);
            Set(RelayState.On, null);
            return true;
        }

        // Leaving something on that does not work would cut League off.
        async Task GiveUp(string problem)
        {
            if (await connection.Close()) Set(RelayState.Off, problem);
            else Set(RelayState.NoReply, "It's on but doesn't work. Turn it off to play normally.");
        }

        /// <summary>Returns false if it is still on.</summary>
        public async Task<bool> TurnOff(bool ask)
        {
            if (ask && State.Carries() && !Allowed()) return false;
            RelayState before = State;
            TurnedOn = false;
            Set(RelayState.Stopping, null);
            bool off = await connection.Close();
            if (off) Set(RelayState.Off, null); else Set(before, "It's still on, because Windows didn't turn it off.");
            return off;
        }

        /// <summary>Ends the relay at once, because the app ends. The tunnel notices that and closes by itself.</summary>
        public void Abandon() { connection.Relay.Stop(); }

        bool Allowed()
        {
            if (!league.InMatch) return true;
            asking = true;
            try { return prompt.Ask("You're in a match. Turning Skippr off can disconnect you for a moment. Turn it off now?", "Turn off", "Keep it on"); }
            finally { asking = false; }
        }

        /// <summary>
        /// Keeps the match on the faster way while the relay is turned on. "match" is the server of the running match and "readings" what
        /// League measured in it, or null.
        /// </summary>
        public async Task Watch(bool playing, string match, MatchReadings readings)
        {
            if (State != RelayState.Standby || !playing || connection.Relay.Answering) answered = clock.Now;
            if (State == RelayState.Standby && look.IsOn && playing && Other == null && connection.Relay.Running) await EndLook(readings);
            else if (State == RelayState.Standby) await Compare(playing, match, readings);
            // Otherwise it is being switched already, or needs the user.
            else if (State == RelayState.On && !playing) await Rest(null);
            else if (State == RelayState.On) await Check(match, readings);
        }

        /// <summary>The match is on the normal route. Measures the relay next to it, and changes over when that is faster.</summary>
        async Task Compare(bool playing, string match, MatchReadings readings)
        {
            IRelay relay = connection.Relay;
            if (!playing || Other != null)
            {
                look.Reset();
                speed.Forget();
                // Measuring uses up the detour's free traffic, so it ends with the match.
                if (relay.Running) relay.Stop();
                Set(RelayState.Standby, Other == null ? null : Other + " carries your game right now.");
                return;
            }
            if (!relay.Running || (match != null && !connection.Taken.Contains(match))) { connection.Measure(); return; }
            double? path = relay.Answering ? relay.Status.Fastest : null, beaten = normal.Now;
            bool worth = speed.Worth(path, beaten, clock.Now);
            // After a look that went well, waiting for a whole minute again would be too slow.
            if (look.IsWorseAgain(readings) && speed.IsFaster(path, readings.Last.Ping))
            {
                worth = true;
                beaten = readings.Last.Ping;
            }
            if (worth && match != null) { await ChangeOver(beaten.Value); return; }
            Set(RelayState.Standby, path == null && !NoAnswer ? "Finding the fastest routes." : path == null ? "The Skippr server doesn't answer, so your game keeps its normal route."
                : beaten == null ? "Measuring your normal route for a minute." : speed.Compare(path.Value, beaten.Value));
        }

        async Task ChangeOver(double beaten) { if (!await Carry(beaten)) notifier.Tell("Skippr didn't take over", Message); }

        /// <summary>Lets the match take its normal route for a moment, to see whether that has recovered.</summary>
        async Task BeginLook(MatchReadings readings)
        {
            speed.Learn(connection.Relay.Status.Fastest, readings.Average(6));
            look.Begin(readings, clock.Now);
            bool released = await connection.Release();
            if (State != RelayState.On) return;         // the user turned it off meanwhile
            if (released) Set(RelayState.Standby, "Looking at your normal route for a few seconds.");
            else look.Carried(clock.Now);
        }

        /// <summary>The match is on its normal route for a look. It stays there if that is the better one again.</summary>
        async Task EndLook(MatchReadings readings)
        {
            bool? better = look.Judge(readings, clock.Now);
            if (better != null && look.IsFirst && readings != null) proof.Looked(clock.Now);
            if (better != false) return;
            if (!connection.Relay.Answering) { look.Reset(); return; }
            // One reading can be a bad moment, so it doesn't raise what the relay has to beat.
            double before = speed.Normal, found = readings == null ? before : readings.Last.Ping;
            await ChangeOver(before > 0 ? Math.Min(before, found) : found);
        }

        /// <summary>Gives the game back to the normal route, and stays ready.</summary>
        async Task Rest(string why)
        {
            Set(RelayState.Stopping, null);
            if (await connection.Close()) Set(RelayState.Standby, why);
            else Set(RelayState.NoReply, "Windows didn't turn Skippr off. Press the button to try again.");
        }

        /// <summary>
        /// The match goes through the relay. If its server is gone or the match gets no answer through it, it would keep the match from
        /// working, so it is switched off rather than only reported. If it is slower than the normal route, that one takes over.
        /// </summary>
        async Task Check(string match, MatchReadings readings)
        {
            IRelay relay = connection.Relay;
            PathStatus status = relay.Status;
            bool taken = connection.Taken.Contains(match);
            string slow = speed.Look(status == null ? null : status.Fastest, taken && readings != null ? readings.Last.Ping : (double?)null, clock.Now);
            string problem = health.Look(relay.Running, relay.Answering, status == null ? (long?)null : status.Received, true, taken, clock.Now);
            Set(RelayState.On, health.Silent ? "Your match isn't using Skippr yet." : null);
            if (problem == null && slow != null) await Rest(slow + ". Your normal route took over.");
            else if (problem == null && taken && !asking && readings != null && look.IsDue(readings, clock.Now, proof.NeedsLook(clock.Now))) await BeginLook(readings);
            if (problem == null) return;
            if (await TurnOff(false))
            {
                Set(RelayState.Off, problem + NormalAgain);
                notifier.Tell("Skippr was turned off", problem + NormalAgain);
            }
            // Windows refused. Trying again every few seconds would put a permission prompt over the game each time.
            else Set(RelayState.NoReply, problem + ". Press the button to turn it off.");
        }

        void Set(RelayState state, string message)
        {
            if (state == State && message == Message) return;
            if (state != State) answered = clock.Now;
            State = state;
            if (!state.IsWaiting()) TurnedOn = state.IsTurnedOn();
            Message = message;
            Changed();
        }
    }
}
