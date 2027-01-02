namespace Skippr.Infrastructure
{
    /// <summary>What the program can be started with. Windows and older installations know these words, so they stay as they are.</summary>
    public static class CommandLine
    {
        public const string Service = "--service", Install = "--install", Uninstall = "--uninstall", ServerSetup = "--server-setup", ServerUpdate = "--server-update", Tray = "--tray";

        /// <summary>What Windows starts the installer with to remove the app.</summary>
        public const string Remove = "--remove";

        /// <summary>What the app starts a new version's installer with.</summary>
        public const string Update = "--update";
    }
}
