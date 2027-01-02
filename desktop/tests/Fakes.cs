using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.UseCases;
using Skippr.UseCases.Ports;

namespace Skippr.Tests
{
    class FakeRelay : IRelay
    {
        public bool CanStart = true, Dies, Answers = true;
        public string[] For;
        public double?[] Times = { 40, 45 };
        public int Stops;
        public bool Running { get; set; }
        public bool Answering { get { return Running && Answers; } }
        public int Id { get { return 77; } }
        public PathStatus Status { get; set; }
        public string Error { get; set; }

        public bool Start(string server, string[] matchServers)
        {
            For = matchServers;
            Running = CanStart && !Dies;
            if (Running) Status = Some.Paths(Times);
            return CanStart;
        }

        public void Stop()
        {
            Running = false;
            Status = null;
            Stops++;
        }
    }

    class FakeTunnel : ITunnel
    {
        public bool Works = true, Stuck, StuckForGood;
        public Installation Answer = Installation.Done;
        public int Installs, Removals, Relay, Ups, Downs;
        /// <summary>If set, the next Off takes until this is done.</summary>
        public TaskCompletionSource<bool> Slow;
        public bool IsUp { get; set; }
        public bool Installed { get; set; }

        public Task<bool> On(int relay, string[] matchServers)
        {
            Relay = relay;
            Ups++;
            IsUp = Works;
            return Task.FromResult(Works);
        }

        public Task<bool> Off()
        {
            Downs++;
            if (!Stuck) IsUp = false;
            TaskCompletionSource<bool> slow = Slow;
            Slow = null;
            return slow == null ? Task.FromResult(!IsUp) : slow.Task;
        }

        public Task<Installation> Install()
        {
            Installs++;
            Installed = Answer == Installation.Done;
            return Task.FromResult(Answer);
        }

        public Task<bool> Remove()
        {
            Removals++;
            if (!StuckForGood) IsUp = false;
            return Task.FromResult(!IsUp);
        }
    }

    class FakeClock : IClock
    {
        public DateTime Now { get; set; }
        public FakeClock() { Now = new DateTime(2026, 12, 29, 20, 0, 0, DateTimeKind.Utc); }
        /// <summary>If set, the next wait takes until this is done.</summary>
        public TaskCompletionSource<bool> Slow;
        public void Pass(double seconds) { Now = Now.AddSeconds(seconds); }

        public Task Wait(TimeSpan time)
        {
            Now += time;
            TaskCompletionSource<bool> slow = Slow;
            Slow = null;
            return slow == null ? Task.FromResult(true) : slow.Task;
        }
    }

    class FakeLeague : ILeague, ILeagueLog
    {
        public bool IsOpen { get; set; }
        public bool InMatch { get; set; }
        public bool Exists { get { return true; } }
        public MatchReadings Match;
        public string Server;
        public int Reads;
        public string MatchServer() { return Server; }

        public MatchReadings Read(int count)
        {
            Reads++;
            return Match;
        }
    }

    class FakeUser : IPrompt, INotifier
    {
        public bool Answer = true;
        public readonly List<string> Questions = new List<string>(), Told = new List<string>();
        public void Tell(string title, string text) { Told.Add(title + ": " + text); }

        public bool Ask(string question, string yes, string no)
        {
            Questions.Add(question);
            return Answer;
        }

        public bool Offer(string suggestion, string yes, string no) { return Ask(suggestion, yes, no); }
    }

    class FakeBoard : INoticeBoard
    {
        /// <summary>What hangs there, or null if it can't be reached.</summary>
        public Notice There;
        public int Asked;
        public Notice Last { get; set; }

        public Task<bool> Ask()
        {
            Asked++;
            Last = There ?? Last;
            return Task.FromResult(There != null);
        }

        public static Notice Says(string version, bool ended = false) { return new Notice(5, new Version(version), 100, "", ended); }
    }

    class FakeSetup : ISetup
    {
        public bool Offline, Blocked;
        public int Fetched, Updated, Removed;
        /// <summary>What happens while it fetches.</summary>
        public Action Meanwhile = delegate { };

        public Task<bool> Fetch(Notice notice)
        {
            Fetched++;
            Meanwhile();
            return Task.FromResult(!Offline);
        }

        public bool Update(Notice notice) { Updated++; return !Blocked; }
        public void Remove() { Removed++; }
    }

    class FakeOthers : IOtherTunnels
    {
        public string Name;
        public string Find() { return Name; }
    }

    class FakePreferences : IPreferences
    {
        public bool Tray { get; set; }
        public bool Notify { get; set; }
        public double Normal { get; set; }
        public bool Greeted { get; set; }
        public int Evenings { get; set; }
        public DateTime? LastLook { get; set; }
        /// <summary>The proof is complete, so that only its own tests see its looks.</summary>
        public FakePreferences() { Tray = Notify = true; Evenings = 8; }
    }

    class FakeNotes : INotes
    {
        public readonly List<Note> All = new List<Note>();
        public void Add(Note note) { All.Add(note); }
    }

    class FakeClipboard : IClipboard
    {
        public bool Busy;
        public string Text;
        public bool Copy(string text) { if (!Busy) Text = text; return !Busy; }
    }

    class FakeAutoStart : IAutoStart { public bool On { get; set; } }

