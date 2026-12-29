namespace PingShift.Domain
{
    public enum RelayState { Off, Starting, On, NoReply, Stopping }

    public static class RelayStates
    {
        /// <summary>It is being switched right now, so nothing else may be done with it.</summary>
        public static bool IsWaiting(this RelayState s) { return s == RelayState.Starting || s == RelayState.Stopping; }

        /// <summary>The game goes through it, or tries to.</summary>
        public static bool Carries(this RelayState s) { return s == RelayState.On || s == RelayState.NoReply; }
    }
}
