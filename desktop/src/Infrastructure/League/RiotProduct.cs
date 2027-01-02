using System;
using System.IO;
using System.Text.RegularExpressions;
using Skippr.Infrastructure.Files;

namespace Skippr.Infrastructure.League
{
    /// <summary>What Riot's client notes on this PC about one of its games. It is only ever read.</summary>
    public class RiotProduct
    {
        public const string League = "league_of_legends.live";
        readonly string file;       // without its ending

        /// <summary>metadata: where the client keeps these notes, or null for its usual place.</summary>
        public RiotProduct(string name, string metadata = null)
        {
            file = Path.Combine(metadata ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata"), name, name);
        }

        /// <summary>The folder it is installed in, whichever that is, or null if it isn't there.</summary>
        public string Folder
        {
            get
            {
                string settings = file + ".product_settings.yaml", text = SafeFiles.Try(() => File.Exists(settings) ? File.ReadAllText(settings) : "", "");
                string folder = Regex.Match(text, "product_install_full_path:\\s*\"([^\"]+)\"").Groups[1].Value;
                return Directory.Exists(folder) ? Path.GetFullPath(folder) : null;
            }
        }

        /// <summary>The file with its icon, or null.</summary>
        public string Icon { get { return File.Exists(file + ".ico") ? file + ".ico" : null; } }
    }
}
