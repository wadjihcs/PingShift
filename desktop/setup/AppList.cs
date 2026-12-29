using System.Reflection;
using Microsoft.Win32;
using Skippr.Domain;
using Skippr.Infrastructure;

namespace Skippr.Setup
{
    /// <summary>The app's entry in Windows' settings, under Installed apps.</summary>
    static class AppList
    {
        public static void Enter(Places places, long size)
        {
            using (RegistryKey entry = Registry.CurrentUser.CreateSubKey(places.Apps + "\\" + Product.Name))
            {
                entry.SetValue("DisplayName", Product.Name);
                entry.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                entry.SetValue("DisplayIcon", places.App);
                entry.SetValue("Publisher", Product.Name);
                entry.SetValue("InstallLocation", places.Program);
                entry.SetValue("UninstallString", "\"" + places.Setup + "\" " + CommandLine.Remove);
                entry.SetValue("EstimatedSize", (int)(size / 1024));
                entry.SetValue("NoModify", 1);
                entry.SetValue("NoRepair", 1);
            }
        }

        public static void Leave(Places places) { Registry.CurrentUser.DeleteSubKeyTree(places.Apps + "\\" + Product.Name, false); }
    }
}
