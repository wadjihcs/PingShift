using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Skippr.Domain;

namespace Skippr.Infrastructure.Files
{
    /// <summary>
    /// server.txt next to the program: one line with the server's address and city, and perhaps a second one with "detour" and the address
    /// of the database that leads around a slow direct way.
    /// </summary>
    public static class ServerFile
    {
        public const string Name = "server.txt";
        const string DetourStart = "detour ";

        public static RelayServer Read(string app)
        {
            string file = Path.Combine(app, Name);
            string[] lines = SafeFiles.Try(() => File.Exists(file) ? File.ReadAllLines(file) : null, (string[])null) ?? new string[0];
            string[] parts = (lines.FirstOrDefault() ?? "").Trim().Split(new[] { ' ' }, 2);
            string detour = lines.Skip(1).Where(l => l.StartsWith(DetourStart, StringComparison.Ordinal)).Select(l => l.Substring(DetourStart.Length).Trim()).FirstOrDefault(IsDatabase);
            return new RelayServer(parts[0], parts.Length > 1 ? parts[1].Trim() : "", detour);
        }

        // The address ends up in the script that a server runs as root, so nothing but a name of Google's may pass.
        static bool IsDatabase(string host) { return Regex.IsMatch(host, @"^[a-z0-9-]+(\.[a-z0-9-]+)?\.(firebasedatabase\.app|firebaseio\.com)$"); }
    }
}
