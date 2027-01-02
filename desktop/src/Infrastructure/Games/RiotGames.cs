using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.Infrastructure.League;

namespace Skippr.Infrastructure.Games
{
    /// <summary>League of Legends, which is always listed, and Riot's other games if they are installed.</summary>
    public class RiotGames : IGameSource
    {
        public IEnumerable<Game> Games()
        {
            var all = new[] { Read(RiotProduct.League, "League of Legends", true), Read("teamfighttactics.live", "Teamfight Tactics", false), Read("valorant.live", "Valorant", false) };
            return all.Where(g => g != null);
        }

        static Game Read(string product, string name, bool supported)
        {
            var found = new RiotProduct(product);
            bool installed = found.Folder != null;
            return installed || supported ? new Game { Name = name, Installed = installed, Supported = supported, Icon = true, Art = found.Icon } : null;
        }
    }
}
