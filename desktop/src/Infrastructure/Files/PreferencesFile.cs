using System;
using System.Globalization;
using System.IO;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Files
{
    /// <summary>settings.txt, in the app's own data folder.</summary>
    public class PreferencesFile : IPreferences
    {
        const string Time = "yyyy-MM-ddTHH:mm:ssZ";
        readonly string file;
        string installed = "";
        bool tray = true, notify = true, greeted;
        double normal;
        int evenings;
        DateTime? lastLook;

        public PreferencesFile(string folder)
        {
            file = Path.Combine(folder, "settings.txt");
            ValueFile saved = SafeFiles.Try(() => ValueFile.Read(file), (ValueFile)null);
            if (saved == null) return;                      // the defaults are fine
            installed = saved["installed"];
            tray = saved["tray"] != "no";
            notify = saved["notify"] != "no";
            greeted = saved["greeted"] == "yes";
            double.TryParse(saved["normal"], NumberStyles.Float, CultureInfo.InvariantCulture, out normal);
            int.TryParse(saved["evenings"], out evenings);
            DateTime looked;
            if (DateTime.TryParseExact(saved["looked"], Time, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out looked)) lastLook = looked;
        }

        /// <summary>Which version of the service is installed in Windows, or empty.</summary>
        public string Installed { get { return installed; } set { installed = value; Save(); } }
        public bool Tray { get { return tray; } set { tray = value; Save(); } }
        public bool Notify { get { return notify; } set { notify = value; Save(); } }
        public double Normal { get { return normal; } set { normal = value; Save(); } }
        public bool Greeted { get { return greeted; } set { greeted = value; Save(); } }
        public int Evenings { get { return evenings; } set { evenings = value; Save(); } }
        public DateTime? LastLook { get { return lastLook; } set { lastLook = value; Save(); } }

        // If it can't be saved, the choice still counts until the app closes.
        void Save()
        {
            SafeFiles.Try(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, new[]
                {
                    "installed=" + installed, "tray=" + Word(tray), "notify=" + Word(notify), "normal=" + normal.ToString("0.0", CultureInfo.InvariantCulture), "greeted=" + Word(greeted), "evenings=" + evenings,
                    "looked=" + (lastLook == null ? "" : lastLook.Value.ToString(Time, CultureInfo.InvariantCulture))
                });
            });
        }

        static string Word(bool on) { return on ? "yes" : "no"; }
    }
}
