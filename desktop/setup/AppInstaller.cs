using System;
using System.IO;
using System.Threading.Tasks;
using Skippr.Infrastructure.Files;
using Skippr.UseCases.Ports;

namespace Skippr.Setup
{
    /// <summary>Installs, updates and removes the app. Every step returns what went wrong, in words for the user, or null.</summary>
    public class AppInstaller
    {
        readonly Places places;
        readonly Payload payload;
        readonly ILeague league;
        readonly IRunningApp running;
        readonly IInstalledService service;
        readonly IAutoStart autoStart;

        public AppInstaller(Places places, Payload payload, ILeague league, IRunningApp running, IInstalledService service, IAutoStart autoStart)
        {
            this.places = places;
            this.payload = payload;
            this.league = league;
            this.running = running;
            this.service = service;
            this.autoStart = autoStart;
        }

        public bool IsInstalled { get { return File.Exists(places.App); } }

        /// <summary>Whether this PC still needs a key from the server's owner. A key it made itself would mean nothing to that server.</summary>
        public bool NeedsKey { get { return payload.HasServer && !KeyFile.Exists(DataFolder.Find(places.Data)); } }

        /// <summary>key: the text from the server's owner. It only counts if this PC needs one.</summary>
        public async Task<string> Install(string key)
        {
            bool known = !NeedsKey;
            string wrong = known ? null : await Step(() => known = KeyFile.Take(DataFolder.Find(places.Data), key));
            if (!known) return wrong ?? "That isn't a key. Copy the whole text you got, from the first line to the last.";
            return await MakeRoom() ?? await Step(() =>
            {
                long size = payload.WriteTo(places.Program);
                // Older versions brought their own fonts. If one of them can't be deleted, it does no harm.
                string fonts = Path.Combine(places.Program, "fonts");
                if (Directory.Exists(fonts)) SafeFiles.Try(() => Directory.Delete(fonts, true));
                SafeFiles.Insist(() => File.Copy(EmbeddedAssets.Program, places.Setup, true));
                foreach (string shortcut in places.Shortcuts) Shortcut.Make(shortcut, places.App);
                AppList.Enter(places, size + new FileInfo(places.Setup).Length);
            });
        }

        /// <summary>forget: also deletes the key and the settings.</summary>
        public async Task<string> Remove(bool forget)
        {
            string problem = await MakeRoom();
            if (problem != null) return problem;
            if (service.IsThere && !await service.Remove()) return "You didn't say yes to Windows, so Skippr is still installed. Try again.";
            return await Step(() =>
            {
                autoStart.On = false;
                foreach (string shortcut in places.Shortcuts) if (File.Exists(shortcut)) File.Delete(shortcut);
                if (Directory.Exists(places.Program)) SafeFiles.Insist(() => Directory.Delete(places.Program, true));
                string data = DataFolder.Find(places.Data);
                if (forget && Directory.Exists(data)) Directory.Delete(data, true);
                AppList.Leave(places);                      // last, so that a removal that fails can be started again
            });
        }

        // The app has to be closed, which would cut off a match that runs through it.
        async Task<string> MakeRoom()
        {
            if (league.InMatch) return "You are in a match. Finish it first, then try again.";
            return !running.IsOpen || await running.Quit() ? null : "Skippr is still open. Right-click its icon next to the clock, choose Quit, then try again.";
        }

        static Task<string> Step(Action step)
        {
            return Task.Run(() => SafeFiles.Try(() =>
            {
                step();
                return null;
            }, e => "Windows didn't allow it: " + e.Message));
        }
    }
}
