using System;
using System.Globalization;
using System.IO;
using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure.Files
{
    /// <summary>settings.txt, in the app's own data folder.</summary>
    public class PreferencesFile : IPreferences
    {
        readonly string file;
        string installed = "";
        bool tray = true, notify = true;
        double normal;

        /// <summary>Outside the app's folder, so that neither the address nor the keys end up on GitHub.</summary>
        public static string DefaultFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Product.Name); } }

        public PreferencesFile(string folder)
        {
            file = Path.Combine(folder, "settings.txt");
            ValueFile saved = SafeFiles.Try(() => ValueFile.Read(file), (ValueFile)null);
            if (saved == null) return;                      // the defaults are fine
            installed = saved["installed"];
            tray = saved["tray"] != "no";
            notify = saved["notify"] != "no";
            double.TryParse(saved["normal"], NumberStyles.Float, CultureInfo.InvariantCulture, out normal);
        }

        /// <summary>Which version of the service is installed in Windows, or empty.</summary>
        public string Installed { get { return installed; } set { installed = value; Save(); } }
        public bool Tray { get { return tray; } set { tray = value; Save(); } }
        public bool Notify { get { return notify; } set { notify = value; Save(); } }
        public double Normal { get { return normal; } set { normal = value; Save(); } }

        // If it can't be saved, the choice still counts until the app closes.
        void Save()
        {
            SafeFiles.Try(() => File.WriteAllLines(file, new[] { "installed=" + installed, "tray=" + Word(tray), "notify=" + Word(notify), "normal=" + normal.ToString("0.0", CultureInfo.InvariantCulture) }));
        }

        static string Word(bool on) { return on ? "yes" : "no"; }
    }
}
