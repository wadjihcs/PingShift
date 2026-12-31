using System;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>Everything that has to be up for the relay to work, in the right order: first the relay, then the way to it.</summary>
    public class RelayConnection
    {
        static readonly TimeSpan Look = TimeSpan.FromMilliseconds(200);
        readonly IRelay relay;
        readonly ITunnel tunnel;
        readonly IClock clock;
        readonly MatchServers servers;
        public readonly Access Access;

        /// <summary>Says what is going on while something takes a moment.</summary>
        public event Action<string> Progress = delegate { };

        public RelayConnection(IRelay relay, ITunnel tunnel, IClock clock, MatchServers servers, Access access)
        {
            this.relay = relay;
            this.tunnel = tunnel;
            this.clock = clock;
            this.servers = servers;
            Access = access;
            Taken = new string[0];
        }

        public IRelay Relay { get { return relay; } }
        public bool IsUp { get { return tunnel.IsUp; } }
        public bool Installed { get { return tunnel.Installed; } }

        /// <summary>The match servers whose traffic the relay takes, as of the last time it was opened.</summary>
        public string[] Taken { get; private set; }

        /// <summary>
        /// Returns what went wrong, or null. After a problem it has to be closed. "normal" is the ping of the normal route: a relay
        /// that is slower than that never gets the game's traffic.
        /// </summary>
        public async Task<string> Open(double normal)
        {
            Progress("Finding the fastest routes.");
            Taken = servers.All;
            if (!relay.Start(Access.Server.EndPoint, Taken)) return "pathrelay.exe is missing. It belongs in the same folder as " + Product.Name + ".";
            if (!await Until(() => relay.Answering || !relay.Running, 8) || !relay.Answering)
                return relay.Error ?? "The server didn't answer. Your game keeps its normal route.";
            // The first answers can be late ones, so it gets a moment.
            string slow = null;
            if (!await Until(() => (slow = SpeedCheck.Before(relay.Status.Fastest, normal)) == null, 3)) return slow;
            string problem = await OpenTunnel();
            if (problem != null) return problem;
            Progress("Almost there.");
            return await Until(() => relay.Answering && relay.Status.Open > 0, 8) ? null : relay.Error ?? "The relay couldn't listen for your game, so it was switched off again.";
        }

        // Installs it the first time.
        async Task<string> OpenTunnel()
        {
            if (tunnel.Installed && await tunnel.On(relay.Id, Taken)) return null;
            Progress("First time only: say yes to Windows.");
            Installation result = await tunnel.Install();
            if (result == Installation.Refused) return "Windows wasn't allowed to do it, so nothing changed.";
            if (result == Installation.Failed) return "Windows couldn't set up the relay. Restart your PC and try again.";
            return relay.Running && await tunnel.On(relay.Id, Taken) ? null : "Windows couldn't start the relay. Try again.";
        }

        /// <summary>
        /// Brings the normal route back and ends the relay. The tunnel also closes by itself when the relay ends. Asks for permission
        /// only if neither works. Returns false if the traffic is still led to the relay.
        /// </summary>
        public async Task<bool> Close()
        {
            bool off = await tunnel.Off();
            relay.Stop();
            if (off || await Until(() => !tunnel.IsUp, 4)) return true;
            Progress("Say yes to Windows to turn it off.");
            await tunnel.Remove();
            return !tunnel.IsUp;
        }

        async Task<bool> Until(Func<bool> done, int seconds)
        {
            for (int i = 0; i < seconds * 5 && !done(); i++) await clock.Wait(Look);
            return done();
        }
    }
}
