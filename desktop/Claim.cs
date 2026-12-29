// PingShift's own Windows service. While the relay is on, it gives this PC the addresses of Riot's match servers, so that
// Windows hands the game's packets to pathrelay. It needs no driver: only a service may add addresses, and that is all it does.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;

namespace PingShift
{
    /// <summary>The addresses this PC takes over, on the network card that only exists inside Windows (loopback).</summary>
    public static class Claims
    {
        // What Riot Games announces to the internet (AS6507, from RIPEstat on 2026-12-29). pathrelay's server has the same list.
        static readonly string[] Riot = { "43.229.64.0/22", "45.7.36.0/22", "45.250.208.0/22", "103.219.128.0/22", "103.240.224.0/22",
            "104.160.128.0/19", "138.0.12.0/22", "151.106.246.0/23", "151.106.248.0/21", "162.249.72.0/21", "185.40.64.0/22", "192.64.168.0/21" };

        /// <summary>Whether an address is Riot's. The service refuses all others, so no program can use it to pose as another site.</summary>
        public static bool IsRiot(string address)
        {
            if (!RelayServer.IsAddress(address)) return false;
            uint ip = Number(address);
            return Riot.Any(n => { string[] p = n.Split('/'); return (Number(p[0]) ^ ip) >> (32 - int.Parse(p[1], CultureInfo.InvariantCulture)) == 0; });
        }

        static uint Number(string address)
        {
            byte[] b = IPAddress.Parse(address).GetAddressBytes();
            return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
        }

