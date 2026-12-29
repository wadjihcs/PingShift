using System;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using PingShift.Domain;

namespace PingShift.Infrastructure.Service
{
    /// <summary>Starts and stops PingShift's service.</summary>
    public static class ServiceSwitch
    {
        static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

        /// <summary>Whether Windows has the service.</summary>
        public static bool Exists
        {
            get
            {
                ServiceController[] all = ServiceController.GetServices();
                try { return all.Any(s => s.ServiceName == Product.Name); }
                finally { foreach (ServiceController s in all) s.Dispose(); }
            }
        }

        /// <summary>Stops it, and waits until it has. Fails if it isn't there, or if it takes too long.</summary>
        public static void Stop() { using (var s = new ServiceController(Product.Name)) Stop(s); }

        /// <summary>Stops it if it runs and starts it with these arguments. Returns whether it keeps running. Fails as Stop does.</summary>
        public static bool Restart(string[] arguments)
        {
            using (var s = new ServiceController(Product.Name))
            {
                Stop(s);
                s.Start(arguments);
                // A start that fails goes back to stopped, so waiting for "running" alone would take the whole time.
                for (int i = 0; i < 100 && (i == 0 || s.Status == ServiceControllerStatus.StartPending); i++) { Thread.Sleep(100); s.Refresh(); }
                return s.Status == ServiceControllerStatus.Running;
            }
        }

        static void Stop(ServiceController s)
        {
            if (s.Status != ServiceControllerStatus.Stopped && s.Status != ServiceControllerStatus.StopPending) s.Stop();
            s.WaitForStatus(ServiceControllerStatus.Stopped, Patience);
        }
    }
}
