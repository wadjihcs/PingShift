// Which online games are on this PC, with their own artwork. Everything is only read: Steam's and Riot's files stay as they are.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PingShift
{
    /// <summary>One game on the Games page.</summary>
    public class Game
    {
        public string Name;
        public bool Installed;
        /// <summary>Whether the relay knows this game's servers. Only League so far.</summary>
        public bool Supported;
        /// <summary>A picture on this PC, or null.</summary>
        public string Art;
        /// <summary>True if the picture is a square icon, false if it is a wide banner.</summary>
        public bool Icon;
    }

    public static class GameList
    {
        // Steam's number and name of well-known online games.
        static readonly Dictionary<string, string> Known = new Dictionary<string, string>
        {
            { "730", "Counter-Strike 2" }, { "570", "Dota 2" }, { "1422450", "Deadlock" }, { "2767030", "Marvel Rivals" },
            { "2073850", "The Finals" }, { "1172470", "Apex Legends" }, { "578080", "PUBG" }, { "359550", "Rainbow Six Siege" },
            { "252490", "Rust" }, { "1938090", "Call of Duty" }, { "2357570", "Overwatch 2" }, { "1364780", "Street Fighter 6" },
            { "230410", "Warframe" }, { "3564740", "Where Winds Meet" }, { "1085660", "Destiny 2" }
        };

        /// <summary>League first, then installed games, then the other well-known ones Steam has a picture of.</summary>
        public static List<Game> Find()
        {
            var games = new List<Game>();
            AddRiot(games, "league_of_legends.live", "League of Legends", true);
            AddRiot(games, "teamfighttactics.live", "Teamfight Tactics", false);
            AddRiot(games, "valorant.live", "Valorant", false);
            try { AddSteam(games); }
            catch (IOException) { }                             // Steam is updating; the next visit works
            catch (UnauthorizedAccessException) { }
            return games.OrderByDescending(g => g.Supported).ThenByDescending(g => g.Installed).ToList();
        }

        static void AddRiot(List<Game> games, string product, string name, bool supported)
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Riot Games", "Metadata", product);
                string settings = Path.Combine(folder, product + ".product_settings.yaml"), icon = Path.Combine(folder, product + ".ico");
                Match path = Regex.Match(File.Exists(settings) ? File.ReadAllText(settings) : "", "product_install_full_path:\\s*\"([^\"]+)\"");
                bool installed = path.Success && Directory.Exists(path.Groups[1].Value);
                if (installed || supported) games.Add(new Game { Name = name, Installed = installed, Supported = supported, Icon = true, Art = File.Exists(icon) ? icon : null });
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void AddSteam(List<Game> games)
        {
            string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null || !Directory.Exists(steam)) return;
            var installed = new Dictionary<string, string>();
            string libraries = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            var folders = new List<string> { steam };
            if (File.Exists(libraries))
                folders.AddRange(Regex.Matches(File.ReadAllText(libraries), "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            foreach (string apps in folders.Select(f => Path.Combine(f, "steamapps")).Where(Directory.Exists))
                foreach (string file in Directory.GetFiles(apps, "appmanifest_*.acf"))
                {
                    string text = File.ReadAllText(file);
                    installed[Value(text, "appid")] = Value(text, "name");
                }
            installed.Remove("228980");                         // Steam's own helper files, not a game
            foreach (string id in installed.Keys.Union(Known.Keys))
            {
                string art = Banner(Path.Combine(steam, "appcache", "librarycache", id));
                if (art == null && !installed.ContainsKey(id)) continue;
                games.Add(new Game { Name = Known.ContainsKey(id) ? Known[id] : installed[id], Installed = installed.ContainsKey(id), Art = art });
            }
        }

        static string Banner(string folder)
        {
            if (!Directory.Exists(folder)) return null;
            return Directory.GetFiles(folder, "*header*.jpg", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
        }

        static string Value(string text, string name) { return Regex.Match(text, "\"" + name + "\"\\s+\"([^\"]*)\"").Groups[1].Value; }
    }
}