        /// <summary>Riot's addresses that this PC has right now.</summary>
        public static List<string> Now()
        {
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address.ToString()).Where(IsRiot).ToList();
            }
            catch (NetworkInformationException) { return new List<string>(); }
        }

        /// <summary>Takes an address. Windows forgets it at the next restart, whatever happens.</summary>
        public static void Add(string address)
        {
            int error = Change(address, true);
            if (error != 0 && error != AlreadyThere) throw new Win32Exception(error);
        }

        /// <summary>Gives every address back. From then on the game's packets take their normal route.</summary>
        public static void Clear() { foreach (string a in Now()) Change(a, false); }

        const int AlreadyThere = 5010;

        // MIB_UNICASTIPADDRESS_ROW is 80 bytes. These are the places of the fields that matter.
        const int Size = 80, Family = 0, Address = 4, Interface = 40, Prefix = 60, SkipAsSource = 61, State = 64;

        static int Change(string address, bool add)
        {
            IntPtr row = Marshal.AllocHGlobal(Size);
            try
            {
                InitializeUnicastIpAddressEntry(row);
                Marshal.WriteInt16(row, Family, 2);                                         // IPv4
                Marshal.Copy(IPAddress.Parse(address).GetAddressBytes(), 0, row + Address, 4);
                Marshal.WriteInt32(row, Interface, NetworkInterface.LoopbackInterfaceIndex);
                Marshal.WriteByte(row, Prefix, 32);
                Marshal.WriteByte(row, SkipAsSource, 1);                                    // nothing else leaves from this address
                Marshal.WriteInt32(row, State, 4);                                          // usable at once
                return add ? CreateUnicastIpAddressEntry(row) : DeleteUnicastIpAddressEntry(row);
            }
            finally { Marshal.FreeHGlobal(row); }
        }

        [DllImport("iphlpapi.dll")] static extern void InitializeUnicastIpAddressEntry(IntPtr row);
        [DllImport("iphlpapi.dll")] static extern int CreateUnicastIpAddressEntry(IntPtr row);
        [DllImport("iphlpapi.dll")] static extern int DeleteUnicastIpAddressEntry(IntPtr row);
    }

    /// <summary>
    /// The service. It is started with pathrelay's process number and the addresses, and holds them only as long as pathrelay
    /// runs. pathrelay ends when the server goes silent, so a dead server, a crash or a killed app all bring the normal route
    /// back. Started with nothing, it only tidies up: that is what Windows does after the service itself crashed.
    /// </summary>
    public class ClaimService : ServiceBase
    {
        public const string Name = "PingShift";
        Process relay;

        public ClaimService() { ServiceName = Name; }

        /// <summary>Reads what the service was started with. Null if anything is wrong with it.</summary>
        public static Tuple<int, string[]> Read(string[] args)
        {
            int id;
            if (args.Length < 2 || args.Length > 1 + Keys.MaxServers || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out id)) return null;
            string[] addresses = args.Skip(1).ToArray();
            return addresses.All(Claims.IsRiot) ? Tuple.Create(id, addresses) : null;
        }

        protected override void OnStart(string[] args)
        {
            Claims.Clear();
            Tuple<int, string[]> wanted = Read(args);
            if (wanted == null) { ThreadPool.QueueUserWorkItem(o => Stop()); return; }
            relay = Process.GetProcessById(wanted.Item1);       // fails if it is already gone
            IntPtr hold = relay.Handle;                         // from here on Windows can't give its number to another program
            try { foreach (string a in wanted.Item2) Claims.Add(a); }
            catch (Win32Exception) { Claims.Clear(); throw; }
            new Thread(() => { relay.WaitForExit(); Stop(); }) { IsBackground = true }.Start();
        }

        protected override void OnStop() { Claims.Clear(); }
    }

    /// <summary>Puts the service into Windows, and removes it. Both run with permission, in a copy of this program that ends right after.</summary>
    public static class Setup
    {
        /// <summary>Changes when the service does, so that an old one is replaced.</summary>
        public const string Version = "1";

        static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PingShift"); } }
        static string Exe { get { return Path.Combine(Folder, "PingShift.exe"); } }

        /// <summary>
        /// The program is copied to a folder that only administrators can change, because the service runs with full rights.
        /// It only runs while the relay is on: this user may start and stop it, and Windows never starts it by itself.
        /// </summary>
        public static int Install(string user)
        {
            string sid = new SecurityIdentifier(user).Value;    // refuses anything that isn't one
            Remove();
            Directory.CreateDirectory(Folder);
            File.Copy(System.Reflection.Assembly.GetExecutingAssembly().Location, Exe, true);
            foreach (string step in Steps(Exe, sid)) { int code = Sc(step); if (code != 0) return code; }
            return 0;
        }

        /// <summary>What sc.exe is asked to do, in this order.</summary>
        public static string[] Steps(string exe, string sid)
        {
            return new[]
            {
                "create " + ClaimService.Name + " binPath= \"\\\"" + exe + "\\\" --service\" start= demand DisplayName= PingShift",
                "description " + ClaimService.Name + " \"Sends League's match traffic through your own relay while PingShift is on.\"",
                "failure " + ClaimService.Name + " reset= 60 actions= restart/500",
                "sdset " + ClaimService.Name + " " + Rights(sid)
            };
        }

        /// <summary>Windows' usual rights for a service, and for this user the right to see, start and stop it. Nothing more.</summary>
        public static string Rights(string user)
        {
            return "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;LCRPWP;;;" + user + ")";
        }

        /// <summary>Removes the service and its copy of the program. The normal route is back whatever state it was in.</summary>
        public static int Remove()
        {
            if (Tunnel.ServiceExists)
            {
                using (var s = new ServiceController(ClaimService.Name))
                {
                    if (s.Status != ServiceControllerStatus.Stopped)
                    {
                        if (s.Status != ServiceControllerStatus.StopPending) s.Stop();
                        s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10));
                    }
                }
                int code = Sc("delete " + ClaimService.Name);
                if (code != 0) return code;
            }
            Claims.Clear();
            // The program can stay open for a moment after its service has stopped.
            for (int i = 0; File.Exists(Exe); i++)
            {
                try { File.Delete(Exe); }
                catch (UnauthorizedAccessException) { if (i == 20) throw; Thread.Sleep(250); }
                catch (IOException) { if (i == 20) throw; Thread.Sleep(250); }
            }
            if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
            return 0;
        }

        static int Sc(string arguments)
        {
            string sc = Path.Combine(Environment.SystemDirectory, "sc.exe");
            using (Process p = Process.Start(new ProcessStartInfo(sc, arguments) { UseShellExecute = false, CreateNoWindow = true }))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }
}
