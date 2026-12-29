using System.IO;
using System.Windows;
using PingShift.Domain;
using PingShift.Infrastructure;
using PingShift.Infrastructure.Files;
using PingShift.Infrastructure.Games;
using PingShift.Infrastructure.League;
using PingShift.Infrastructure.Network;
using PingShift.Infrastructure.Relay;
using PingShift.Infrastructure.Service;
using PingShift.Presentation;
using PingShift.Presentation.Dashboard;
using PingShift.Presentation.Pages;
using PingShift.Presentation.Shell;
using PingShift.Presentation.Tray;
using PingShift.UseCases;

namespace PingShift
{
    /// <summary>The only place that knows every class. It decides which ones work together.</summary>
    public static class Composition
    {
        /// <summary>What Riot Games announces to the internet. pathrelay's server reads the same file.</summary>
        public static Networks Riot() { return new Networks(new EmbeddedAssets().Lines("riot.txt")); }

        public static ClaimService Service()
        {
            Networks riot = Riot();
            return new ClaimService(riot, new Claims(riot));
        }

        public static ServiceInstaller Installer() { return new ServiceInstaller(new Claims(Riot())); }

        /// <summary>app: where pathrelay.exe, server.txt and the fonts are. data: where the key and the settings are kept.</summary>
        public static DesktopApp App(string app, string data)
        {
            var assets = new EmbeddedAssets();
            var clock = new SystemClock();
            Networks riot = Riot();
            var preferences = new PreferencesFile(data);
            var key = new KeyFile(data);
            var league = new LeaguePrograms();
            var log = new LeagueLog(riot, LeagueLog.FindFolder());
            var relay = new RelayProcess(Path.Combine(app, "pathrelay.exe"), key.RelayFile);

            var theme = new Theme(assets, app);
            var prompt = new Prompt();
            var toasts = new Toasts(theme, league);

            var servers = new MatchServers(riot);
            var connection = new RelayConnection(relay, new ServiceTunnel(new Claims(riot), preferences), clock, servers, new Access(ServerFile.Read(app), key.Error));
            var relaySwitch = new RelaySwitch(connection, league, new OtherTunnels(), prompt, toasts, clock);
            var overview = new Overview(connection, relaySwitch, log, league, servers, new NormalRoute(preferences), new Announcer(league, preferences, toasts), clock);

            var dashboard = new DashboardPage(theme, assets);
            var setup = new RelayPage(theme);
            var window = new MainWindow(theme, dashboard, new GamesPage(theme, new GameFinder(new RiotGames(), new SteamGames())), setup,
                new DiagnosticsPage(theme, new Diagnosis(new NetworkProbe(), relaySwitch, connection)), new SettingsPage(theme, preferences, new AutoStart(EmbeddedAssets.Program)));
            Application.Current.MainWindow = window.Window;

            var desktop = new DesktopApp(overview, relaySwitch, preferences, prompt, toasts, window, setup, new MiniWindow(theme), new TrayIcon(EmbeddedAssets.Program));
            dashboard.PowerPressed += desktop.Press;
            toasts.Clicked += desktop.Open;
            return desktop;
        }
    }
}
