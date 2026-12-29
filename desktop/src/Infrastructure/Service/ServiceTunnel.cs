using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading.Tasks;
using Skippr.Infrastructure.Files;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Service
{
    /// <summary>
    /// Switches Skippr's Windows service, which leads the match's traffic to pathrelay. Windows asks for permission once, to
    /// install it. After that this user may start and stop it, so turning it on and off asks nothing.
    /// </summary>
    public class ServiceTunnel : ITunnel
    {
        readonly Claims claims;
        readonly PreferencesFile preferences;
        readonly string program;

        /// <summary>program: the app's own file, which installs and removes the service.</summary>
        public ServiceTunnel(Claims claims, PreferencesFile preferences, string program)
        {
            this.claims = claims;
            this.preferences = preferences;
            this.program = program;
        }

        public bool IsUp { get { return claims.Now.Count > 0; } }
        public bool Installed { get { return preferences.Installed == ServiceInstaller.Version; } }

        public Task<bool> On(int relay, string[] matchServers) { return Task.Run(() => Restart(new ServiceOrder(relay, matchServers).Arguments)); }

        public Task<bool> Off()
        {
            return Task.Run(() =>
            {
                Calmly(() => { ServiceSwitch.Stop(); return true; });
                // If the service was killed, its addresses are still here. A start without arguments clears them.
                if (IsUp) Restart(new string[0]);
                return !IsUp;
            });
        }

        public async Task<Installation> Install()
        {
            int? code = await Elevated(CommandLine.Install + " " + User());
            if (code != 0) return code == null ? Installation.Refused : Installation.Failed;
            preferences.Installed = ServiceInstaller.Version;
            return Installation.Done;
        }

        public async Task<bool> Remove()
        {
            int? code = await Elevated(CommandLine.Uninstall);
            if (code != null) preferences.Installed = "";   // it has to be installed again, unless the user said no to the prompt
            return code == 0;
        }

        static bool Restart(string[] arguments) { return Calmly(() => ServiceSwitch.Restart(arguments)); }

        static bool Calmly(Func<bool> step)
        {
            try { return step(); }
            catch (InvalidOperationException) { return false; }     // not installed, no right to, or it stopped in between
            catch (System.ServiceProcess.TimeoutException) { return false; }
        }

        static string User() { using (WindowsIdentity me = WindowsIdentity.GetCurrent()) return me.User.Value; }

        // Runs the program with permission. Returns its exit code, or null if the user says no to the prompt.
        Task<int?> Elevated(string arguments)
        {
            return Task.Run(() =>
            {
                try
                {
                    var start = new ProcessStartInfo(program, arguments) { UseShellExecute = true, Verb = "runas" };
                    using (Process p = Process.Start(start)) return p.WaitForExit(60000) ? (int?)p.ExitCode : -1;
                }
                catch (Win32Exception) { return (int?)null; }
            });
        }
    }
}
