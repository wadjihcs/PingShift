using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PingShift.Domain;
using PingShift.Infrastructure.Files;

namespace PingShift.Infrastructure.Games
{
    /// <summary>League of Legends, which is always listed, and Riot's other games if they are installed.</summary>
    public class RiotGames : IGameSource
    {
        public IEnumerable<Game> Games()
        {
            var all = new[] { Read("league_of_legends.live", "League of Legends", true), Read("teamfighttactics.live", "Teamfight Tactics", false), Read("valorant.live", "Valorant", false) };
            return all.Where(g => g != null);
        }

        static Game Read(string product, string name, bool supported)
        {
            return SafeFiles.Try(() =>
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games", "Metadata", product);
                string settings = Path.Combine(folder, product + ".product_settings.yaml"), icon = Path.Combine(folder, product + ".ico");
                Match path = Regex.Match(File.Exists(settings) ? File.ReadAllText(settings) : "", "product_install_full_path:\\s*\"([^\"]+)\"");
                bool installed = path.Success && Directory.Exists(path.Groups[1].Value);
                return installed || supported ? new Game { Name = name, Installed = installed, Supported = supported, Icon = true, Art = File.Exists(icon) ? icon : null } : null;
            }, (Game)null);
        }
    }
}
