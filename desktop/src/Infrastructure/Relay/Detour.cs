using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Skippr.Infrastructure.Relay
{
    /// <summary>
    /// A second way to the server for evenings when the direct one is slow: pathrelay's packets travel as messages of a Firebase
    /// Realtime Database. pathrelay has encrypted them before, so Google can't read them. server/detour.py is the other end, so both have
    /// to change together.
    /// </summary>
    public class Detour
    {
        const int Lanes = 4;
        readonly string host, key;
        readonly List<DetourLane> lanes = new List<DetourLane>();

        /// <summary>host: the database's address, or null if there is none. key: this PC's key, or null if there is a problem with it.</summary>
        public Detour(string host, string key)
        {
            this.host = host;
            this.key = key;
        }

        /// <summary>The name under which a PC and its server meet in the database. The key can't be found out from it.</summary>
        public static string Room(string key)
        {
            IEnumerable<byte> bytes = Enumerable.Range(0, key.Length / 2).Select(i => byte.Parse(key.Substring(2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            using (var hash = SHA256.Create())
                return string.Concat(hash.ComputeHash(Encoding.ASCII.GetBytes("skippr detour\0").Concat(bytes).ToArray()).Select(b => b.ToString("x2")));
        }

        /// <summary>Connects anew, and returns where pathrelay finds the lanes. They need a moment until they carry anything.</summary>
        public string[] Open()
        {
            Close();
            if (host == null || key == null) return new string[0];
            string room = Room(key);
            try { for (int i = 0; i < Lanes; i++) lanes.Add(new DetourLane(host, room, i)); }
            catch (SocketException) { }                     // no port is free, and the direct way still works
            return lanes.Select(l => l.Address).ToArray();
        }

        public void Close()
        {
            lanes.ForEach(l => l.Dispose());
            lanes.Clear();
        }
    }
}
