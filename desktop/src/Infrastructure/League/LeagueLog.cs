using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.League
{
    /// <summary>The network measurements League itself writes during a match, one table for each.</summary>
    public class LeagueLog : ILeagueLog
    {
        readonly Networks riot;
        readonly string folder;

        public LeagueLog(Networks riot, string folder)
        {
            this.riot = riot;
            this.folder = folder;
        }

        /// <summary>League's log folder, or null if League is not found.</summary>
        public static string FindFolder() { return FindFolder(new RiotProduct(RiotProduct.League), DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name)); }

        /// <summary>Riot's client knows where League is. If it doesn't say so, League is where it usually is, on one of these drives.</summary>
        public static string FindFolder(RiotProduct league, IEnumerable<string> drives)
        {
            const string Logs = @"Logs\GameLogs";
            string folder = league.Folder;
            // Before the first match there is no log folder yet.
            return folder != null ? Path.Combine(folder, Logs) : drives.Select(d => Path.Combine(d, @"Riot Games\League of Legends", Logs)).FirstOrDefault(Directory.Exists);
        }

        public bool Exists { get { return folder != null; } }

        public MatchReadings Read(int count)
        {
            return OpenNewest((file, table) =>
            {
                int ping = table.Column("network.rtt_average"), jitter = table.Column("network.rtt_jitter"), lost = table.Column("network.packets_lost"), sent = table.Column("network.packets_sent");
                List<Sample> all = table.Rows().Select(r => new Sample { Ping = Number(r, ping) * 1000, Jitter = Number(r, jitter) * 1000, Lost = Number(r, lost), Sent = Number(r, sent) })
                    .Where(s => s.Ping > 0).ToList();
                file.Refresh();
                return all.Count == 0 ? null : new MatchReadings(file.LastWriteTimeUtc, all.Skip(all.Count - count));
            });
        }

        public string MatchServer()
        {
            return OpenNewest((file, table) =>
            {
                if (DateTime.UtcNow - file.LastWriteTimeUtc > MatchReadings.Fresh) return null;     // the last match, not this one
                int address = table.Column("network.peer_address");
                // League may still be writing the last cell of the last line, and half an address can look like a whole one. A replay
                // plays from this PC, and must not enter the tunnel.
                return address < 0 ? null : table.Rows().Where(r => address < r.Length - 1).Select(r => r[address]).LastOrDefault(riot.Contain);
            });
        }

        // While League swaps its files there is nothing to read. The next look works.
        T OpenNewest<T>(Func<FileInfo, Table, T> read) where T : class
        {
            return SafeFiles.Try(() =>
            {
                FileInfo file = folder == null ? null : new DirectoryInfo(folder).GetDirectories().OrderByDescending(d => d.Name).Take(3)
                    .SelectMany(d => d.GetFiles("*_netstats.csv")).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                if (file == null) return null;
                using (var table = new Table(file)) return read(file, table);
            }, (T)null);
        }

        static double Number(string[] row, int column)
        {
            double v;
            return column >= 0 && column < row.Length && double.TryParse(row[column], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>A file with comma-separated values, which League may be writing at the same time.</summary>
        sealed class Table : IDisposable
        {
            readonly StreamReader reader;
            readonly string[] names;

            public Table(FileInfo file)
            {
                reader = new StreamReader(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                names = (reader.ReadLine() ?? "").Split(',');
            }

            /// <summary>The place of a column, or -1.</summary>
            public int Column(string name) { return Array.IndexOf(names, name); }

            public IEnumerable<string[]> Rows()
            {
                string line;
                while ((line = reader.ReadLine()) != null) yield return line.Split(',');
            }

            public void Dispose() { reader.Dispose(); }
        }
    }
}
