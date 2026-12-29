// Everything that is not the window: settings, League's ping log, the relay process and the switch for the Windows service.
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
using System.Reflection;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace PingShift
{
    /// <summary>What the user chose, kept with the keys in the app's own data folder.</summary>
    public class Settings
    {
        /// <summary>Which version of the service is installed in Windows, or empty. See Setup.Version.</summary>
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
        /// <summary>How many of the game's ports pathrelay listens on. 0 while this PC doesn't have the match server's address.</summary>
        public int Open;
        /// <summary>Bytes from Riot that were handed to the game.</summary>
        public long Received;

        public static PathStatus Parse(string line)
        {
            string[] p = (line ?? "").Split(' ');
            int open;
            long received;
            if (p.Length != 5 || p[0] != "status" || !p[1].StartsWith("in_use=") || !p[2].StartsWith("all=") || !p[3].StartsWith("open=")
                || !int.TryParse(p[3].Substring(5), out open) || !p[4].StartsWith("received=") || !long.TryParse(p[4].Substring(9), out received)) return null;
            return new PathStatus { InUse = List(p[1].Substring(7)), All = List(p[2].Substring(4)), Open = open, Received = received };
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

        /// <summary>The process that the service watches: when it ends, the normal route comes back.</summary>
        public int Id { get { return process.Id; } }

        /// <summary>True while fresh status lines arrive and a path in use answers.</summary>
        public bool Answering
        {
            get
            {
                PathStatus s = Status;
                return Running && s != null && (DateTime.UtcNow - at).TotalSeconds < 4 && s.InUse.Any(x => x != null);
            }
        }

        /// <summary>Starts pathrelay for these match servers. Returns false if its file is missing or Windows blocks it.</summary>
        public bool Start(string server, string keyFile, string[] games)
        {
            Stop();
            KillLeftovers();
            Status = null;
            Error = null;
            var p = new Process();
            p.StartInfo = new ProcessStartInfo(exe, "client --lines " + server + " \"" + keyFile + "\" " + string.Join(" ", games))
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
    /// Switches PingShift's Windows service, which leads the match's traffic to pathrelay. Windows asks for permission once, to
    /// install it. After that this user may start and stop it, so turning it on and off asks nothing.
    /// </summary>
    public static class Tunnel
    {
        /// <summary>True while this PC has a match server's address.</summary>
        public static bool IsUp { get { return Claims.Now().Count > 0; } }

        /// <summary>Whether Windows has the service.</summary>
        public static bool ServiceExists
        {
            get
            {
                ServiceController[] all = ServiceController.GetServices();
                try { return all.Any(s => s.ServiceName == ClaimService.Name); }
                finally { foreach (ServiceController s in all) s.Dispose(); }
            }
        }

        /// <summary>Starts the service for this relay process and these match servers. Returns false if that didn't work.</summary>
        public static Task<bool> On(int relay, string[] servers)
        {
            return Task.Run(() => Run(new[] { relay.ToString(CultureInfo.InvariantCulture) }.Concat(servers).ToArray()) == ServiceControllerStatus.Running);
        }

        /// <summary>Gives the addresses back. Returns false if Windows still has them.</summary>
        public static Task<bool> Off()
        {
            return Task.Run(() =>
            {
                Run(null);
                // If the service was killed, its addresses are still here. A start without arguments clears them.
                if (IsUp) Run(new string[0]);
                return !IsUp;
            });
        }

        /// <summary>Stops the service, and starts it again if there are arguments for it. Returns the state it ends in.</summary>
        static ServiceControllerStatus? Run(string[] arguments)
        {
            try
            {
                using (var s = new ServiceController(ClaimService.Name))
                {
                    if (s.Status != ServiceControllerStatus.Stopped && s.Status != ServiceControllerStatus.StopPending) s.Stop();
                    s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    if (arguments == null) return s.Status;
                    s.Start(arguments);
                    // A start that fails goes back to stopped, so waiting for "running" alone would take the whole time.
                    for (int i = 0; i < 100 && (i == 0 || s.Status == ServiceControllerStatus.StartPending); i++) { System.Threading.Thread.Sleep(100); s.Refresh(); }
                    return s.Status;
                }
            }
            catch (InvalidOperationException) { return null; }      // not installed, no right to, or it stopped in between
            catch (System.ServiceProcess.TimeoutException) { return null; }
        }

        /// <summary>
        /// Installs or removes the service with permission. Returns the exit code, or null if the user says no to the prompt.
        /// </summary>
        public static Task<int?> Elevated(bool install)
        {
            string user;
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) user = me.User.Value;
            return Task.Run(() =>
            {
                try
                {
                    var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, install ? "--install " + user : "--uninstall") { UseShellExecute = true, Verb = "runas" };
                    using (Process p = Process.Start(start)) return p.WaitForExit(60000) ? (int?)p.ExitCode : -1;
                }
                catch (Win32Exception) { return (int?)null; }
            });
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
