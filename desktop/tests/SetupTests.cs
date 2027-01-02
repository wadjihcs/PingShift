using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Files;
using Skippr.Presentation;
using Skippr.Setup;

namespace Skippr.Tests
{
    class FakeApp : IRunningApp
    {
        public bool Stays;
        public bool IsOpen { get; set; }

        public Task<bool> Quit()
        {
            IsOpen = Stays;
            return Task.FromResult(!IsOpen);
        }
    }

    class FakeService : IInstalledService
    {
        public bool Allowed = true;
        public bool IsThere { get; set; }

        public Task<bool> Remove()
        {
            if (Allowed) IsThere = false;
            return Task.FromResult(Allowed);
        }
    }

    /// <summary>The real installer with a folder and a place in the registry of its own.</summary>
    class NewPc : IDisposable
    {
        public const string Key = "number=3\r\nshared=AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=\r\n";
        const string List = @"Software\SkipprSetupTest";
        public readonly Places Places;
        public readonly FakeLeague League = new FakeLeague();
        public readonly FakeApp App = new FakeApp();
        public readonly FakeService Service = new FakeService();
        public readonly FakeAutoStart AutoStart = new FakeAutoStart();
        public readonly AppInstaller Installer;

        public NewPc(string name)
        {
            string folder = Path.Combine(Run.Folder, name);
            Places = new Places { Program = Path.Combine(folder, "programs", "Skippr"), Data = folder, Apps = List + name, Shortcuts = new[] { Path.Combine(folder, "desktop", "Skippr.lnk"), Path.Combine(folder, "start", "Skippr.lnk") } };
            Installer = new AppInstaller(Places, new Payload(new EmbeddedAssets()), League, App, Service, AutoStart);
        }

        public string Data { get { return Path.Combine(Places.Data, Product.Name); } }

        public string Listed(string value) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Places.Apps + "\\Skippr")) return k == null ? null : (string)k.GetValue(value); }

        public void Dispose() { Registry.CurrentUser.DeleteSubKeyTree(Places.Apps, false); }
    }
}

namespace Skippr.Tests.Fast
{
    public static class SetupTests
    {
        static bool SameFile(string a, string b) { return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b)); }

        public static async Task ItInstallsUpdatesAndRemoves()
        {
            using (var pc = new NewPc("whole"))
            {
                Expect.True(pc.Installer.NeedsKey && !pc.Installer.IsInstalled, "a new PC");
                Expect.True((await pc.Installer.Install("no key")).StartsWith("That isn't a key.") && !Directory.Exists(pc.Places.Program), "without a key nothing happens");
                Expect.Same(null, await pc.Installer.Install(NewPc.Key));
                Expect.True(pc.Installer.IsInstalled && !pc.Installer.NeedsKey, "installed, with its key");
                foreach (string file in new[] { "Skippr.exe", "pathrelay.exe" }) Expect.True(SameFile(Path.Combine(Run.App, file), Path.Combine(pc.Places.Program, file)), file + " is complete");
                Expect.Same("203.0.113.7", ServerFile.Read(pc.Places.Program).EndPoint.Split(':')[0], "the server travels along");
                Expect.True(SameFile(EmbeddedAssets.Program, pc.Places.Setup), "the installer stays, for removing it");
                Expect.SameList(new[] { pc.Places.App, pc.Places.App }, pc.Places.Shortcuts.Select(Shortcut.Target), "where the shortcuts lead");
                Expect.Same("Skippr | \"" + pc.Places.Setup + "\" --remove", pc.Listed("DisplayName") + " | " + pc.Listed("UninstallString"));
                Expect.Same(3, new KeyFile(pc.Data).Number, "this PC's place on the server");

                new PreferencesFile(pc.Data).Normal = 43;
                File.WriteAllText(pc.Places.App, "an old version");
                string fonts = Directory.CreateDirectory(Path.Combine(pc.Places.Program, "fonts")).FullName;
                File.WriteAllText(Path.Combine(fonts, "old.ttf"), "an old font");
                pc.App.IsOpen = pc.AutoStart.On = pc.Service.IsThere = true;
                using (File.OpenRead(Path.Combine(fonts, "old.ttf"))) Expect.Same(null, await pc.Installer.Install(""), "an old font that is still open");
                Expect.Same(null, await pc.Installer.Install(""));
                Expect.True(!Directory.Exists(fonts), "the old fonts are gone");
                Expect.True(!pc.App.IsOpen && SameFile(Path.Combine(Run.App, "Skippr.exe"), pc.Places.App), "an update closes the app and replaces it");
                Expect.True(new PreferencesFile(pc.Data).Normal == 43 && new KeyFile(pc.Data).Number == 3 && pc.AutoStart.On && pc.Service.IsThere, "and leaves the rest alone");

                pc.Service.Allowed = false;
                Expect.True((await pc.Installer.Remove(false)).StartsWith("You didn't say yes to Windows") && pc.Installer.IsInstalled && pc.Listed("DisplayName") != null, "saying no to Windows keeps it");
                pc.Service.Allowed = true;
                Expect.Same(null, await pc.Installer.Remove(false));
                Expect.True(!Directory.Exists(pc.Places.Program) && !pc.Places.Shortcuts.Any(File.Exists) && pc.Listed("DisplayName") == null && !pc.AutoStart.On && !pc.Service.IsThere, "nothing of the app is left");
                Expect.True(!pc.Installer.NeedsKey, "the key is still there");

                Expect.Same(null, await pc.Installer.Install(""));
                Expect.Same(null, await pc.Installer.Remove(true));
                Expect.True(!Directory.Exists(pc.Data) && pc.Installer.NeedsKey, "and now the key is gone too");
            }
        }

        public static async Task ItNeverCutsOffAMatch()
        {
            using (var pc = new NewPc("busy"))
            {
                pc.App.IsOpen = pc.League.InMatch = true;
                foreach (string answer in new[] { await pc.Installer.Install(NewPc.Key), await pc.Installer.Remove(false) }) Expect.Same("You are in a match. Finish it first, then try again.", answer);
                Expect.True(pc.App.IsOpen, "the app was left alone");
                pc.League.InMatch = false;
                pc.App.Stays = true;
                Expect.True((await pc.Installer.Install(NewPc.Key)).StartsWith("Skippr is still open."), "an app that stays open");
                Expect.True(!pc.Installer.IsInstalled, "nothing was installed");
            }
        }

        public static void TheRunningAppIsReached()
        {
            const string name = "SkipprInstanceTest";
            Expect.True(!SingleInstance.Runs(name) && SingleInstance.Quit(name), "nothing runs");
            int shown = 0;
            var first = new SingleInstance(name);
            first.Listen(() => Interlocked.Increment(ref shown), first.Dispose);
            using (var second = new SingleInstance(name))
            {
                Expect.True(first.First && !second.First, "only one is the first");
                second.Show();
                Expect.Soon(() => shown == 1, 3, "the first one opens its window");
            }
            Expect.True(SingleInstance.Runs(name) && SingleInstance.Quit(name) && !SingleInstance.Runs(name), "it quits when asked");
            using (new Mutex(true, name + ".SingleInstance")) Expect.True(SingleInstance.Runs(name) && !SingleInstance.Quit(name), "an older version doesn't know the wish");
        }
    }
}

