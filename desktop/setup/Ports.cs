using System.Threading.Tasks;

namespace Skippr.Setup
{
    /// <summary>The app, if it is open at the moment.</summary>
    public interface IRunningApp
    {
        bool IsOpen { get; }
        /// <summary>Returns false if it is still open after that.</summary>
        Task<bool> Quit();
    }

    /// <summary>The app's Windows service, which the app itself installs when the relay is turned on for the first time.</summary>
    public interface IInstalledService
    {
        bool IsThere { get; }
        /// <summary>Asks the user for permission. Returns false if that didn't work.</summary>
        Task<bool> Remove();
    }
}
