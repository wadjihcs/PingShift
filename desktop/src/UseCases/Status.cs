using System.Linq;
using Skippr.Domain;

namespace Skippr.UseCases
{
    /// <summary>Everything the window shows, at one moment. It only holds what was measured.</summary>
    public class Status
    {
        public RelayState State;
        /// <summary>Whether the user has Skippr turned on. It stays so while the match changes its way.</summary>
        public bool TurnedOn;
        public string Message;
        /// <summary>The relay's paths, or null while it is off.</summary>
        public PathStatus Paths;
        /// <summary>Another program that is on, or null.</summary>
        public string Other;
        public Access Access;
        /// <summary>Whether the tunnel is installed in Windows.</summary>
        public bool Installed;

        /// <summary>The newest match, or null if none was seen.</summary>
        public MatchReadings Match;
        /// <summary>For each of its readings whether it was made through Skippr, or null where that isn't known.</summary>
        public bool?[] Carried;
        /// <summary>Whether that match runs right now.</summary>
        public bool Live;
        /// <summary>
        /// Whether the newest reading belongs to the way the match takes now. League measures every ten seconds, so right after a change
        /// it still belongs to the old one.
        /// </summary>
        public bool IsCurrent { get { return Live && Carried.Last() != !State.Carries(); } }
        /// <summary>Whether League's log is on this PC.</summary>
        public bool HasLog;
        /// <summary>The usual ping over the normal route, or 0 if it isn't known.</summary>
        public double Normal;

        public bool Ready { get { return Access.Ready; } }
        /// <summary>Another program carries the game, so the relay can't.</summary>
        public bool Blocked { get { return State == RelayState.Off && Other != null; } }
        /// <summary>Whether the game takes another way than the provider's.</summary>
        public bool Helped { get { return State.Carries() || Blocked; } }
        /// <summary>The colour of the running match's ping.</summary>
        public Grade PingGrade { get { return Live ? Grades.Ping(Match.Last.Ping) : Grade.None; } }
    }
}
