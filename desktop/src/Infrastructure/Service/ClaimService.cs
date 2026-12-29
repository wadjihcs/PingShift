using System;
using System.ComponentModel;
using System.Diagnostics;
using System.ServiceProcess;
using System.Threading;
using PingShift.Domain;

namespace PingShift.Infrastructure.Service
{
    /// <summary>
    /// PingShift's own Windows service. While the relay is on, it gives this PC the addresses of Riot's match servers, so that Windows
    /// hands the game's packets to pathrelay. It holds them only as long as pathrelay runs. pathrelay ends when the server goes silent,
    /// so a dead server, a crash or a killed app all bring the normal route back. Started with nothing, it only tidies up: that is what
    /// Windows does after the service itself crashed.
    /// </summary>
    public class ClaimService : ServiceBase
    {
        readonly Networks riot;
        readonly Claims claims;
        Process relay;

        public ClaimService(Networks riot, Claims claims)
        {
            this.riot = riot;
            this.claims = claims;
            ServiceName = Product.Name;
        }

        protected override void OnStart(string[] args)
        {
            claims.Clear();
            ServiceOrder order = ServiceOrder.Parse(args, riot);
            if (order == null) { ThreadPool.QueueUserWorkItem(o => Stop()); return; }
            relay = Process.GetProcessById(order.Relay);        // fails if it is already gone
            IntPtr hold = relay.Handle;                         // from here on Windows can't give its number to another program
            try { foreach (string a in order.Addresses) claims.Add(a); }
            catch (Win32Exception) { claims.Clear(); throw; }
            new Thread(() => { relay.WaitForExit(); Stop(); }) { IsBackground = true }.Start();
        }

        protected override void OnStop() { claims.Clear(); }
    }
}
