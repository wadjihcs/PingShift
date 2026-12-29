using System;
using System.Security;
using Microsoft.Win32;
using Skippr.Domain;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure
{
    /// <summary>The app's entry in this user's list of programs that Windows opens. It opens in the tray.</summary>
    public class AutoStart : IAutoStart
    {
        const string List = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly string command, list;

        public AutoStart(string program, string list = List)
        {
            command = "\"" + program + "\" " + CommandLine.Tray;
            this.list = list;
        }

        /// <summary>Setting it does nothing if Windows doesn't allow it.</summary>
        public bool On
        {
            get { using (RegistryKey run = Registry.CurrentUser.OpenSubKey(list)) return run != null && run.GetValue(Product.Name) as string == command; }
            set { Change(run => { if (value) run.SetValue(Product.Name, command); else run.DeleteValue(Product.Name, false); }); }
        }

        /// <summary>If there is an entry with the app's former name, or for a copy in another folder, it opens this copy from now on.</summary>
        public void CarryOver()
        {
            Change(run =>
            {
                if (run.GetValue(Product.Name) == null && run.GetValue(Product.FormerName) == null) return;
                run.SetValue(Product.Name, command);
                run.DeleteValue(Product.FormerName, false);
            });
        }

        void Change(Action<RegistryKey> step)
        {
            try { using (RegistryKey run = Registry.CurrentUser.CreateSubKey(list)) step(run); }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
        }
    }
}
