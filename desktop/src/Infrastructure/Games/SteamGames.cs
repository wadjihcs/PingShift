using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using PingShift.Domain;
using PingShift.Infrastructure.Files;

namespace PingShift.Infrastructure.Games
{
    /// <summary>The games in Steam's folders, and well-known online games that Steam has a picture of.</summary>
    public class SteamGames : IGameSource
    {
        const string Helpers = "228980";                    // Steam's own helper files, not a game
        // Steam's number and name of well-known online games.
        static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        {
            { "730", "Counter-Strike 2" }, { "570", "Dota 2" }, { "1422450", "Deadlock" }, { "2767030", "Marvel Rivals" },
            { "2073850", "The Finals" }, { "1172470", "Apex Legends" }, { "578080", "PUBG" }, { "359550", "Rainbow Six Siege" },
            { "252490", "Rust" }, { "1938090", "Call of Duty" }, { "2357570", "Overwatch 2" }, { "1364780", "Street Fighter 6" },
            { "230410", "Warframe" }, { "3564740", "Where Winds Meet" }, { "1085660", "Destiny 2" }
        };

        // While Steam updates, its files can be locked. The next visit works.
        public IEnumerable<Game> Games() { return SafeFiles.Try(() => Read(), new List<Game>()); }

        static List<Game> Read()
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null || !Directory.Exists(steam)) return new List<Game>();
            Dictionary<string, string> installed = Installed(steam);
            return installed.Keys.Union(Known.Keys)
                .Select(id => new Game { Name = Known.ContainsKey(id) ? Known[id] : installed[id], Installed = installed.ContainsKey(id), Art = Banner(Path.Combine(steam, "appcache", "librarycache", id)) })
                .Where(g => g.Installed || g.Art != null).ToList();
        }

        static Dictionary<string, string> Installed(string steam)
        {
            var found = new Dictionary<string, string>();
            string libraries = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            var folders = new List<string> { steam };
            if (File.Exists(libraries))
                folders.AddRange(Regex.Matches(File.ReadAllText(libraries), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            foreach (string apps in folders.Select(f => Path.Combine(f, "steamapps")).Where(Directory.Exists))
                foreach (string file in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string text = File.ReadAllText(file);
                    found[Value(text, "appid")] = Value(text, "name");
                }
            found.Remove(Helpers);
            return found;
        }

        // The biggest wide picture of a game, or null.
        static string Banner(string folder)
        {
            return !Directory.Exists(folder) ? null
                : Directory.GetFiles(folder, "*header*.jpg", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
        }

        static string Value(string text, string name) { return Regex.Match(text, "\"" + name + "\"\\s+\"([^\"]*)\"").Groups[1].Value; }
    }
}
