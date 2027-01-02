using System.Reflection;
using Microsoft.Win32;

namespace Skippr.Infrastructure
{
    /// <summary>What runs here.</summary>
    public static class Versions
    {
        /// <summary>This program's version, such as 0.6.0.</summary>
        public static string App { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        /// <summary>Windows' build number. Windows 11 begins at 22000. The usual way to ask for it gives old numbers to programs that don't say which Windows they know.</summary>
        public static string Windows { get { return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild", null) as string ?? "unknown"; } }
    }
}
