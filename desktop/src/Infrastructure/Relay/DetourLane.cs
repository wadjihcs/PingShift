using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;

namespace Skippr.Infrastructure.Relay
{
    /// <summary>One lane of the detour: a port on this PC for one of pathrelay's paths, and a connection of its own to the database.</summary>
    public sealed class DetourLane : IDisposable
    {
        // Windows would report here that an earlier packet reached nobody, which passes.
        const int IgnoreUnreachable = -1744830452;
        const int RetryAfter = 1000;
        static readonly Regex Packet = new Regex("\"d\":\"[0-9]([A-Za-z0-9_-]+)\"");

        readonly string host, up, down;
        readonly UdpClient door = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        volatile DatabaseLink link;
        volatile IPEndPoint relay;
        volatile bool closed;

        /// <summary>host: the database's address. room: the name this PC and its server meet under.</summary>
        public DetourLane(string host, string room, int number)
        {
            this.host = host;
            up = "/r/" + room + "/u" + number;
            down = "/r/" + room + "/d" + number;
            door.Client.IOControl(IgnoreUnreachable, new byte[4], null);
            Begin(CarryUp);
            Begin(CarryDown);
        }

        /// <summary>Where pathrelay sends this lane's packets.</summary>
        public string Address { get { return door.Client.LocalEndPoint.ToString(); } }

        /// <summary>A packet as the database's text. The digit changes each time, because a text that is already there isn't passed on.</summary>
        public static string TextOf(byte[] packet, int turn)
        {
            return turn % 10 + Convert.ToBase64String(packet).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>The packet in one of the database's messages, or null if it is about something else.</summary>
        public static byte[] PacketOf(string message)
        {
            Match found = Packet.Match(message);
            if (!found.Success) return null;
            string text = found.Groups[1].Value.Replace('-', '+').Replace('_', '/');
            try { return Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '=')); }
            catch (FormatException) { return null; }
        }

        static void Begin(ThreadStart work) { new Thread(work) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Detour" }.Start(); }

        void CarryUp()
        {
            for (int turn = 0; !closed; turn = (turn + 1) % 10)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                byte[] packet;
                try { packet = door.Receive(ref from); }
                catch (SocketException) { Thread.Sleep(1); continue; }
                catch (ObjectDisposedException) { return; }
                DatabaseLink now = link;
                // pathrelay moves to a new port when this path is far slower than the others. A new connection may get a faster one.
                if (relay != null && !relay.Equals(from) && now != null) { now.Dispose(); now = null; }
                relay = from;
                if (now == null) continue;                  // a lost packet is what the other paths are for
                try { now.Put(up, TextOf(packet, turn)); }
                catch (IOException) { now.Dispose(); }
                catch (InvalidOperationException) { }       // it was closed in between
            }
        }

        void CarryDown()
        {
            while (!closed)
            {
                try
                {
                    using (DatabaseLink fresh = DatabaseLink.Open(host))
                    {
                        fresh.Listen(down);
                        link = fresh;
                        while (!closed)
                        {
                            byte[] packet = PacketOf(fresh.Read());
                            IPEndPoint to = relay;
                            if (packet != null && to != null) door.Send(packet, packet.Length, to);
                        }
                    }
                }
                catch (IOException) { }                     // the way to Google is gone for now
                catch (SocketException) { }
                catch (InvalidOperationException) { }       // it was closed in between
                finally { link = null; }
                if (!closed) Thread.Sleep(RetryAfter);
            }
        }

        public void Dispose()
        {
            closed = true;
            door.Close();
            DatabaseLink now = link;
            if (now != null) now.Dispose();
        }
    }
}