    class FakeProbe : INetworkProbe
    {
        public string Address = "192.168.1.1", Next = "10.0.0.1";
        public double[] Times = { 2, 3, 2, 2, 2, 2, 2, 2, 2, 2 };
        public Queue<double?> Links = new Queue<double?>();
        public string Router() { return Address; }
        public Task<string> Provider() { return Task.FromResult(Next); }
        public Task<List<double>> Ping(string address, int count) { return Task.FromResult(Times.Take(count).ToList()); }
        public Task<double?> Abroad() { return Task.FromResult(Links.Dequeue()); }
    }

    class FakeGames : IGameFinder
    {
        public List<Game> Find() { return new List<Game> { new Game { Name = "League of Legends", Installed = true, Supported = true }, new Game { Name = "Dota 2" } }; }
    }

    /// <summary>Made-up measurements.</summary>
    static class Some
    {
        public static readonly Networks Riot = Composition.Riot();

        public static Access Access(string address = "203.0.113.7", string city = "Madrid", string keyError = null) { return new Access(new RelayServer(address, city), keyError); }

        public static PathStatus Paths(params double?[] inUse) { return new PathStatus { InUse = inUse.ToList(), All = inUse.ToList(), Open = 1002, Received = 500 }; }

        public static MatchReadings Match(DateTime written, int count, Func<int, double> ping, double jitter = 2, Func<int, double> lost = null)
        {
            return new MatchReadings(written, Enumerable.Range(1, count).Select(i => new Sample { Ping = ping(i), Jitter = jitter, Lost = lost == null ? 0 : lost(i), Sent = 300 }));
        }
    }

    /// <summary>The relay's use cases with nothing real behind them.</summary>
    class FakePc
    {
        public readonly FakeRelay Relay = new FakeRelay();
        public readonly FakeTunnel Tunnel = new FakeTunnel { Installed = true };
        public readonly FakeClock Clock = new FakeClock();
        public readonly FakeLeague League = new FakeLeague();
        public readonly FakeUser User = new FakeUser();
        public readonly FakeOthers Others = new FakeOthers();
        public readonly FakePreferences Preferences = new FakePreferences();
        public readonly FakeNotes Notes = new FakeNotes();
        public readonly MatchServers Servers = new MatchServers(Some.Riot);
        public readonly RelayConnection Connection;
        public readonly RelaySwitch Switch;
        public readonly Overview Overview;
        /// <summary>Every state the switch was in, with its message.</summary>
        public readonly List<string> Seen = new List<string>();

        public FakePc(Access access = null)
        {
            Connection = new RelayConnection(Relay, Tunnel, Clock, Servers, access ?? Some.Access());
            var normal = new NormalRoute(Preferences);
            var proof = new Proof(Preferences, Notes);
            Switch = new RelaySwitch(Connection, normal, proof, League, Others, User, User, Clock);
            Switch.Changed += () => Seen.Add(Now);
            Overview = new Overview(Connection, Switch, League, League, Servers, normal, proof, new Announcer(League, Preferences, User), Clock);
        }

        public string Now { get { return Switch.State + ": " + Switch.Message; } }

        /// <summary>Lets a match run for a while, with one look every two seconds, as the app does it. "ping" is what League shows.</summary>
        public async Task Play(double seconds, double ping)
        {
            League.InMatch = true;
            League.Server = League.Server ?? "162.249.72.5";
            for (double s = 0; s < seconds; s += 2)
            {
                Clock.Pass(2);
                League.Match = Some.Match(Clock.Now, 30, n => ping);
                if (Relay.Status != null && Tunnel.IsUp) Relay.Status.Received += 5000;
                await Overview.Refresh(true);
            }
        }

        readonly List<double> rows = new List<double>(), row = new List<double>();
        DateTime written;
        /// <summary>How long Measured matches took the normal route, in seconds.</summary>
        public double OnNormal;

        /// <summary>
        /// Lets a match run as League measures it: a reading every ten seconds, which is the average over them, whichever way the game
        /// took. That is how its log looked when the way changed in real matches: 375, 138, 64.
        /// </summary>
        public async Task Measured(double seconds, double normal, double relay)
        {
            League.InMatch = true;
            League.Server = League.Server ?? "162.249.72.5";
            for (double s = 0; s < seconds; s += 2)
            {
                Clock.Pass(2);
                if (!Tunnel.IsUp) OnNormal += 2;
                row.Add(Tunnel.IsUp ? relay : normal);
                if (row.Count == 5)
                {
                    rows.Add(row.Average());
                    row.Clear();
                    written = Clock.Now;
                }
                if (rows.Count > 0) League.Match = Some.Match(written, Math.Min(rows.Count, 30), n => rows[rows.Count - Math.Min(rows.Count, 30) + n - 1]);
                if (Relay.Status != null && Tunnel.IsUp) Relay.Status.Received += 5000;
                await Overview.Refresh(true);
            }
        }

        /// <summary>A match that went over to the relay, because the normal route takes 113 ms.</summary>
        public static async Task<FakePc> OnRelay()
        {
            var pc = new FakePc();
            await pc.Switch.Press();
            await pc.Play(72, 113);
            Expect.Same("On: ", pc.Now, "the relay is faster");
            return pc;
        }
    }
}
