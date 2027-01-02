using System;
using System.Linq;
using Skippr.Domain;

namespace Skippr.Tests.Fast
{
    public static class DomainTests
    {
        public static void OnlyRiotsAddressesAreRiots()
        {
            foreach (string a in new[] { "162.249.72.5", "162.249.72.0", "162.249.79.255", "104.160.141.3", "185.40.64.65", "151.106.255.1" }) Expect.True(Some.Riot.Contain(a), a + " is Riot's");
            foreach (string a in new[] { "162.249.80.0", "162.249.71.255", "192.168.1.4", "127.0.0.1", "8.8.8.8", "1.2", "", null, "::1", "162.249.72.5 & calc", " 162.249.72.5", "162.249.72.05" })
                Expect.True(!Some.Riot.Contain(a), "'" + a + "' isn't Riot's");
        }

        public static void AServerNeedsAFullAddress()
        {
            Expect.Same("203.0.113.7:51900", new RelayServer("203.0.113.7", "Madrid").EndPoint);
            foreach (string a in new[] { "1.2", "abc", "203.0.113.7 & calc", "::1", "999.1.1.1", "" }) Expect.True(!new RelayServer(a, "Madrid").Exists, "'" + a + "' is no server");
            Expect.Same("", new RelayServer("abc", "Madrid").City, "city without a server");
        }

        public static void MatchServersAreLearned()
        {
            var servers = new MatchServers(Some.Riot);
            Expect.SameList(new[] { "162.249.72.5" }, servers.All);
            foreach (string a in new[] { "104.160.141.3", "104.160.141.3", "162.249.72.5", "8.8.8.8" }) servers.Learn(a);
            Expect.SameList(new[] { "162.249.72.5", "104.160.141.3" }, servers.All);
            for (int i = 1; i <= 9; i++) servers.Learn("104.160.142." + i);
            Expect.Same(9, servers.All.Length, "after ten");
            Expect.Same("162.249.72.5", servers.All.First(), "the usual one stays");
            Expect.Same("104.160.142.9", servers.All.Last(), "the newest is there");
        }

        public static void ReadingsAreSummedUp()
        {
            DateTime now = DateTime.UtcNow;
            MatchReadings m = Some.Match(now, 10, i => i == 10 ? 200 : 50 + i, 3, i => i == 1 ? 30 : 0);
            Expect.Same(200.0, m.Last.Ping);
            Expect.Same(90.0, m.StablePercent, "stable");
            Expect.Same(1.0, m.LossPercent, "loss");
            Expect.Same((58.0 + 59 + 200) / 3, m.Average(3), "average of the newest three");
            Expect.True(m.IsLive(now.AddSeconds(24)) && !m.IsLive(now.AddSeconds(25)), "a match is over after 25 seconds without a reading");
            Expect.Same(0.0, new Sample().LossPercent, "loss when nothing was sent");
        }

        public static void GradesChangeAtTheirLimits()
        {
            Expect.SameList(new[] { Grade.Good, Grade.Fair, Grade.Fair, Grade.Bad }, new[] { 59.9, 60, 90, 90.1 }.Select(Grades.Ping));
            Expect.SameList(new[] { Grade.Good, Grade.Fair, Grade.Bad }, new[] { 4.9, 5, 15 }.Select(Grades.Jitter));
            Expect.SameList(new[] { Grade.Good, Grade.Fair, Grade.Bad }, new[] { 0.4, 0.5, 2 }.Select(Grades.Loss));
        }

        // Whether the match's traffic arrives: seconds after turning on, and the bytes received until then.
        static string Hear(bool playing, params int[][] points)
        {
            DateTime start = DateTime.UtcNow;
            var health = new RelayHealth();
            health.Start(500, start);
            return string.Join(" ", points.Select(p =>
            {
                health.Look(true, true, p[1], playing, false, start.AddSeconds(p[0]));
                return p[0] + (health.Silent ? ":silent" : ":fine");
            }));
        }

        static int[] At(int second, int bytes) { return new[] { second, bytes }; }

        public static void SilenceIsNoticedAfterTwentySeconds()
        {
            Expect.Same("2:fine 20:fine 40:fine", Hear(true, At(2, 9000), At(20, 90000), At(40, 180000)), "a match that flows");
            Expect.Same("10:fine 19:fine 21:silent 30:silent 32:fine", Hear(true, At(10, 500), At(19, 592), At(21, 592), At(30, 592), At(32, 5000)), "a handshake only, then it flows");
            Expect.Same("2:fine 12:fine 23:silent", Hear(true, At(2, 9000), At(12, 9000), At(23, 9092)), "a flow that stops");
            Expect.Same("10:fine 60:fine", Hear(false, At(10, 500), At(60, 592)), "no match");
        }

        public static void SilenceEndsWithTheMatch()
        {
            DateTime start = DateTime.UtcNow;
            var health = new RelayHealth();
            health.Start(500, start);
            health.Look(true, true, 500, true, false, start.AddSeconds(21));
            Expect.True(health.Silent, "silent during the match");
            health.Look(true, true, 500, false, false, start.AddSeconds(24));
            Expect.True(!health.Silent, "fine after the match");
        }

        public static void ThreeMissesInARowAreTooMany()
        {
            DateTime now = DateTime.UtcNow;
            var health = new RelayHealth();
            health.Start(0, now);
            Func<bool, string> look = answering => health.Look(true, answering, 0, false, false, now);
            Expect.SameList(new string[] { null, null, null, null, null, "The Skippr server stopped answering" }, new[] { false, false, true, false, false, false }.Select(look));
            Expect.Same("The Skippr server stopped answering", health.Look(false, false, null, false, false, now), "a relay that is gone");
        }
    }
}
