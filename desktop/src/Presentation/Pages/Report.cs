using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Presentation.Pages
{
    /// <summary>
    /// What a user can send to whoever helps with Skippr. It fits into one chat message, and it holds nothing private: no address, no
    /// folder, no name and no key.
    /// </summary>
    public class Report
    {
        const int Newest = 30;
        const string NoAnswer = "–";
        // A message from Windows can hold a link, an address or a folder. A folder's name can have spaces, so the rest of its line goes too.
        static readonly Regex Private = new Regex(@"https?://\S+|\b\d+(\.\d+){3}\b|\b[A-Za-z]:[\\/].*");
        readonly IClock clock;
        readonly string about;

        /// <summary>about: the versions of what runs here.</summary>
        public Report(IClock clock, string about)
        {
            this.clock = clock;
            this.about = about;
        }

        /// <summary>The part about the lag test, made when it ends, because its results only count for that moment.</summary>
        public string Test(string answer, IEnumerable<string> places, IList<Finding> found)
        {
            return Lines(new[] { "Test at " + Time("HH:mm") + ": " + answer }.Concat(places.Select((place, i) => place + ": " + Result(found[i]))));
        }

        static string Result(Finding f) { return f == null ? "not tested" : f.Grade == Grade.None ? f.Text : f.Ping + ", " + f.Lost + ", " + f.Text; }

        /// <summary>All of it, for right now. test: what Test made.</summary>
        public string Of(Status s, string test)
        {
            double? ping = Wording.Ping(s);
            string note = Wording.PingNote(s);
            var all = new List<string> { about + ", " + Time("yyyy-MM-dd HH:mm zzz"), Wording.Title(s) + ". " + Wording.Line(s),
                Wording.PingTitle(s) + ": " + (ping == null ? note : Wording.Ms(ping.Value) + (note == "" ? "" : ", " + note)) };
            if (s.Normal > 0) all.Add("Your usual ping without Skippr: " + Wording.Ms(s.Normal));
            all.Add(test);
            if (s.Paths != null) all.AddRange(Routes(Route.Sorted(s.Paths)));
            if (s.Match != null) all.AddRange(Readings(s));
            return Private.Replace(Lines(all), "(left out)");
        }

        static IEnumerable<string> Routes(List<Route> all)
        {
            yield return "Routes in use: " + Times(all.Where(r => r.Used));
            yield return "Other routes: " + Times(all.Where(r => !r.Used)) + (all.Any(r => r.Google) ? " (g = through Google)" : "");
        }

        static string Times(IEnumerable<Route> some)
        {
            string times = string.Join(" ", some.Select(r => r.Time == null ? NoAnswer : r.Time.Value.ToString("0") + (r.Google ? "g" : "")));
            return times == "" ? "none" : times;
        }

        static IEnumerable<string> Readings(Status s)
        {
            int older = System.Math.Max(0, s.Match.Samples.Count - Newest);
            yield return "Last ping readings: " + string.Join(" ", s.Match.Samples.Select((r, i) => r.Ping.ToString("0") + (s.Carried[i] == true ? "s" : "")).Skip(older)) + " (s = with Skippr)";
            yield return "Jitter " + Wording.Jitter(s.Match) + ", " + Wording.Lost(s.Match) + " lost";
        }

        string Time(string form) { return clock.Now.ToLocalTime().ToString(form, CultureInfo.InvariantCulture); }
        static string Lines(IEnumerable<string> all) { return string.Join("\r\n", all); }
    }
}
