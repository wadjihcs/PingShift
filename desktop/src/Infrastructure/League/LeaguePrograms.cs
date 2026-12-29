using System.Diagnostics;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure.League
{
    /// <summary>League's two programs. Only their names are looked up, nothing inside them.</summary>
    public class LeaguePrograms : ILeague
    {
        public bool IsOpen { get { return Runs("LeagueClient"); } }
        public bool InMatch { get { return Runs("League of Legends"); } }

        static bool Runs(string name)
        {
            Process[] found = Process.GetProcessesByName(name);
            foreach (Process p in found) p.Dispose();
            return found.Length > 0;
        }
    }
}
