using System;
using System.IO;
using System.Windows;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.Games;
using Skippr.Infrastructure.League;
using Skippr.Infrastructure.Network;
using Skippr.Infrastructure.Relay;
using Skippr.Infrastructure.Service;
using Skippr.Infrastructure.Updates;
using Skippr.Presentation;
using Skippr.Presentation.Home;
using Skippr.Presentation.Pages;
using Skippr.Presentation.Shell;
using Skippr.Presentation.Tray;
using Skippr.UseCases;

namespace Skippr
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

        /// <summary>app: where pathrelay.exe and server.txt are. data: where the key and the settings are kept. notices: where Skippr's maker puts the notice.</summary>
        public static DesktopApp App(string app, string data, string notices = NoticeBoard.Address)
        {
            var assets = new EmbeddedAssets();
            var clock = new SystemClock();
            Networks riot = Riot();
            var preferences = new PreferencesFile(data);
            RelayServer server = ServerFile.Read(app);
            var key = new KeyFile(data, !server.Exists);
            var league = new LeaguePrograms();
            var log = new LeagueLog(riot, LeagueLog.FindFolder());
            var relay = new RelayProcess(Path.Combine(app, "pathrelay.exe"), key.RelayFile, new Detour(server.Detour, key.Key));

            var theme = new Theme(assets);
            var prompt = new Prompt(theme);
            var toasts = new Toasts(theme, league);

            var servers = new MatchServers(riot);
            var connection = new RelayConnection(relay, new ServiceTunnel(new Claims(riot), preferences, EmbeddedAssets.Program), clock, servers, new Access(server, key.Error, key.Missing));
            var normal = new NormalRoute(preferences);
            var proof = new Proof(preferences, new NotesFile(data));
            var relaySwitch = new RelaySwitch(connection, normal, proof, league, new OtherTunnels(), prompt, toasts, clock);
            var updates = new Updates(new NoticeBoard(notices, data, new Seal(assets.Text(Seal.KeyName))), SetupProgram.For(app), league, prompt, toasts, clock, new Version(Versions.App));
            var overview = new Overview(connection, relaySwitch, log, league, servers, normal, proof, new Announcer(league, preferences, toasts), clock);

            var window = new MainWindow(theme, assets, new HomePage(theme, assets), new GamesPage(theme, new GameFinder(new RiotGames(), new SteamGames())), new RoutesPage(theme),
                new TestPage(theme, new Diagnosis(new NetworkProbe(), relaySwitch, connection), new Report(clock, Product.Name + " " + Versions.App + ", Windows build " + Versions.Windows), new TextClipboard()), new SettingsPage(theme, preferences, new AutoStart(EmbeddedAssets.Program)));
            Application.Current.MainWindow = window.Window;

            var desktop = new DesktopApp(overview, relaySwitch, updates, preferences, prompt, toasts, window, new MiniWindow(theme), new TrayIcon(EmbeddedAssets.Program));
            toasts.Clicked += desktop.Open;
            desktop.Ended += () => Application.Current.Shutdown();
            return desktop;
        }
    }
}
