using PingShift.Domain;

namespace PingShift.UseCases.Ports
{
    /// <summary>League's own log. It is only ever read.</summary>
    public interface ILeagueLog
    {
        /// <summary>Whether this PC has one.</summary>
        bool Exists { get; }
        /// <summary>The last readings of the newest match, or null if there are none.</summary>
        MatchReadings Read(int count);
        /// <summary>
        /// The match server League talks to right now, or null if its log has none yet. It is there even when nothing comes back from
        /// that server, which is when it is needed most.
        /// </summary>
        string MatchServer();
    }

    public interface ILeague
    {
        /// <summary>Whether League itself is open, in a match or not.</summary>
        bool IsOpen { get; }
        bool InMatch { get; }
    }
}
