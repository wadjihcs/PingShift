// Everything that is not the window: settings, League's ping log, the relay process and the WireGuard tunnel.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace LeagueRelay
{
    /// <summary>The server's address, the one thing the user types. It is kept with the keys in the app's own data folder.</summary>
    public class Settings
    {
        public const int RelayPort = 51900;
        public string Server = "";
        readonly string file;

        /// <summary>Outside the app's folder, so that neither the address nor the keys end up on GitHub.</summary>
        public static string DefaultFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LeagueRelay"); }
        }

        public Settings(string folder)
        {
            file = Path.Combine(folder, "server.txt");
            try { if (File.Exists(file)) Server = File.ReadAllText(file).Trim(); }
            catch (IOException) { }                             // it can be typed again
            catch (UnauthorizedAccessException) { }
        }

        public void Save() { File.WriteAllText(file, Server); }

        /// <summary>True for a full IPv4 address. "1.2" also parses as an address, so the dots are counted.</summary>
        public bool HasServer
        {
            get
            {
                IPAddress ip;
                return Server.Count(c => c == '.') == 3 && IPAddress.TryParse(Server, out ip)
                    && ip.AddressFamily == AddressFamily.InterNetwork;
            }
        }
    }

    /// <summary>The ping League itself measured. It writes one row every 10 seconds during a match.</summary>
    public class GamePing
    {
        public DateTime Written;
        public List<double> Values = new List<double>();
        public double Latest { get { return Values[Values.Count - 1]; } }

        /// <summary>League's log folder, or null if it is not found. Only ever read.</summary>
        public static string FindLogs()
        {
            foreach (DriveInfo d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                string p = Path.Combine(d.Name, @"Riot Games\League of Legends\Logs\GameLogs");
                if (Directory.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>The last readings of the newest match, or null if there are none.</summary>
        public static GamePing Read(string logs, int count)
        {
            try
            {
                if (logs == null) return null;
                FileInfo f = new DirectoryInfo(logs).GetDirectories()
                    .OrderByDescending(d => d.Name).Take(3)
                    .SelectMany(d => d.GetFiles("*_netstats.csv"))
                    .OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
                if (f == null) return null;
                var g = new GamePing();
                using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s))
                {
                    int column = Array.IndexOf((r.ReadLine() ?? "").Split(','), "network.rtt_average");
                    if (column < 0) return null;
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        string[] cells = line.Split(',');
                        double v;
                        if (cells.Length > column && double.TryParse(cells[column], NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0)
                            g.Values.Add(v * 1000);
                    }
                }
                f.Refresh();
                g.Written = f.LastWriteTime;
                if (g.Values.Count > count) g.Values.RemoveRange(0, g.Values.Count - count);
                return g.Values.Count == 0 ? null : g;
            }
            catch (IOException) { return null; }                    // League is rotating its logs; the next read works
            catch (UnauthorizedAccessException) { return null; }
        }

        public static bool InMatch { get { return Process.GetProcessesByName("League of Legends").Length > 0; } }
    }

    /// <summary>One status line from pathrelay. A null ping means no answer yet.</summary>
    public class PathStatus
    {
        public List<double?> InUse, All;

        public static PathStatus Parse(string line)
        {
            string[] p = (line ?? "").Split(' ');
            if (p.Length != 3 || p[0] != "status" || !p[1].StartsWith("in_use=") || !p[2].StartsWith("all=")) return null;
            return new PathStatus { InUse = List(p[1].Substring(7)), All = List(p[2].Substring(4)) };
        }

        static List<double?> List(string text)
        {
            return text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x =>
            {
                double v;
                return double.TryParse(x.Split(':')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : (double?)null;
            }).ToList();
        }
    }

    /// <summary>Runs pathrelay.exe and keeps its latest status.</summary>
    public class RelayProcess
    {
        readonly string exe;
        Process process;
        public volatile PathStatus Status;
        public volatile string Error;
        DateTime at;

        public RelayProcess(string exe) { this.exe = exe; }

        public bool Running { get { return process != null && !process.HasExited; } }

        /// <summary>True while fresh status lines arrive and a path in use answers.</summary>
        public bool Answering
        {
            get
            {
                PathStatus s = Status;
                return Running && s != null && (DateTime.UtcNow - at).TotalSeconds < 4 && s.InUse.Any(x => x != null);
            }
        }

        public void Start(string server, string keyFile)
        {
            Stop();
            KillLeftovers();
            Status = null;
            Error = null;
            var p = new Process();
            p.StartInfo = new ProcessStartInfo(exe, "client --lines " + server + " \"" + keyFile + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            p.OutputDataReceived += (o, e) =>
            {
                PathStatus s = PathStatus.Parse(e.Data);
                if (s != null) { at = DateTime.UtcNow; Status = s; }
            };
            p.ErrorDataReceived += (o, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Error = e.Data; };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            process = p;
        }

        public void Stop()
        {
            if (process == null) return;
            try { if (!process.HasExited) { process.Kill(); process.WaitForExit(2000); } }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            process.Dispose();
            process = null;
            Status = null;
        }

        /// <summary>Ends copies of this same exe that an earlier run of the app left behind.</summary>
        void KillLeftovers()
        {
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                try
                {
                    if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(2000); }
                }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }
        }
    }

    /// <summary>The WireGuard tunnel called "league". Changing it needs the Windows permission prompt.</summary>
    public static class Tunnel
    {
        const string Client = "10.66.0.2", Server = "10.66.0.1", Service = "WireGuardTunnel$league";

        public static string Exe
        {
            get { return Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", @"WireGuard\wireguard.exe"); }
        }

        public static bool Installed { get { return File.Exists(Exe); } }

        /// <summary>True while the tunnel's address exists on this PC.</summary>
        public static bool IsUp
        {
            get
            {
                try
                {
                    return NetworkInterface.GetAllNetworkInterfaces()
                        .Any(n => n.GetIPProperties().UnicastAddresses.Any(a => a.Address.ToString() == Client));
                }
                catch (NetworkInformationException) { return false; }
            }
        }

        // The service is set to manual start. Otherwise the tunnel would come back after a restart without the relay
        // behind it, and League would have no connection.
        public static string UpCommand(string conf)
        {
            return "/d /s /c \"\"" + Exe + "\" /installtunnelservice \"" + conf + "\" && sc.exe config \"" + Service + "\" start= demand\"";
        }

        public static string DownCommand() { return "/d /s /c \"\"" + Exe + "\" /uninstalltunnelservice league\""; }

        /// <summary>Runs a command as administrator. Returns false if the user says no to the prompt.</summary>
        public static Task<bool> Elevated(string arguments)
        {
            return Task.Run(() =>
            {
                try
                {
                    string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                    using (Process p = Process.Start(new ProcessStartInfo(cmd, arguments)
                        { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
                    {
                        p.WaitForExit(30000);
                        return true;
                    }
                }
                catch (Win32Exception) { return false; }
            });
        }

        /// <summary>Whether the server answers through the tunnel.</summary>
        public static async Task<bool> Answers()
        {
            try
            {
                using (var ping = new Ping())
                    return (await ping.SendPingAsync(Server, 1000)).Status == IPStatus.Success;
            }
            catch (PingException) { return false; }
        }
    }

    /// <summary>Another program that already carries League's traffic. Only one may do that at a time.</summary>
    public static class OtherTunnel
    {
        /// <summary>The name of the program whose tunnel is up, or null.</summary>
        public static string Find()
        {
            try
            {
                foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
                {
                    string id = n.Name + " " + n.Description;
                    if (id.IndexOf("ShadowPing", StringComparison.OrdinalIgnoreCase) >= 0) return "ShadowPing";
                    if (id.IndexOf("CloudflareWARP", StringComparison.OrdinalIgnoreCase) >= 0) return "Cloudflare";
                }
            }
            catch (NetworkInformationException) { }
            return null;
        }
    }
}
