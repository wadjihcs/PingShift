using PingShift.Domain;
using PingShift.UseCases.Ports;

namespace PingShift.UseCases
{
    /// <summary>Tells the user about the relay when League opens, which is the right moment to turn it on.</summary>
    public class Announcer
    {
        readonly ILeague league;
        readonly IPreferences preferences;
        readonly INotifier notifier;
        bool wasOpen;

        public Announcer(ILeague league, IPreferences preferences, INotifier notifier)
        {
            this.league = league;
            this.preferences = preferences;
            this.notifier = notifier;
            wasOpen = league.IsOpen;
        }

        public void Look(RelayState state, string other, bool ready)
        {
            bool open = league.IsOpen;
            if (open && !wasOpen && preferences.Notify && !league.InMatch)
                notifier.Tell("League of Legends is open", other != null ? "Your game goes through " + other + "." : state == RelayState.On ? "The relay is on."
                    : ready ? "Turn the relay on before champion select." : "PingShift shows your ping once a match starts.");
            wasOpen = open;
        }
    }
}
