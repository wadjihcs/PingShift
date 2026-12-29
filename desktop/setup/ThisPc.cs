using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Service;

namespace Skippr.Setup
{
    public class RunningApp : IRunningApp
    {
        public bool IsOpen { get { return SingleInstance.Runs(); } }
        public Task<bool> Quit() { return Task.Run(() => SingleInstance.Quit()); }
    }

    public class InstalledService : IInstalledService
    {
        readonly ServiceTunnel tunnel;

        public InstalledService(ServiceTunnel tunnel) { this.tunnel = tunnel; }

        public bool IsThere { get { return ServiceSwitch.Exists(Product.Name) || ServiceSwitch.Exists(Product.FormerName); } }
        public Task<bool> Remove() { return tunnel.Remove(); }
    }
}
