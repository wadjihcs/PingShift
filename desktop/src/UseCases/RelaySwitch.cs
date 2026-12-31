using System;
using System.Linq;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>The power button: turns the relay on and off, and off by itself when it stops working or makes the game slower.</summary>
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
            if (State.Carries()) await TurnOff(true);
            else if (State == RelayState.Off && Ready) await TurnOn(true);
        }

        /// <summary>
        /// Picks up a relay that was left on by an app that was killed. A match may run through it, so it isn't switched off.
        /// </summary>
        public async Task Resume()
        {
            if (!connection.IsUp) return;
            if (Ready) await TurnOn(false); else await connection.Close();
        }

        async Task TurnOn(bool ask)
        {
            await LookForOthers();
            if (Other != null || State != RelayState.Off) { Changed(); return; }
            if (ask && !Allowed("on")) return;
            State = RelayState.Starting;
            string problem = await connection.Open(normal.Lately);
            if (problem == null)
            {
                health.Start(connection.Relay.Status.Received, clock.Now);
                speed.Start(normal.Lately, clock.Now);
                Set(RelayState.On, null);
            }
            // Leaving something on that does not work would cut League off.
            else if (await connection.Close()) Set(RelayState.Off, problem);
            else Set(RelayState.NoReply, "It's on but doesn't work. Turn it off to play normally.");
        }

        /// <summary>Returns false if it is still on.</summary>
        public async Task<bool> TurnOff(bool ask)
        {
            if (ask && !Allowed("off")) return false;
            RelayState before = State;
            Set(RelayState.Stopping, null);
            bool off = await connection.Close();
            if (off) Set(RelayState.Off, null); else Set(before, "It's still on, because Windows didn't switch it off.");
            return off;
        }

        /// <summary>Ends the relay at once, because the app ends. The tunnel notices that and closes by itself.</summary>
        public void Abandon() { connection.Relay.Stop(); }

        bool Allowed(string way)
        {
            return !league.InMatch || prompt.Ask("You're in a match. Turning the relay " + way + " can disconnect you for a moment. Turn it " + way + " now?");
        }

        /// <summary>
        /// Watches the relay while it is on. If its server is gone or the match gets no answer through it, it would keep the match
        /// from working, and if it is far slower than the normal route it does harm. So it is switched off rather than only reported.
        /// "match" is the server of the running match and "ping" its latest ping, or null.
        /// </summary>
        public async Task Watch(bool playing, string match, double? ping)
        {
            if (State != RelayState.On) return;             // a switch-off is already running, or needs the user
            IRelay relay = connection.Relay;
            PathStatus status = relay.Status;
            bool taken = connection.Taken.Contains(match);
            string slow = speed.Look(status == null ? null : status.Fastest, taken ? ping : null, clock.Now);
            string problem = health.Look(relay.Running, relay.Answering, status == null ? (long?)null : status.Received, playing, taken, clock.Now) ?? slow;
            Set(RelayState.On, health.Silent ? "It's on, but nothing is reaching your match yet." : null);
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
