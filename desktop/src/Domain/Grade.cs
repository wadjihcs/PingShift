namespace PingShift.Domain
{
    /// <summary>How good a measured value is. The window has one colour for each.</summary>
    public enum Grade { None, Good, Fair, Bad }

    /// <summary>Where good ends and bad begins.</summary>
    public static class Grades
    {
        /// <summary>A ping under this is good, in ms.</summary>
        public const double GoodPing = 60;

        public static Grade Ping(double ms) { return ms < GoodPing ? Grade.Good : ms <= 90 ? Grade.Fair : Grade.Bad; }
        public static Grade Jitter(double ms) { return ms < 5 ? Grade.Good : ms < 15 ? Grade.Fair : Grade.Bad; }
        public static Grade Loss(double percent) { return percent < 0.5 ? Grade.Good : percent < 2 ? Grade.Fair : Grade.Bad; }
    }
}
