using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Skippr.Infrastructure.Files
{
    /// <summary>
    /// The key this PC shares with its server, in keys.txt. Whoever makes a server gets it without doing anything. Everybody else gets it
    /// from that person. An existing key is never replaced, because the server knows it.
    /// </summary>
    public class KeyFile
    {
        /// <summary>
        /// Which of the server's places this PC has: 0 for the PC that made the server's setup text, 1 to 7 for the others, whose
        /// key files the server made.
        /// </summary>
        public int Number { get; private set; }

        /// <summary>The key as 64 hexadecimal digits, or null if there is a problem.</summary>
        public string Key { get; private set; }

        /// <summary>The file with only the key, which pathrelay reads.</summary>
        public string RelayFile { get; private set; }

        /// <summary>What is wrong with the key, or null.</summary>
        public string Error { get; private set; }

        /// <summary>Whether this PC has none.</summary>
        public bool Missing { get; private set; }

        /// <summary>
        /// make: whether to make a key if there is none. That is for a server that is still to be made. One that exists doesn't know a new
        /// key and would never answer, without anybody seeing why.
        /// </summary>
        public KeyFile(string folder, bool make = false)
        {
            RelayFile = Path.Combine(folder, "relay.key");
            Missing = !make && !Exists(folder);
            if (Missing) { Error = "This PC has no key."; return; }
            Error = SafeFiles.Try(() => Prepare(folder), e => "The app couldn't save its keys: " + e.Message);
            if (Error != null) Key = null;
        }

        string Prepare(string folder)
        {
            string file = In(folder);
            if (!File.Exists(file)) Write(file, "shared=" + Convert.ToBase64String(Fresh()));
            // Files from the time with WireGuard also hold its keys, which nothing uses any more.
            ValueFile saved = ValueFile.Read(file);
            int? place = saved["number"] == "" ? 0 : Place(saved["number"]);        // files from before there were several places have no number
            byte[] shared = Bytes(saved["shared"]);
            Number = place ?? 0;
            if (shared == null || place == null) return "The app's key file is damaged: " + file;
            Key = string.Concat(shared.Select(x => x.ToString("x2")));
            File.WriteAllText(RelayFile, Key);
            File.Delete(Path.Combine(folder, "league.conf"));       // WireGuard's file, made by older versions of the app
            return null;
        }

        static string In(string folder) { return Path.Combine(folder, "keys.txt"); }

        public static bool Exists(string folder) { return File.Exists(In(folder)); }

        /// <summary>
        /// Keeps the key that the server has for this PC. text: what the server's owner sent, or for the owner's own PC what the server
        /// says. Returns false if that isn't such a key.
        /// </summary>
        public static bool Take(string folder, string text)
        {
            var sent = new ValueFile(text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            int? place = Place(sent["number"]);
            if (place == null || Bytes(sent["shared"]) == null) return false;
            if (!Exists(folder)) Write(In(folder), "number=" + place, "shared=" + sent["shared"]);
            return true;
        }

        static void Write(string file, params string[] lines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file + ".new", lines);
            File.Move(file + ".new", file);                 // so a crash can't leave half a file
        }

        static byte[] Fresh()
        {
            var made = new byte[32];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(made);
            return made;
        }

        // One of the server's eight places, or null.
        static int? Place(string text) { return text.Length == 1 && text[0] >= '0' && text[0] <= '7' ? text[0] - '0' : (int?)null; }

        // 32 bytes written in base64, or null if they are anything else.
        static byte[] Bytes(string base64)
        {
            try { byte[] b = Convert.FromBase64String(base64); return b.Length == 32 ? b : null; }
            catch (FormatException) { return null; }
        }
    }
}
