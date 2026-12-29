using System;
using System.Threading.Tasks;
using Skippr.Domain;

namespace Skippr.UseCases.Ports
{
    /// <summary>The program that carries the game's packets.</summary>
    public interface IRelay
    {
        bool Running { get; }
        /// <summary>True while fresh news arrives from it and a path in use answers.</summary>
        bool Answering { get; }
        /// <summary>Its process, for the tunnel to watch.</summary>
        int Id { get; }
        /// <summary>The latest news, or null.</summary>
        PathStatus Status { get; }
        /// <summary>The last thing it complained about, or null.</summary>
        string Error { get; }
        /// <summary>Starts it for these match servers. Returns false if that isn't possible at all.</summary>
        bool Start(string server, string[] matchServers);
        void Stop();
    }

    public enum Installation { Done, Refused, Failed }

    /// <summary>Leads the match's traffic to the relay, and back to its normal route.</summary>
    public interface ITunnel
    {
        /// <summary>Whether the match's traffic is led to the relay right now.</summary>
        bool IsUp { get; }
        /// <summary>Whether Windows knows it already, so that switching it asks nothing.</summary>
        bool Installed { get; }
        /// <summary>Leads the traffic of these match servers to a relay process, as long as that runs.</summary>
        Task<bool> On(int relay, string[] matchServers);
        /// <summary>Brings the normal route back. Returns false if that didn't work.</summary>
        Task<bool> Off();
        /// <summary>Puts it into Windows, which asks the user for permission.</summary>
        Task<Installation> Install();
        /// <summary>Takes it out of Windows, which asks the user for permission. Returns false if that didn't work.</summary>
        Task<bool> Remove();
    }

    /// <summary>Other programs that can carry League's traffic. Only one may do that at a time.</summary>
    public interface IOtherTunnels
    {
        /// <summary>The name of the one that is on, or null.</summary>
        string Find();
    }

    public interface IClock
    {
        /// <summary>In UTC.</summary>
        DateTime Now { get; }
        Task Wait(TimeSpan time);
    }
}
