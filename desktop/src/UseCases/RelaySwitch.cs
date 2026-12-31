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
        readonly ILeague league;
        readonly IOtherTunnels others;
        readonly IPrompt prompt;
        readonly INotifier notifier;
        readonly IClock clock;
        readonly RelayHealth health = new RelayHealth();
        readonly SpeedCheck speed = new SpeedCheck();

        public RelayState State { get; private set; }
        /// <summary>What there is to say about the state, or null if there is nothing special.</summary>
        public string Message { get; private set; }
        /// <summary>Another program that carries League's traffic, or null.</summary>
        public string Other { get; private set; }
        public event Action Changed = delegate { };

        public RelaySwitch(RelayConnection connection, NormalRoute normal, ILeague league, IOtherTunnels others, IPrompt prompt, INotifier notifier, IClock clock)
        {
            this.connection = connection;
            this.normal = normal;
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
            string problem = await connection.Prepare();
            if (problem != null) await GiveUp(problem);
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
            Set(RelayState.Stopping, null);
            bool off = await connection.Close();
            if (off) Set(RelayState.Off, null); else Set(before, "It's still on, because Windows didn't switch it off.");
            return off;
        }

        /// <summary>Ends the relay at once, because the app ends. The tunnel notices that and closes by itself.</summary>
        public void Abandon() { connection.Relay.Stop(); }

        bool Allowed()
        {
            return !league.InMatch || prompt.Ask("You're in a match. Turning the relay off can disconnect you for a moment. Turn it off now?");
        }

        /// <summary>
        /// Keeps the match on the faster way while the relay is turned on. "match" is the server of the running match and "ping" its
        /// latest ping, or null.
        /// </summary>
        public async Task Watch(bool playing, string match, double? ping)
        {
            if (State == RelayState.Standby) await Compare(playing, match);
            // Otherwise it is being switched already, or needs the user.
            else if (State == RelayState.On && !playing) await Rest(null);
            else if (State == RelayState.On) await Check(match, ping);
        }

        /// <summary>The match is on the normal route. Measures the relay next to it, and changes over when that is faster.</summary>
        async Task Compare(bool playing, string match)
        {
            IRelay relay = connection.Relay;
            if (!playing || Other != null)
            {
                // Measuring uses up the detour's free traffic, so it ends with the match.
                if (relay.Running) relay.Stop();
                Set(RelayState.Standby, Other == null ? null : Other + " carries your game right now.");
                return;
            }
            if (!relay.Running || (match != null && !connection.Taken.Contains(match))) { connection.Measure(); return; }
            double? path = relay.Answering ? relay.Status.Fastest : null, beaten = normal.Now;
            if (speed.Worth(path, beaten, clock.Now) && match != null)
            {
                if (!await Carry(beaten.Value)) notifier.Tell("The relay didn't start", Message);
                return;
            }
            Set(RelayState.Standby, path == null ? "Your server doesn't answer, so your game keeps its normal route."
                : beaten == null ? "Measuring your normal route for a minute." : SpeedCheck.Compare(path.Value, beaten.Value));
        }

        /// <summary>Gives the game back to the normal route, and stays ready.</summary>
        async Task Rest(string why)
        {
            Set(RelayState.Stopping, null);
            if (await connection.Close()) Set(RelayState.Standby, why);
            else Set(RelayState.NoReply, "Windows didn't switch the relay off. Press the button to try again.");
        }

        /// <summary>
        /// The match goes through the relay. If its server is gone or the match gets no answer through it, it would keep the match from
        /// working, so it is switched off rather than only reported. If it is slower than the normal route, that one takes over.
        /// </summary>
        async Task Check(string match, double? ping)
        {
            IRelay relay = connection.Relay;
            PathStatus status = relay.Status;
            bool taken = connection.Taken.Contains(match);
            string slow = speed.Look(status == null ? null : status.Fastest, taken ? ping : null, clock.Now);
            string problem = health.Look(relay.Running, relay.Answering, status == null ? (long?)null : status.Received, true, taken, clock.Now);
            Set(RelayState.On, health.Silent ? "It's on, but nothing is reaching your match yet." : null);
            if (problem == null && slow != null) await Rest(slow + ". Your normal route took over.");
            if (problem == null) return;
            if (await TurnOff(false))
            {
                Set(RelayState.Off, problem + ", so the relay was switched off" + NormalAgain);
                notifier.Tell("The relay was switched off", problem + NormalAgain);
            }
            // Windows refused. Trying again every few seconds would put a permission prompt over the game each time.
            else Set(RelayState.NoReply, problem + ", but Windows didn't switch the relay off. Press the button to try again.");
        }

        void Set(RelayState state, string message)
        {
            if (state == State && message == Message) return;
            State = state;
            Message = message;
            Changed();
        }
    }
}
