using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.League;
using Skippr.Infrastructure.Service;
using Skippr.Presentation;

namespace Skippr.Setup
{
    /// <summary>Skippr-Setup.exe: one file that installs, updates and removes the app.</summary>
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Places places = Places.OfThisUser();
            string own = EmbeddedAssets.Program, temporary = Path.Combine(Path.GetTempPath(), Product.Name + "-Setup");
            Directory.CreateDirectory(temporary);
            if (string.Equals(own, places.Setup, StringComparison.OrdinalIgnoreCase))
            {
                // A program can't delete or replace its own file, so a copy elsewhere does the work.
                string copy = Path.Combine(temporary, Path.GetFileName(own));
                SafeFiles.Try(() => File.Copy(own, copy, true));
                Process.Start(copy, string.Join(" ", args));
                return;
            }
            var windows = new Application();
            SetupWindow window = Compose(places, temporary);
            if (args.Contains(CommandLine.Remove)) window.AskToRemove();
            windows.Run(window.Window);
        }

        static SetupWindow Compose(Places places, string temporary)
        {
            var assets = new EmbeddedAssets();
            var payload = new Payload(assets);
            SafeFiles.Try(() => payload.WriteTo(temporary, "fonts/"));     // without them it uses Windows' own font
            var riot = new Networks(assets.Lines("riot.txt"));
            var tunnel = new ServiceTunnel(new Claims(riot), new PreferencesFile(DataFolder.Find()), places.App);
            var installer = new AppInstaller(places, payload, new LeaguePrograms(), new RunningApp(), new InstalledService(tunnel), new AutoStart(places.App));
            return new SetupWindow(new Theme(assets, temporary), installer, () => Process.Start(places.App));
        }
    }
}
