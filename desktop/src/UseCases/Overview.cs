using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.UseCases
{
    /// <summary>Looks at League and the relay every two seconds, and knows what there is to show.</summary>
    public class Overview
    {
        /// <summary>Five minutes of League's readings.</summary>
        public const int Readings = 30;

        readonly RelayConnection connection;
        readonly RelaySwitch relaySwitch;
        readonly ILeagueLog log;
        readonly ILeague league;
        readonly MatchServers servers;
        readonly NormalRoute normal;
        readonly Proof proof;
        readonly Announcer announcer;
        readonly IClock clock;
        readonly Ways ways = new Ways();
        MatchReadings match;
        bool busy, playing;
        int looks;

        public Overview(RelayConnection connection, RelaySwitch relaySwitch, ILeagueLog log, ILeague league, MatchServers servers, NormalRoute normal, Proof proof, Announcer announcer, IClock clock)
        {
            this.connection = connection;
            this.relaySwitch = relaySwitch;
            this.log = log;
            this.league = league;
            this.servers = servers;
            this.normal = normal;
            this.proof = proof;
            this.announcer = announcer;
            this.clock = clock;
        }

        /// <summary>Returns whether there is something new to show.</summary>
        public async Task<bool> Refresh(bool visible)
        {
            // Out of sight and with the relay off, one look every ten seconds is enough. That leaves the PC to the game.
            if (busy || (!visible && relaySwitch.State == RelayState.Off && looks++ % 5 != 0)) return false;
            busy = true;
            try
            {
                match = await Task.Run(() => log.Read(Readings));
                await relaySwitch.LookForOthers();
                playing = await Task.Run(() => league.InMatch);
                string server = playing ? await Task.Run(() => log.MatchServer()) : null;
                if (server != null) servers.Learn(server);
                normal.Look(match, !relaySwitch.State.Carries() && !relaySwitch.State.IsWaiting() && relaySwitch.Other == null, clock.Now);
                MatchReadings running = match != null && match.IsLive(clock.Now) ? match : null;
                if (running != null)
                {
                    ways.Look(running, relaySwitch.Way == Way.Skippr);
                    proof.Look(running, relaySwitch.Way, connection.Relay.Status, clock.Now);
                }
                announcer.Look(relaySwitch.State, relaySwitch.Other, connection.Access.Ready);
                await relaySwitch.Watch(playing, server, running);
                return true;
            }
            finally { busy = false; }
        }

        public Status Now
        {
            get
            {
                return new Status
                {
                    State = relaySwitch.State, TurnedOn = relaySwitch.TurnedOn, Message = relaySwitch.Message, Silent = relaySwitch.Silent, NoAnswer = relaySwitch.NoAnswer, Other = relaySwitch.Other, Paths = connection.Relay.Status, Access = connection.Access, Installed = connection.Installed,
                    Match = match, Live = playing && match != null && match.IsLive(clock.Now), HasLog = log.Exists, Normal = normal.Average,
                    Carried = match == null ? null : ways.Of(match)
                };
            }
        }
    }
}
