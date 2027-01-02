using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Windows;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.Service;
using Skippr.Presentation.Shell;

namespace Skippr
{
    /// <summary>
    /// Where the program starts. The same file is the app, the Windows service and the tool that installs that service: the first
    /// word it is started with decides.
    /// </summary>
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string command = args.FirstOrDefault() ?? "", value = args.Length == 2 ? args[1] : null;
            if (command == CommandLine.Service) ServiceBase.Run(Composition.Service());
            else if (command == CommandLine.Install && value != null) Environment.ExitCode = Quietly(() => Composition.Installer().Install(value));
            else if (command == CommandLine.Uninstall) Environment.ExitCode = Quietly(() => Composition.Installer().Remove());
            else if (command == CommandLine.ServerSetup && value != null) Environment.ExitCode = WriteScript(value, true);
            else if (command == CommandLine.ServerUpdate && value != null) Environment.ExitCode = WriteScript(value, false);
            else ShowApp(args.Contains(CommandLine.Tray));
        }

        // Runs a step that has no window of its own. The app that asked for it says what went wrong.
        static int Quietly(Func<int> step)
        {
            try { return step(); }
            catch (Exception e)                         // the last stop before Windows' own crash window
            {
                Trace.WriteLine(e);
                return 1;
            }
        }

        // For whoever runs the server: writes the text that sets it up, which holds this PC's key, or the text that updates it,
        // which holds none.
        static int WriteScript(string file, bool withKey)
        {
            var key = new KeyFile(DataFolder.Find(), withKey);
            if (key.Error != null && (withKey || !key.Missing)) return 1;
            bool owner = key.Number == 0;
            File.WriteAllText(file, owner ? new ServerScript(new EmbeddedAssets()).For(withKey ? key.Key : "", ServerFile.Read(AppDomain.CurrentDomain.BaseDirectory).Detour)
                : "This PC joined someone else's server. The text for a server comes from the PC that made it.");
            return owner ? 0 : 1;
        }

        static void ShowApp(bool inTray)
        {
            using (var one = new SingleInstance())
            {
                if (!one.First) { one.Show(); return; }
                var windows = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                new AutoStart(EmbeddedAssets.Program).CarryOver();
                DesktopApp app = Composition.App(AppDomain.CurrentDomain.BaseDirectory, DataFolder.Find());
                windows.SessionEnding += (o, e) => app.Leave();
                Action quit = () =>
                {
                    app.Leave();
                    windows.Shutdown();
                };
                one.Listen(() => windows.Dispatcher.BeginInvoke((Action)app.Open), () => windows.Dispatcher.BeginInvoke(quit));
                windows.Startup += (o, e) =>
                {
                    app.Run();
                    if (!inTray) app.Open();
                };
                windows.Run();
                app.Leave();
            }
        }
    }
}
