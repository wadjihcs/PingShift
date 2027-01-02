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
        bool broken;            // the tunnel is installed, but didn't start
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

        /// <summary>The match servers whose traffic the relay takes, as of the last time it was started.</summary>
        public string[] Taken { get; private set; }

        /// <summary>Starts the relay, which then measures its paths. The game keeps its normal route. Returns whether it started.</summary>
        public bool Measure()
        {
            Taken = servers.All;
            return relay.Start(Access.Server.EndPoint, Taken);
        }

        /// <summary>
        /// Finds out whether everything is there, and sets up what isn't, so that nothing has to be asked during a match. Returns what
        /// went wrong, or null. After a problem it has to be closed.
        /// </summary>
        public async Task<string> Prepare()
        {
            Progress("Finding the fastest routes.");
            if (!Measure()) return "A part of " + Product.Name + " is missing. Install it again.";
            if (!await Until(() => relay.Answering || !relay.Running, 8) || !relay.Answering)
                return relay.Error ?? "The Skippr server didn't answer. Your game keeps its normal route.";
            if (tunnel.Installed && !broken) return null;
            Progress("First time only: say yes to Windows.");
            Installation result = await tunnel.Install();
            if (result == Installation.Refused) return "You didn't say yes to Windows, so nothing changed. Try again.";
            if (result == Installation.Failed) return "Windows couldn't set up Skippr. Restart your PC and try again.";
            broken = false;
            return null;
        }

        /// <summary>Gives the game to a relay that is running. Returns what went wrong, or null. After a problem it has to be closed.</summary>
        public async Task<string> Carry()
        {
            Progress("Changing over to Skippr.");
            broken = !await tunnel.On(relay.Id, Taken);
            if (broken) return "Windows couldn't change your route. Try again.";
            return await Until(() => relay.Answering && relay.Status.Open > 0, 8) ? null : relay.Error ?? "Skippr couldn't take over your game, so it was turned off again.";
        }

        /// <summary>Gives the game back to its normal route, while the relay goes on measuring. Returns false if that didn't work.</summary>
        public Task<bool> Release() { return tunnel.Off(); }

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
