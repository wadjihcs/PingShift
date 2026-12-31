using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Skippr.Infrastructure.Relay
{
    /// <summary>
    /// One connection to a Firebase Realtime Database, in the form its own programs use: JSON messages over a WebSocket. One thread may
    /// read while another one sends. Whatever goes wrong ends in an IOException, and the connection is of no use after that.
    /// </summary>
    public sealed class DatabaseLink : IDisposable
    {
        const int Port = 443, ConnectPatience = 5000, SendPatience = 2000, MostRedirects = 3, MostMessage = 1 << 20;
        // The answers to pathrelay's own measuring come four times a second, so this much silence means the connection is gone.
        const int Silence = 10000;
        // Small, so that a stuck connection holds back few packets: late ones are worth nothing.
        const int SendBuffer = 16 * 1024;
        static readonly Regex Host = new Regex("\"d\":\"([^\"]+)\""), Moves = new Regex("\"t\":\"[rs]\"");
        static readonly RNGCryptoServiceProvider Chance = new RNGCryptoServiceProvider();

        readonly TcpClient tcp;
        readonly SslStream stream;
        int asked;

        DatabaseLink(TcpClient tcp, SslStream stream)
        {
            this.tcp = tcp;
            this.stream = stream;
        }

        /// <summary>Connects to the database with this address.</summary>
        public static DatabaseLink Open(string host)
        {
            string name = host.Split('.')[0];
            for (int i = 0; i < MostRedirects; i++)
            {
                DatabaseLink link = Connect(host);
                try
                {
                    link.Greet(host, name);
                    // The first message names another machine if that one holds the database.
                    Match other = Host.Match(link.Message());
                    if (!other.Success) return link;
                    host = other.Groups[1].Value;
                }
                catch { link.Dispose(); throw; }
                link.Dispose();
            }
            throw new IOException("The database sent us from one machine to the next.");
        }

        static DatabaseLink Connect(string host)
        {
            var tcp = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true, SendBufferSize = SendBuffer, ReceiveTimeout = Silence, SendTimeout = SendPatience };
            try
            {
                IAsyncResult trying = tcp.BeginConnect(host, Port, null, null);
                if (!trying.AsyncWaitHandle.WaitOne(ConnectPatience)) throw new IOException("The database didn't answer.");
                tcp.EndConnect(trying);
                var stream = new SslStream(tcp.GetStream());
                stream.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                return new DatabaseLink(tcp, stream);
            }
            catch (SocketException e) { tcp.Close(); throw new IOException(e.Message, e); }
            catch (AuthenticationException e) { tcp.Close(); throw new IOException(e.Message, e); }
            catch { tcp.Close(); throw; }
        }

        void Greet(string host, string name)
        {
            byte[] hello = Encoding.ASCII.GetBytes("GET /.ws?v=5&ns=" + name + " HTTP/1.1\r\nHost: " + host + "\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: "
                + Convert.ToBase64String(Random(16)) + "\r\nSec-WebSocket-Version: 13\r\n\r\n");
            stream.Write(hello, 0, hello.Length);
            var answer = new StringBuilder();
            while (!answer.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                if (answer.Length > 8192) throw new IOException("The database's answer makes no sense.");
                answer.Append((char)Exactly(1)[0]);
            }
            string first = answer.ToString().Split('\r')[0];
            if (!first.Contains(" 101 ")) throw new IOException("The database said " + first);
        }

        /// <summary>Asks for everything that is written under a path from now on.</summary>
        public void Listen(string path) { Ask("q", path, "\"h\":\"\""); }

        /// <summary>Writes a text under a path. It must not hold anything that JSON treats specially.</summary>
        public void Put(string path, string text) { Ask("p", path, "\"d\":\"" + text + "\""); }

        void Ask(string action, string path, string more)
        {
            asked++;
            byte[] body = Encoding.ASCII.GetBytes("{\"t\":\"d\",\"d\":{\"r\":" + asked + ",\"a\":\"" + action + "\",\"b\":{\"p\":\"" + path + "\"," + more + "}}}");
            byte[] mask = Random(4);
            int head = body.Length < 126 ? 6 : 8;
            var frame = new byte[head + body.Length];
            frame[0] = 0x81;                                // one whole text message
            frame[1] = (byte)(0x80 | (head == 6 ? body.Length : 126));
            if (head == 8) { frame[2] = (byte)(body.Length >> 8); frame[3] = (byte)body.Length; }
            Array.Copy(mask, 0, frame, head - 4, 4);
            for (int i = 0; i < body.Length; i++) frame[head + i] = (byte)(body[i] ^ mask[i & 3]);
            stream.Write(frame, 0, frame.Length);
        }

        /// <summary>Waits for the next message about data.</summary>
        public string Read()
        {
            while (true)
            {
                string message = Message();
                if (!message.StartsWith("{\"t\":\"c\"", StringComparison.Ordinal)) return message;
                if (Moves.IsMatch(message)) throw new IOException("The database moves to another machine.");
            }
        }

        string Message()
        {
            var whole = new MemoryStream();
            while (true)
            {
                byte[] head = Exactly(2);
                int kind = head[0] & 15;
                long size = head[1] & 127;
                if (size >= 126)
                {
                    byte[] more = Exactly(size == 126 ? 2 : 8);
                    size = 0;
                    foreach (byte b in more) size = size << 8 | b;
                }
                if (size < 0 || whole.Length + size > MostMessage) throw new IOException("The database's message is too long.");
                byte[] part = Exactly((int)size);
                if (kind == 8) throw new IOException("The database closed the connection.");
                if (kind > 8) continue;
                whole.Write(part, 0, part.Length);
                if ((head[0] & 128) != 0) return Encoding.UTF8.GetString(whole.ToArray());
            }
        }

        byte[] Exactly(int count)
        {
            var bytes = new byte[count];
            for (int got = 0; got < count;)
            {
                int n = stream.Read(bytes, got, count - got);
                if (n == 0) throw new IOException("The database closed the connection.");
                got += n;
            }
            return bytes;
        }

        static byte[] Random(int count)
        {
            var bytes = new byte[count];
            Chance.GetBytes(bytes);
            return bytes;
        }

        public void Dispose()
        {
            // Closing the socket first ends a read or write that another thread is waiting in.
            tcp.Close();
            stream.Dispose();
        }
    }
}
