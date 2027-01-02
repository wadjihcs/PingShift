using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Files
{
    /// <summary>
    /// proof-2027-01.csv and so on, in the app's own data folder: a line for each of League's readings, about 1 MB a month. It holds no
    /// address and stays on this PC. tools/proof.py reads it, so both have to change together.
    /// </summary>
    public class NotesFile : INotes
    {
        const string Head = "time,way,since,ping,jitter,lost,sent,first,second,direct,google,through_google";
        readonly string folder;

        public NotesFile(string folder) { this.folder = folder; }

        public void Add(Note n)
        {
            SafeFiles.Try(() =>
            {
                string file = Path.Combine(Directory.CreateDirectory(folder).FullName, "proof-" + n.Written.ToString("yyyy-MM", CultureInfo.InvariantCulture) + ".csv");
                string line = string.Join(",", new[] { n.Written.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) + "Z", n.Way.ToString() }
                    .Concat(new double?[] { n.Since, n.Reading.Ping, n.Reading.Jitter }.Select(Ms)).Concat(new[] { n.Reading.Lost, n.Reading.Sent }.Select(Packets))
                    .Concat(new[] { n.First, n.Second, n.Direct, n.Google }.Select(Ms)).Concat(new[] { Packets(n.ThroughGoogle) }));
                File.AppendAllLines(file, File.Exists(file) ? new[] { line } : new[] { Head, line });
            });
        }

        static string Ms(double? time) { return time == null ? "" : time.Value.ToString("0.0", CultureInfo.InvariantCulture); }
        static string Packets(double count) { return count.ToString("0", CultureInfo.InvariantCulture); }
    }
}
