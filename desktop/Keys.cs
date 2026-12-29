// The key this PC shares with its server. The app makes it itself, so nobody has to handle key files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;

namespace PingShift
{
    /// <summary>Makes the key once, writes the file pathrelay needs from it, and knows which match servers use the relay.</summary>
    public class Keys
    {
        /// <summary>Riot's match server for western Europe. All logged matches used it, so it is the guess until a match says better.</summary>
        public const string Usual = "162.249.72.5";
        /// <summary>The most match servers the relay takes at once.</summary>
        public const int MaxServers = 9;

        readonly string file, folder;
        readonly List<string> learned = new List<string>();     // other match servers seen while the app runs, the newest last
        string key;                                             // 64 hexadecimal digits, or null

        /// <summary>
        /// Which of the server's places this PC has: 0 for the PC that made the server's setup text, 1 to 7 for the others, whose
        /// key files the server made.
        /// </summary>
        public int Number { get; private set; }

        public string Relay { get; private set; }

        public Keys(string folder)
        {
            this.folder = folder;
            file = Path.Combine(folder, "keys.txt");
            Relay = Path.Combine(folder, "relay.key");
        }

        /// <summary>
        /// Reads the key, or makes it the first time. An existing key is never replaced, because the server knows it.
        /// Returns what went wrong, or null.
        /// </summary>
        public string Prepare()
        {
            key = null;
            try
            {
                Directory.CreateDirectory(folder);
                if (!File.Exists(file))
                {
                    var made = new byte[32];
                    using (var r = new RNGCryptoServiceProvider()) r.GetBytes(made);
                    File.WriteAllLines(file + ".new", new[] { "shared=" + Convert.ToBase64String(made) });
                    File.Move(file + ".new", file);         // so a crash can't leave half a file
                }
                // Files from the time with WireGuard also hold its keys, which nothing uses any more.
                string[] lines = File.ReadAllLines(file);
                string place = Value(lines, "number");      // files from before there were several places have no number
                Number = place.Length == 1 && place[0] >= '0' && place[0] <= '7' ? place[0] - '0' : 0;
                byte[] shared = Bytes(Value(lines, "shared"));
                if (shared == null || (place != "" && place != Number.ToString())) return "The app's key file is damaged: " + file;
                string hex = string.Concat(shared.Select(x => x.ToString("x2")));
                File.WriteAllText(Relay, hex);
                File.Delete(Path.Combine(folder, "league.conf"));       // WireGuard's file, made by older versions of the app
                key = hex;
                return null;
            }
            catch (IOException e) { return "The app couldn't save its keys: " + e.Message; }
            catch (UnauthorizedAccessException e) { return "The app couldn't save its keys: " + e.Message; }
        }

        public bool Ready { get { return key != null; } }

        /// <summary>The match servers whose traffic the relay takes.</summary>
        public string[] Servers { get { return new[] { Usual }.Concat(learned).ToArray(); } }

        /// <summary>
        /// Remembers the running match's server, if it is another one of Riot's. It counts the next time the relay is turned on,
        /// because moving a running match to another route cuts it off for a moment.
        /// </summary>
        public void Learn(string address)
        {
            if (Servers.Contains(address) || !Claims.IsRiot(address)) return;
            if (learned.Count == MaxServers - 1) learned.RemoveAt(0);
            learned.Add(address);
        }

        /// <summary>
        /// The text that sets up a new server by itself. It holds this PC's key and pathrelay's source, and is pasted into the box
        /// for start-up scripts when the server is created. Without the key it updates a server that is already set up.
        /// </summary>
        public string ServerSetup(bool withKey)
        {
            string script;
            using (var r = new StreamReader(Resource("server-setup.sh"))) script = r.ReadToEnd();
            string source;
            using (var m = new MemoryStream()) { using (Stream s = Resource("pathrelay.tgz")) s.CopyTo(m); source = Convert.ToBase64String(m.ToArray(), Base64FormattingOptions.InsertLineBreaks); }
            return script.Replace("@KEY@", withKey ? key : "").Replace("@SOURCE@", source).Replace("\r\n", "\n");
        }

        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        static string Value(string[] lines, string name) { return (lines.FirstOrDefault(l => l.StartsWith(name + "=")) ?? name + "=").Substring(name.Length + 1).Trim(); }

        /// <summary>32 bytes written in base64, or null if they are anything else.</summary>
        static byte[] Bytes(string base64)
        {
            try { byte[] b = Convert.FromBase64String(base64); return b.Length == 32 ? b : null; }
            catch (FormatException) { return null; }
        }
    }
}
