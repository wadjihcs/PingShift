using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace PingShift.Infrastructure.Files
{
    /// <summary>
    /// The key this PC shares with its server, in keys.txt. The app makes it itself the first time, so nobody has to handle key files.
    /// An existing key is never replaced, because the server knows it.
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

        public KeyFile(string folder)
        {
            RelayFile = Path.Combine(folder, "relay.key");
            Error = SafeFiles.Try(() => Prepare(folder), e => "The app couldn't save its keys: " + e.Message);
            if (Error != null) Key = null;
        }

        string Prepare(string folder)
        {
            string file = Path.Combine(folder, "keys.txt");
            Directory.CreateDirectory(folder);
            if (!File.Exists(file)) Make(file);
            // Files from the time with WireGuard also hold its keys, which nothing uses any more.
            ValueFile saved = ValueFile.Read(file);
            string place = saved["number"];                 // files from before there were several places have no number
            Number = place.Length == 1 && place[0] >= '0' && place[0] <= '7' ? place[0] - '0' : 0;
            byte[] shared = Bytes(saved["shared"]);
            if (shared == null || (place != "" && place != Number.ToString())) return "The app's key file is damaged: " + file;
            Key = string.Concat(shared.Select(x => x.ToString("x2")));
            File.WriteAllText(RelayFile, Key);
            File.Delete(Path.Combine(folder, "league.conf"));       // WireGuard's file, made by older versions of the app
            return null;
        }

        static void Make(string file)
        {
            var made = new byte[32];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(made);
            File.WriteAllLines(file + ".new", new[] { "shared=" + Convert.ToBase64String(made) });
            File.Move(file + ".new", file);                 // so a crash can't leave half a file
        }

        // 32 bytes written in base64, or null if they are anything else.
        static byte[] Bytes(string base64)
        {
            try { byte[] b = Convert.FromBase64String(base64); return b.Length == 32 ? b : null; }
            catch (FormatException) { return null; }
        }
    }
}
