namespace PingShift.Domain
{
    /// <summary>One game on the Games page.</summary>
    public class Game
    {
        public string Name;
        public bool Installed;
        /// <summary>Whether the relay knows this game's servers. Only League so far.</summary>
        public bool Supported;
        /// <summary>A picture on this PC, or null.</summary>
        public string Art;
        /// <summary>True if the picture is a square icon, false if it is a wide banner.</summary>
        public bool Icon;
    }
}
