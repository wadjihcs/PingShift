using System.Collections.Generic;
using System.Linq;

namespace Skippr.Domain
{
    /// <summary>The match servers whose traffic the relay takes.</summary>
    public class MatchServers
    {
        /// <summary>Riot's match server for western Europe. All logged matches used it, so it is the guess until a match says better.</summary>
        public const string Usual = "162.249.72.5";
        /// <summary>The most match servers the relay takes at once.</summary>
        public const int Most = 9;

        readonly Networks riot;
        readonly List<string> learned = new List<string>();     // others seen while the app runs, the newest last

        public MatchServers(Networks riot) { this.riot = riot; }

        public string[] All { get { return new[] { Usual }.Concat(learned).ToArray(); } }

        /// <summary>
        /// Remembers the running match's server, if it is another one of Riot's. It counts from the next time the relay starts, which
        /// is in the same match: each one begins on its normal route, and the relay starts anew for a server it doesn't take yet.
        /// </summary>
        public void Learn(string address)
        {
            if (All.Contains(address) || !riot.Contain(address)) return;
            if (learned.Count == Most - 1) learned.RemoveAt(0);
            learned.Add(address);
        }
    }
}
