using System.IO;
using System.Linq;
using Skippr.Domain;

namespace Skippr.Infrastructure.Files
{
    /// <summary>server.txt next to the program: one line with the server's address and city.</summary>
    public static class ServerFile
    {
        public const string Name = "server.txt";

        public static RelayServer Read(string app)
        {
            string file = Path.Combine(app, Name);
            string line = SafeFiles.Try(() => File.Exists(file) ? File.ReadLines(file).FirstOrDefault() : null, (string)null) ?? "";
            string[] parts = line.Trim().Split(new[] { ' ' }, 2);
            return new RelayServer(parts[0], parts.Length > 1 ? parts[1].Trim() : "");
        }
    }
}
