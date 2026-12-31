namespace Skippr.Domain
{
    /// <summary>Standby: it is turned on, but the game takes the normal route, because no match runs or because that one is faster.</summary>
    public enum RelayState { Off, Starting, Standby, On, NoReply, Stopping }

    public static class RelayStates
    {
        /// <summary>It is being switched right now, so nothing else may be done with it.</summary>
        public static bool IsWaiting(this RelayState s) { return s == RelayState.Starting || s == RelayState.Stopping; }

        /// <summary>The game goes through it, or tries to.</summary>
        public static bool Carries(this RelayState s) { return s == RelayState.On || s == RelayState.NoReply; }

        /// <summary>The user turned it on, whichever way the game takes.</summary>
        public static bool IsTurnedOn(this RelayState s) { return s == RelayState.Standby || s.Carries(); }
    }
}