namespace Skippr.Tests.Window
{
    public static class SetupWindowTests
    {
        static T Part<T>(FrameworkElement inside, string name) where T : FrameworkElement { return Screen.All<T>(inside).Single(e => e.Name == name); }

        public static void ItReallyOpens()
        {
            using (var pc = new NewPc("opens"))
            {
                System.Windows.Window w = new SetupWindow(Screen.Theme, pc.Installer, () => { }).Window;
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Left = -9000;
                w.ShowActivated = false;
                w.Show();
                Screen.Pass(0.2);
                Expect.True(w.IsVisible && w.ActualHeight > 400, "it is open");
                w.Close();
            }
        }

        public static void ItLeadsThroughInstallingAndRemoving()
        {
            Theme theme = Screen.Theme;
            using (var pc = new NewPc("window"))
            {
                int opened = 0;
                Func<SetupWindow> make = () => new SetupWindow(theme, pc.Installer, () => opened++);
                SetupWindow window = make();
                Border inside = Screen.Inside(window.Window);
                Action<string> shoot = name => Screen.Shoot("setup-" + name, inside, window.Window.Width, double.PositiveInfinity);
                Func<string> says = () => Part<TextBlock>(inside, "Heading").Text;
                Action<string, string> press = (button, then) =>
                {
                    Part<Button>(inside, button).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    Screen.Wait(Until(() => says() == then || Part<DockPanel>(inside, "ProblemPart").IsVisibleIn()));
                };

                Expect.Same("Install Skippr", says());
                shoot("1-install");
                Part<TextBox>(inside, "Key").Text = "hello";
                press("Main", "-");
                Expect.True(Part<TextBlock>(inside, "Problem").Text.StartsWith("That isn't a key."), "a wrong key is explained");
                shoot("2-wrong-key");
                Part<TextBox>(inside, "Key").Text = NewPc.Key;
                press("Main", "Skippr is installed");
                Expect.Same("Skippr is installed", says());
                Screen.Pass(0.8);
                shoot("3-installed");

                window = make();
                inside = Screen.Inside(window.Window);
                Expect.Same("Skippr is already installed", says());
                Expect.True(!Part<StackPanel>(inside, "KeyPart").IsVisibleIn(), "it has its key");
                shoot("4-again");
                press("Main", "Skippr is updated");
                Expect.Same("Skippr is updated", says());
                Screen.Pass(0.8);
                shoot("5-updated");

                window = make();
                inside = Screen.Inside(window.Window);
                press("Second", "Remove Skippr?");
                shoot("6-remove");
                press("Second", "Skippr is removed");
                Expect.Same("Skippr is removed", says());
                Expect.True(!pc.Installer.IsInstalled && !pc.Installer.NeedsKey && opened == 0, "it is gone, but not its key");
                shoot("7-removed");

                // Whoever wants the key gone too is asked once more, because it is hard to get back.
                foreach (bool delete in new[] { false, true })
                {
                    Screen.Wait(pc.Installer.Install(""));
                    window = make();
                    inside = Screen.Inside(window.Window);
                    window.AskToRemove();
                    Part<CheckBox>(inside, "Forget").IsChecked = true;
                    press("Second", "Delete your key too?");
                    Expect.Same("Delete your key too?", says());
                    Expect.True(pc.Installer.IsInstalled, "nothing has happened yet");
                    if (delete) shoot("8-delete-key");
                    press(delete ? "Second" : "Main", "Skippr is removed");
                    Expect.Same(delete, pc.Installer.NeedsKey, "the key is gone");
                    Expect.Same(delete ? "Your key and your settings are gone too" : "Your key and your settings are still here, in case you install it again", Part<TextBlock>(inside, "Text").Text);
                }
            }
        }

        static bool IsVisibleIn(this FrameworkElement part) { return part.Visibility == Visibility.Visible; }

        static async Task Until(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) await Task.Delay(25); }
    }
}
