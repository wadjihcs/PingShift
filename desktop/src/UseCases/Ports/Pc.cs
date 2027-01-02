using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Skippr.Domain;

namespace Skippr.UseCases.Ports
{
    /// <summary>What the app remembers. Every change is saved right away.</summary>
    public interface IPreferences
    {
        /// <summary>Closing the window leaves the app in the tray.</summary>
        bool Tray { get; set; }
        /// <summary>Shows a message when League opens.</summary>
        bool Notify { get; set; }
        /// <summary>League's average ping in the last match over the normal route, or 0 if none was seen yet.</summary>
        double Normal { get; set; }
        /// <summary>Whether the start animation was shown in its long version, which is for a new installation.</summary>
        bool Greeted { get; set; }
        /// <summary>On how many evenings there was a look at the normal route, for the proof that Skippr helps.</summary>
        int Evenings { get; set; }
        /// <summary>When the last of them was, in UTC, or null.</summary>
        DateTime? LastLook { get; set; }
    }

    /// <summary>Keeps the notes about each match on this PC. One that can't be kept is no reason to stop.</summary>
    public interface INotes { void Add(Note note); }

    /// <summary>Puts a text where the user can paste it from. It returns false if that didn't work, because another program uses the clipboard.</summary>
    public interface IClipboard { bool Copy(string text); }

    /// <summary>Whether Windows opens the app when it starts.</summary>
    public interface IAutoStart { bool On { get; set; } }

    /// <summary>The online games on this PC.</summary>
    public interface IGameFinder { List<Game> Find(); }

    /// <summary>Small measurements that are safe during a match. All times are in ms.</summary>
    public interface INetworkProbe
    {
        /// <summary>The router's address, or null.</summary>
        string Router();
        /// <summary>The address of the first device after the router, or null if it stays silent.</summary>
        Task<string> Provider();
        /// <summary>Pings an address this often. The list holds the answers only.</summary>
        Task<List<double>> Ping(string address, int count);
        /// <summary>How long a server abroad takes over a new connection, or null if it doesn't answer.</summary>
        Task<double?> Abroad();
    }

    /// <summary>The files that are built into the program.</summary>
    public interface IAssets { Stream Open(string name); }
}
