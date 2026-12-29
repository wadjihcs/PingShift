using System.Collections.Generic;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Games
{
    /// <summary>One shop's games. Its files are only read.</summary>
    public interface IGameSource { IEnumerable<Game> Games(); }

    /// <summary>League first, then installed games, then the other well-known ones there is a picture of.</summary>
    public class GameFinder : IGameFinder
    {
        readonly IGameSource[] sources;

        public GameFinder(params IGameSource[] sources) { this.sources = sources; }

        public List<Game> Find() { return sources.SelectMany(s => s.Games()).OrderByDescending(g => g.Supported).ThenByDescending(g => g.Installed).ToList(); }
    }
}
