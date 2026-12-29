using System;
using System.Security;
using Microsoft.Win32;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure
{
    /// <summary>The app's entry in this user's list of programs that Windows opens. It opens in the tray.</summary>
    public class AutoStart : IAutoStart
    {
        const string Place = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly string command;

        public AutoStart(string program) { command = "\"" + program + "\" " + CommandLine.Tray; }

        /// <summary>Setting it does nothing if Windows doesn't allow it.</summary>
        public bool On
        {
            get { using (RegistryKey run = Registry.CurrentUser.OpenSubKey(Place)) return run != null && run.GetValue(Product.Name) as string == command; }
            set
            {
                try
                {
                    using (RegistryKey run = Registry.CurrentUser.CreateSubKey(Place))
                        if (value) run.SetValue(Product.Name, command); else run.DeleteValue(Product.Name, false);
                }
                catch (UnauthorizedAccessException) { }
                catch (SecurityException) { }
            }
        }
    }
}
