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
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace PingShift
{
    /// <summary>What the user chose, kept with the keys in the app's own data folder.</summary>
    public class Settings
    {
        /// <summary>Which version of the tunnel is installed in Windows, or empty. See Tunnel.Mark.</summary>
        public string Installed = "";
        /// <summary>Closing the window leaves the app in the tray.</summary>
        public bool Tray = true;
        /// <summary>Shows a message when League opens.</summary>
        public bool Notify = true;
        /// <summary>League's average ping in the last match over the normal route, or 0 if none was seen yet.</summary>
        public double Normal;
        readonly string file;

        /// <summary>Outside the app's folder, so that neither the address nor the keys end up on GitHub.</summary>
        public static string DefaultFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PingShift"); }
        }

        public Settings(string folder)
        {
            file = Path.Combine(folder, "settings.txt");
            string[] lines;
            try { lines = File.Exists(file) ? File.ReadAllLines(file) : new string[0]; }
            catch (IOException) { return; }                     // the defaults are fine
            catch (UnauthorizedAccessException) { return; }
            foreach (string line in lines)
            {
                int i = line.IndexOf('=');
                if (i < 0) continue;
                string key = line.Substring(0, i), value = line.Substring(i + 1).Trim();
                if (key == "installed") Installed = value;
                else if (key == "tray") Tray = value != "no";
                else if (key == "notify") Notify = value != "no";
                else if (key == "normal") double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out Normal);
            }
        }

        public void Save()
        {
            File.WriteAllLines(file, new[] { "installed=" + Installed, "tray=" + (Tray ? "yes" : "no"),
                "notify=" + (Notify ? "yes" : "no"), "normal=" + Normal.ToString("0.0", CultureInfo.InvariantCulture) });
        }

    }

    /// <summary>
    /// The relay server that is built into the app: one line in server.txt next to the program, with its address and city.
    /// </summary>
    public class RelayServer
    {
        const int Port = 51900;
        public readonly string Address, City = "";

        public RelayServer(string app)
        {
            string file = Path.Combine(app, "server.txt"), line = "";
            try { if (File.Exists(file)) line = File.ReadLines(file).FirstOrDefault() ?? ""; }
            catch (IOException) { return; }                     // the same as no server
            catch (UnauthorizedAccessException) { return; }
            string[] parts = line.Trim().Split(new[] { ' ' }, 2);
            if (!IsAddress(parts[0])) return;
            Address = parts[0];
            if (parts.Length > 1) City = parts[1].Trim();
        }

        public bool Exists { get { return Address != null; } }
        public string EndPoint { get { return Address + ":" + Port; } }

        /// <summary>True for a full IPv4 address. "1.2" also parses as an address, so the dots are counted.</summary>
        public static bool IsAddress(string text)
        {
            IPAddress ip;
            return text.Count(c => c == '.') == 3 && IPAddress.TryParse(text, out ip) && ip.AddressFamily == AddressFamily.InterNetwork;
        }
    }

    /// <summary>The ping League itself measured. It writes one row every 10 seconds during a match.</summary>
    public class GamePing
    {
        public DateTime Written;
        public List<double> Values = new List<double>(), Jitter = new List<double>(), Lost = new List<double>(), Sent = new List<double>();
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
                FileInfo f = Newest(logs);
                if (f == null) return null;
                var g = new GamePing();
                using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s))
                {
                    string[] names = (r.ReadLine() ?? "").Split(',');
                    int column = Array.IndexOf(names, "network.rtt_average"), jitter = Array.IndexOf(names, "network.rtt_jitter"),
                        lost = Array.IndexOf(names, "network.packets_lost"), sent = Array.IndexOf(names, "network.packets_sent");
                    if (column < 0) return null;
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        string[] cells = line.Split(',');
                        double v = Cell(cells, column);
                        if (v <= 0) continue;
                        g.Values.Add(v * 1000);
                        g.Jitter.Add(Cell(cells, jitter) * 1000);
                        g.Lost.Add(Cell(cells, lost));
                        g.Sent.Add(Cell(cells, sent));
                    }
                }
                f.Refresh();
                g.Written = f.LastWriteTime;
                foreach (List<double> l in new[] { g.Values, g.Jitter, g.Lost, g.Sent })
                    if (l.Count > count) l.RemoveRange(0, l.Count - count);
                return g.Values.Count == 0 ? null : g;
            }
            catch (IOException) { return null; }                    // League is rotating its logs; the next read works
            catch (UnauthorizedAccessException) { return null; }
        }

        static FileInfo Newest(string logs)
        {
            return new DirectoryInfo(logs).GetDirectories()
                .OrderByDescending(d => d.Name).Take(3)
                .SelectMany(d => d.GetFiles("*_netstats.csv"))
                .OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
        }

        /// <summary>
        /// The address of the match server League talks to right now, or null if its log has none yet. It is there even when nothing
        /// comes back from that server, which is when it is needed most.
        /// </summary>
        public static string MatchServer(string logs)
        {
            try
            {
                FileInfo f = logs == null ? null : Newest(logs);
                if (f == null || (DateTime.UtcNow - f.LastWriteTimeUtc).TotalSeconds > 25) return null;     // the last match, not this one
                string found = null;
                using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s))
                {
                    int column = Array.IndexOf((r.ReadLine() ?? "").Split(','), "network.peer_address");
                    if (column < 0) return null;
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        string[] cells = line.Split(',');
                        // League may still be writing the last cell of the last line, and half an address can look like a whole one.
                        if (column < cells.Length - 1 && IsPublic(cells[column])) found = cells[column];
                    }
                }
                return found;
            }
            catch (IOException) { return null; }                    // as in Read, the next look works
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>Whether this is a full IPv4 address on the internet. A replay plays from this PC, and must not enter the tunnel.</summary>
        static bool IsPublic(string text)
        {
            System.Net.IPAddress a;
            if (text.Split('.').Length != 4 || !System.Net.IPAddress.TryParse(text, out a) || a.ToString() != text) return false;
            byte[] b = a.GetAddressBytes();
            return b[0] != 0 && b[0] != 10 && b[0] != 127 && b[0] < 224 && !(b[0] == 192 && b[1] == 168) && !(b[0] == 172 && b[1] >= 16 && b[1] < 32)
                && !(b[0] == 169 && b[1] == 254);
        }

        static double Cell(string[] cells, int i)
        {
            double v;
            return i >= 0 && i < cells.Length && double.TryParse(cells[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>The share of packets lost in these readings, in percent.</summary>
        public double LossPercent { get { return Sent.Sum() > 0 ? 100 * Lost.Sum() / Sent.Sum() : 0; } }

        /// <summary>The share of readings within 15 ms of the middle one, in percent.</summary>
        public double StablePercent
        {
            get
            {
                double middle = Values.OrderBy(v => v).ElementAt(Values.Count / 2);
                return 100.0 * Values.Count(v => Math.Abs(v - middle) <= 15) / Values.Count;
            }
        }

        /// <summary>Whether League itself is open, in a match or not.</summary>
        public static bool ClientOpen { get { return Process.GetProcessesByName("LeagueClient").Length > 0; } }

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

        /// <summary>Starts pathrelay. Returns false if its file is missing or Windows blocks it.</summary>
        public bool Start(string server, string keyFile)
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
            try { p.Start(); }
            catch (Win32Exception) { p.Dispose(); return false; }
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            process = p;
            return true;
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

    /// <summary>
    /// The WireGuard tunnel called "league". Windows asks for permission once, to install it. After that it is a normal
    /// Windows service that this user may start and stop, so turning it on and off asks nothing.
    /// </summary>
    public static class Tunnel
    {
        const string Service = "WireGuardTunnel$league";

        /// <summary>This PC's number on the server. Every PC has its own addresses there.</summary>
        public static int Number;
        static string Client { get { return "10.66." + Number + ".2"; } }
        static string Server { get { return "10.66." + Number + ".1"; } }

        static string Programs { get { return Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files"; } }
        static string Exe { get { return Path.Combine(Programs, @"WireGuard\wireguard.exe"); } }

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

        /// <summary>
        /// Changes when the tunnel's file, its rights or the user change, so that an old installation is replaced.
        /// </summary>
        public static string Mark(string conf)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(File.ReadAllText(conf) + Rights(UserSid)))).Replace("-", "").Substring(0, 16);
        }

        /// <summary>Whether Windows has the tunnel's service.</summary>
        public static bool ServiceExists
        {
            get
            {
                ServiceController[] all = ServiceController.GetServices();
                try { return all.Any(s => s.ServiceName == Service); }
                finally { foreach (ServiceController s in all) s.Dispose(); }
            }
        }

        static string UserSid { get { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return me.User.Value; } }

        /// <summary>Windows' usual rights for a service, and for this user the right to see, start and stop it. Nothing more.</summary>
        public static string Rights(string user)
        {
            return "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;LCRPWP;;;" + user + ")";
        }

        /// <summary>The one command that needs permission. It installs WireGuard if it is missing, then the tunnel, and leaves it running.</summary>
        public static string InstallCommand(string conf)
        {
            return InstallCommand(conf, Exe, Path.Combine(Programs, "PingShift"), "sc.exe", UserSid, !Installed);
        }

        /// <summary>
        /// The tunnel's file is copied to a folder that only administrators can change or read, because the service runs with
        /// full rights. The service is set to manual start: otherwise the tunnel would come back after a restart without the
        /// relay behind it, and League would have no connection.
        /// </summary>
        public static string InstallCommand(string conf, string exe, string folder, string sc, string user, bool wireGuard)
        {
            string file = Path.Combine(folder, "league.conf"), service = "\"" + Service + "\"";
            var steps = new List<string>();
            if (wireGuard)
                steps.Add("winget.exe install --exact --id WireGuard.WireGuard --source winget --silent --custom DO_NOT_LAUNCH=1 --accept-source-agreements --accept-package-agreements");
            steps.Add("(if not exist \"" + folder + "\" mkdir \"" + folder + "\")");
            steps.Add("copy /y \"" + conf + "\" \"" + file + "\"");
            steps.Add("icacls.exe \"" + file + "\" /inheritance:r /grant:r *S-1-5-18:F *S-1-5-32-544:F");
            // An older tunnel has to go first. It is fine if there is none.
            steps.Add("(start \"\" /wait \"" + exe + "\" /uninstalltunnelservice league & ver > nul)");
            steps.Add("start \"\" /wait \"" + exe + "\" /installtunnelservice \"" + file + "\"");
            steps.Add("(if errorlevel 1 exit 1)");             // "start" itself succeeds even if the program it waited for failed
            steps.Add(sc + " config " + service + " start= demand");
            steps.Add(sc + " sdset " + service + " \"" + Rights(user) + "\"");
            return "/d /s /c \"" + string.Join(" && ", steps) + "\"";
        }

        /// <summary>Removes the tunnel. Only needed if Windows no longer lets this user stop it.</summary>
        public static string RemoveCommand() { return "/d /s /c \"start \"\" /wait \"" + Exe + "\" /uninstalltunnelservice league\""; }

        /// <summary>Starts or stops the installed tunnel without a permission prompt. Returns false if Windows refuses.</summary>
        public static Task<bool> Switch(bool on)
        {
            return Task.Run(() =>
            {
                try
                {
                    using (var s = new ServiceController(Service))
                    {
                        ServiceControllerStatus goal = on ? ServiceControllerStatus.Running : ServiceControllerStatus.Stopped;
                        if (s.Status == goal) return true;
                        if (on) s.Start(); else s.Stop();
                        s.WaitForStatus(goal, TimeSpan.FromSeconds(10));
                        return true;
                    }
                }
                catch (InvalidOperationException) { return false; }      // not installed, or no right to
                catch (System.ServiceProcess.TimeoutException) { return false; }
            });
        }

        /// <summary>Runs a command as administrator. Returns its exit code, or null if the user says no to the prompt.</summary>
        public static Task<int?> Elevated(string arguments)
        {
            return Task.Run(() =>
            {
                try
                {
                    string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                    using (Process p = Process.Start(new ProcessStartInfo(cmd, arguments)
                        { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
                        return p.WaitForExit(180000) ? (int?)p.ExitCode : -1;      // WireGuard's download can be slow
                }
                catch (Win32Exception) { return (int?)null; }
            });
        }

        /// <summary>
        /// Bytes received through the tunnel since it started, or 0 if it isn't there. WireGuard only counts packets that pass
        /// its key check, so any increase proves a completed handshake, even where a firewall drops pings.
        /// </summary>
        public static long Received()
        {
            try
            {
                // WireGuard names the network interface after the tunnel.
                NetworkInterface n = NetworkInterface.GetAllNetworkInterfaces()
                    .FirstOrDefault(x => string.Equals(x.Name, "league", StringComparison.OrdinalIgnoreCase));
                return n == null ? 0 : n.GetIPStatistics().BytesReceived;
            }
            catch (NetworkInformationException) { return 0; }
        }

        /// <summary>
        /// Whether the server answers a ping through the tunnel. Only a secondary check: a firewall on the server can drop pings
        /// while the tunnel works.
        /// </summary>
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
