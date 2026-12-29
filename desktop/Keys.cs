// The keys for the relay and WireGuard. The app makes them itself, so nobody has to handle key files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace PingShift
{
    /// <summary>X25519 (RFC 7748), which WireGuard keys use. Windows' built-in .NET doesn't have it.</summary>
    public static class X25519
    {
        static readonly BigInteger P = BigInteger.Pow(2, 255) - 19;

        /// <summary>A new private key.</summary>
        public static byte[] NewPrivate()
        {
            byte[] k = Random(32);
            k[0] &= 248; k[31] &= 127; k[31] |= 64;
            return k;
        }

        /// <summary>The public key that belongs to a private key.</summary>
        public static byte[] Public(byte[] secret)
        {
            var u = new byte[32];
            u[0] = 9;
            return Multiply(secret, u);
        }

        /// <summary>The curve multiplication itself: a private key times a point.</summary>
        public static byte[] Multiply(byte[] secret, byte[] point)
        {
            byte[] k = (byte[])secret.Clone(), q = (byte[])point.Clone();
            k[0] &= 248; k[31] &= 127; k[31] |= 64; q[31] &= 127;
            BigInteger x1 = Number(q), x2 = 1, z2 = 0, x3 = x1, z3 = 1;
            int swap = 0;
            for (int t = 254; t >= 0; t--)
            {
                int bit = k[t / 8] >> t % 8 & 1;
                if ((swap ^ bit) == 1) { Swap(ref x2, ref x3); Swap(ref z2, ref z3); }
                swap = bit;
                BigInteger a = Mod(x2 + z2), aa = Mod(a * a), b = Mod(x2 - z2), bb = Mod(b * b), e = Mod(aa - bb);
                BigInteger da = Mod((x3 - z3) * a), cb = Mod((x3 + z3) * b);
                x3 = Mod((da + cb) * (da + cb));
                z3 = Mod(x1 * Mod((da - cb) * (da - cb)));
                x2 = Mod(aa * bb);
                z2 = Mod(e * (aa + 121665 * e));
            }
            if (swap == 1) { Swap(ref x2, ref x3); Swap(ref z2, ref z3); }
            byte[] r = Mod(x2 * BigInteger.ModPow(z2, P - 2, P)).ToByteArray();
            return r.Concat(new byte[32]).Take(32).ToArray();
        }

        public static byte[] Random(int count)
        {
            var b = new byte[count];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(b);
            return b;
        }

        static BigInteger Number(byte[] little) { return new BigInteger(little.Concat(new byte[1]).ToArray()); }
        static BigInteger Mod(BigInteger v) { v %= P; return v.Sign < 0 ? v + P : v; }
        static void Swap(ref BigInteger a, ref BigInteger b) { BigInteger t = a; a = b; b = t; }
    }

    /// <summary>Makes the keys once, and writes the files WireGuard and pathrelay need from them.</summary>
    public class Keys
    {
        // Riot's match servers in western Europe. All logged matches used this network, so it is the guess until a match says better.
        const string Fallback = "162.249.72.0/24";
        const int MaxLearned = 8;

        readonly string file;
        List<string> learned = new List<string>();      // match servers seen in the running match, the newest last
        string client, server, shared, relay;           // private keys in base64, the relay key in hex

        /// <summary>
        /// Which of the server's places this PC has: 0 for the PC that made the server's setup text, 1 to 7 for the others, whose
        /// key files the server made.
        /// </summary>
        public int Number { get; private set; }

        public string Conf { get; private set; }
        public string Relay { get; private set; }

        public Keys(string folder)
        {
            file = Path.Combine(folder, "keys.txt");
            Conf = Path.Combine(folder, "league.conf");
            Relay = Path.Combine(folder, "relay.key");
        }

        /// <summary>
        /// Reads the keys, or makes them the first time. Existing keys are never replaced, because the server knows them.
        /// Returns what went wrong, or null.
        /// </summary>
        public string Prepare()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                if (!File.Exists(file))
                {
                    var made = new[]
                    {
                        "client=" + Convert.ToBase64String(X25519.NewPrivate()), "server=" + Convert.ToBase64String(X25519.NewPrivate()),
                        "shared=" + Convert.ToBase64String(X25519.Random(32)), "relay=" + Hex(X25519.Random(16))
                    };
                    File.WriteAllLines(file + ".new", made);
                    File.Move(file + ".new", file);         // so a crash can't leave half a file
                }
                string[] lines = File.ReadAllLines(file);
                client = Value(lines, "client"); server = Value(lines, "server"); shared = Value(lines, "shared"); relay = Value(lines, "relay");
                string place = Value(lines, "number");          // files from before there were several places have no number
                Number = place.Length == 1 && place[0] >= '0' && place[0] <= '7' ? place[0] - '0' : 0;
                if (!Is32(client) || !Is32(server) || !Is32(shared) || relay.Length != 32 || (place != "" && place != Number.ToString())) { client = null; return "The app's key file is damaged: " + file; }
                File.WriteAllText(Conf, ClientConf());
                File.WriteAllText(Relay, relay);
                return null;
            }
            catch (IOException e) { client = null; return "The app couldn't save its keys: " + e.Message; }
            catch (UnauthorizedAccessException e) { client = null; return "The app couldn't save its keys: " + e.Message; }
        }

        public bool Ready { get { return client != null; } }

        /// <summary>
        /// Puts the running match's server into the tunnel's file. A running tunnel keeps its old file: the change counts the next
        /// time the relay is turned on, because replacing the tunnel cuts the match off for a moment.
        /// </summary>
        public void Learn(string address)
        {
            if (learned.Contains(address)) return;
            Use(learned.Concat(new[] { address }).Skip(Math.Max(0, learned.Count + 1 - MaxLearned)).ToList());
        }

        /// <summary>Goes back to the usual network after a match. The next match can be on another server.</summary>
        public void Forget() { if (learned.Count > 0) Use(new List<string>()); }

        void Use(List<string> addresses)
        {
            if (!Ready) return;
            List<string> before = learned;
            learned = addresses;
            // If the file is busy, the next look a few seconds later tries again.
            try { File.WriteAllText(Conf, ClientConf()); }
            catch (IOException) { learned = before; }
            catch (UnauthorizedAccessException) { learned = before; }
        }

        string ClientConf()
        {
            return string.Join("\r\n", "[Interface]", "PrivateKey = " + client, "Address = 10.66." + Number + ".2/32", "MTU = 1360", "", "[Peer]",
                "PublicKey = " + PublicOf(server), "PresharedKey = " + shared, "Endpoint = 127.0.0.1:51821",
                "AllowedIPs = 10.66." + Number + ".1/32, " + (learned.Count == 0 ? Fallback : string.Join(", ", learned.Select(a => a + "/32"))), "PersistentKeepalive = 25", "");
        }

        /// <summary>
        /// The text that sets up a new server by itself. It holds the server's keys and pathrelay's source, and is pasted
        /// into the box for start-up scripts when the server is created.
        /// </summary>
        public string ServerSetup()
        {
            string script;
            using (var r = new StreamReader(Resource("server-setup.sh"))) script = r.ReadToEnd();
            string source;
            using (var m = new MemoryStream()) { using (Stream s = Resource("pathrelay.tgz")) s.CopyTo(m); source = Convert.ToBase64String(m.ToArray(), Base64FormattingOptions.InsertLineBreaks); }
            return script.Replace("@SERVER_KEY@", server).Replace("@CLIENT_PUB@", PublicOf(client)).Replace("@PSK@", shared)
                .Replace("@RELAY_KEY@", relay).Replace("@SOURCE@", source).Replace("\r\n", "\n");
        }

        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        static string PublicOf(string secret) { return Convert.ToBase64String(X25519.Public(Convert.FromBase64String(secret))); }
        static string Hex(byte[] b) { return string.Concat(b.Select(x => x.ToString("x2"))); }
        static string Value(string[] lines, string name) { return (lines.FirstOrDefault(l => l.StartsWith(name + "=")) ?? name + "=").Substring(name.Length + 1).Trim(); }

        static bool Is32(string base64)
        {
            try { return Convert.FromBase64String(base64).Length == 32; }
            catch (FormatException) { return false; }
        }
    }
}
