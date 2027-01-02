using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Updates
{
    /// <summary>
    /// The installer: as a new version from GitHub, and as the copy that lies next to the app. The one from GitHub is public, so it brings
    /// no server's address. The address that is there already stays.
    /// </summary>
    public class SetupProgram : ISetup
    {
        public const string Address = "https://github.com/wadjihcs/Skippr/releases/download";
        const string FileName = Product.Name + "-Update.exe";
        readonly string address, app, file;
        readonly Action<string, string> start;

        /// <summary>app: the app's folder. folder: where an update waits. start: starts a program with these words.</summary>
        public SetupProgram(string address, string app, string folder, Action<string, string> start)
        {
            this.address = address;
            this.app = app;
            this.start = start;
            file = Path.Combine(folder, FileName);
        }

        public static SetupProgram For(string app) { return new SetupProgram(Address, app, Path.Combine(Path.GetTempPath(), Product.Name + "-Update"), (program, words) => Process.Start(program, words)); }

        /// <summary>The installer's copy in the app's folder.</summary>
        public static string In(string app) { return Path.Combine(app, Product.Name + "-Setup.exe"); }

        public Task<bool> Fetch(Notice notice)
        {
            return Task.Run(() =>
            {
                if (IsThere(notice)) return true;
                byte[] got = Download.Get(address + "/v" + notice.Newest + "/" + FileName, notice.Size);
                return got != null && Seal.Fits(got, notice) && SafeFiles.Try(() =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, got);
                });
            });
        }

        // The file may have waited for days, so it is checked again right before it starts.
        public bool Update(Notice notice) { return IsThere(notice) && Start(file, CommandLine.Update); }

        public void Remove() { Start(In(app), CommandLine.Remove); }

        bool IsThere(Notice notice) { return SafeFiles.Try(() => File.Exists(file) && Seal.Fits(File.ReadAllBytes(file), notice), false); }

        bool Start(string program, string words)
        {
            try
            {
                start(program, words);
                return true;
            }
            catch (Win32Exception) { return false; }        // Windows or a virus scanner said no, or the file is gone
        }
    }
}
