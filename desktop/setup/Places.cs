using System;
using System.IO;
using Skippr.Domain;
using Skippr.Infrastructure.Updates;

namespace Skippr.Setup
{
    /// <summary>Where everything goes. All of it belongs to this user alone, so installing needs no permission.</summary>
    public class Places
    {
        /// <summary>The folder with the app in it.</summary>
        public string Program;
        /// <summary>The folder that holds the folder with the key and the settings.</summary>
        public string Data;
        public string[] Shortcuts;
        /// <summary>The place in Windows' registry with this user's installed apps.</summary>
        public string Apps;

        public string App { get { return Path.Combine(Program, Product.Name + ".exe"); } }

        /// <summary>The installer's own copy, which Windows starts to remove the app.</summary>
        public string Setup { get { return SetupProgram.In(Program); } }

        public static Places OfThisUser()
        {
            Func<Environment.SpecialFolder, string> folder = Environment.GetFolderPath;
            string data = folder(Environment.SpecialFolder.LocalApplicationData), shortcut = Product.Name + ".lnk";
            return new Places
            {
                Program = Path.Combine(data, "Programs", Product.Name),
                Data = data,
                Shortcuts = new[] { Path.Combine(folder(Environment.SpecialFolder.DesktopDirectory), shortcut), Path.Combine(folder(Environment.SpecialFolder.Programs), shortcut) },
                Apps = @"Software\Microsoft\Windows\CurrentVersion\Uninstall"
            };
        }
    }
}
