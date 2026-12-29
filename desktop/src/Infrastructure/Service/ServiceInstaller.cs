using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using PingShift.Domain;
using PingShift.Infrastructure.Files;

namespace PingShift.Infrastructure.Service
{
    /// <summary>Puts the service into Windows, and removes it. Both run with permission, in a copy of this program that ends right after.</summary>
    public class ServiceInstaller
    {
        /// <summary>Changes when the service does, so that an old one is replaced.</summary>
        public const string Version = "1";

        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Product.Name);
        static readonly string Exe = Path.Combine(Folder, Product.Name + ".exe");
        readonly Claims claims;

        public ServiceInstaller(Claims claims) { this.claims = claims; }

        /// <summary>
        /// The program is copied to a folder that only administrators can change, because the service runs with full rights.
        /// It only runs while the relay is on: this user may start and stop it, and Windows never starts it by itself.
        /// </summary>
        public int Install(string user)
        {
            string sid = new SecurityIdentifier(user).Value;    // refuses anything that isn't one
            Remove();
            Directory.CreateDirectory(Folder);
            File.Copy(EmbeddedAssets.Program, Exe, true);
            return Steps(Exe, sid).Select(Sc).FirstOrDefault(code => code != 0);
        }

        /// <summary>What sc.exe is asked to do, in this order.</summary>
        public static string[] Steps(string exe, string sid)
        {
            return new[]
            {
                "create " + Product.Name + " binPath= \"\\\"" + exe + "\\\" " + CommandLine.Service + "\" start= demand DisplayName= " + Product.Name,
                "description " + Product.Name + " \"Sends League's match traffic through your own relay while " + Product.Name + " is on.\"",
                "failure " + Product.Name + " reset= 60 actions= restart/500",
                "sdset " + Product.Name + " " + Rights(sid)
            };
        }

        /// <summary>Windows' usual rights for a service, and for this user the right to see, start and stop it. Nothing more.</summary>
        public static string Rights(string user)
        {
            return "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)(A;;CCLCSWLOCRRC;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;LCRPWP;;;" + user + ")";
        }

        /// <summary>Removes the service and its copy of the program. The normal route is back whatever state it was in.</summary>
        public int Remove()
        {
            if (ServiceSwitch.Exists)
            {
                ServiceSwitch.Stop();
                int code = Sc("delete " + Product.Name);
                if (code != 0) return code;
            }
            claims.Clear();
            // The program can stay open for a moment after its service has stopped.
            for (int i = 0; i < 20 && File.Exists(Exe) && !SafeFiles.Try(() => File.Delete(Exe)); i++) Thread.Sleep(250);
            if (File.Exists(Exe)) File.Delete(Exe);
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
