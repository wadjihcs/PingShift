using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Files;
using Skippr.Infrastructure.League;
using Skippr.Infrastructure.Relay;
using Skippr.Infrastructure.Service;

namespace Skippr.Tests.Fast
{
    public static class FileTests
    {
        static string New(string name, string file = null, string text = "")
        {
            string folder = Directory.CreateDirectory(Path.Combine(Run.Folder, name)).FullName;
            if (file != null) File.WriteAllText(Path.Combine(folder, file), text);
            return folder;
        }

        public static void PreferencesSurvive()
        {
            string folder = New("preferences");
            var first = new PreferencesFile(folder);
            Expect.True(first.Tray && first.Notify && first.Normal == 0 && !first.Greeted && first.Installed == "" && first.Evenings == 0 && first.LastLook == null, "the defaults");
            first.Installed = "ABC";
            first.Tray = false;
            first.Normal = 146.2;
            first.Greeted = true;
            first.Evenings = 3;
            first.LastLook = new DateTime(2027, 1, 2, 21, 5, 7, DateTimeKind.Utc);
            var again = new PreferencesFile(folder);
            Expect.True(again.Installed == "ABC" && !again.Tray && again.Notify && again.Normal == 146.2 && again.Greeted && again.Evenings == 3, "what was saved");
            Expect.True(again.LastLook == first.LastLook && again.LastLook.Value.Kind == DateTimeKind.Utc, "the last look: " + again.LastLook);
            string none = Path.Combine(Run.Folder, "a PC without a key", "data");
            new PreferencesFile(none).Tray = false;
            Expect.True(!new PreferencesFile(none).Tray, "the first thing to be saved makes the folder");
            Expect.Same("installed=ABC\r\ntray=no\r\nnotify=yes\r\nnormal=146.2\r\ngreeted=yes\r\nevenings=3\r\nlooked=2027-01-02T21:05:07Z\r\n", File.ReadAllText(Path.Combine(folder, "settings.txt")), "the file that older versions know");
        }

        public static void TheNotesOfAMonthAreInOneFile()
        {
            string folder = Path.Combine(Run.Folder, "notes");
            var notes = new NotesFile(folder);
            var january = new DateTime(2027, 1, 31, 21, 5, 7, DateTimeKind.Utc);
            var reading = new Sample { Ping = 89.44, Jitter = 2, Lost = 1, Sent = 300 };
            notes.Add(new Note { Written = january, Way = Way.Skippr, Since = 70, Reading = reading, First = 78.25, Second = 81, Direct = 140, Google = 78.25, ThroughGoogle = 2 });
            notes.Add(new Note { Written = january.AddSeconds(10), Way = Way.Normal, Since = 9.6, Reading = reading });
            new NotesFile(folder).Add(new Note { Written = january.AddDays(1), Way = Way.Other, Reading = reading });
            const string Head = "time,way,since,ping,jitter,lost,sent,first,second,direct,google,through_google\r\n";
            Expect.Same(Head + "2027-01-31T21:05:07Z,Skippr,70.0,89.4,2.0,1,300,78.3,81.0,140.0,78.3,2\r\n2027-01-31T21:05:17Z,Normal,9.6,89.4,2.0,1,300,,,,,0\r\n", File.ReadAllText(Path.Combine(folder, "proof-2027-01.csv")));
            Expect.Same(Head + "2027-02-01T21:05:07Z,Other,0.0,89.4,2.0,1,300,,,,,0\r\n", File.ReadAllText(Path.Combine(folder, "proof-2027-02.csv")));
            using (File.OpenRead(Path.Combine(folder, "proof-2027-01.csv"))) notes.Add(new Note { Written = january, Reading = reading });    // opened in Excel: that costs a line, not the match
        }

        public static void TheServerFileIsRead()
        {
            RelayServer s = ServerFile.Read(New("server", "server.txt", "203.0.113.7 New York \r\nsecond line"));
            Expect.Same("203.0.113.7:51900 New York", s.EndPoint + " " + s.City);
            Expect.True(!ServerFile.Read(New("server-empty", "server.txt")).Exists && !ServerFile.Read(New("server-none")).Exists, "an empty file and no file are no server");
            Expect.Same(null, s.Detour, "a second line that means nothing");
            Func<string, string> detour = line => ServerFile.Read(New("server-detour", "server.txt", "203.0.113.7 New York\n" + line)).Detour;
            Expect.Same("some-db.europe-west1.firebasedatabase.app", detour("detour some-db.europe-west1.firebasedatabase.app\r\n"));
            foreach (string bad in new[] { "detour ", "detour example.com", "detour x'; reboot; '.firebaseio.com", "detour a.firebaseio.com.example.com" }) Expect.Same(null, detour(bad), bad);
        }

        public static void TheKeyIsMadeOnceAndKept()
        {
            string folder = Path.Combine(Run.Folder, "key");
            var none = new KeyFile(folder);
            Expect.True(none.Missing && none.Error == "This PC has no key." && none.Key == null && !Directory.Exists(folder), "a server that exists doesn't know a new key, so none is made");
            var made = new KeyFile(folder, true);
            string text = File.ReadAllText(Path.Combine(folder, "keys.txt"));
            Expect.Same(null, made.Error);
            Expect.True(!made.Missing, "it isn't missing any more");
            Expect.Same(made.Key, new KeyFile(folder).Key, "the key after a restart");
            Expect.Same(made.Key, new KeyFile(folder, true).Key, "and if one could be made");
            Expect.Same(text, File.ReadAllText(Path.Combine(folder, "keys.txt")), "the file after a restart");
            Expect.Same(string.Concat(Convert.FromBase64String(text.Trim().Substring("shared=".Length)).Select(b => b.ToString("x2"))), File.ReadAllText(made.RelayFile), "what pathrelay reads");
        }

        public static void OlderKeyFilesStillWork()
        {
            string shared = "shared=" + Convert.ToBase64String(new byte[32]) + "\r\n";
            string folder = New("key-old", "keys.txt", "client=a\r\nserver=b\r\n" + shared + "relay=c");
            File.WriteAllText(Path.Combine(folder, "league.conf"), "x");
            Expect.Same(new string('0', 64), new KeyFile(folder).Key, "a file from the time with WireGuard");
            Expect.True(!File.Exists(Path.Combine(folder, "league.conf")), "WireGuard's file is gone");
            var third = new KeyFile(New("key-3", "keys.txt", "number=3\r\n" + shared));
            Expect.True(third.Number == 3 && third.Key != null, "the third PC's file");
        }

        public static void AKeyFromTheServersOwnerIsTaken()
        {
            const string key = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";
            string folder = New("sent");
            foreach (string bad in new[] { "", "hello", "number=3", "shared=" + key, "number=8\nshared=" + key, "number=3\nshared=AAEC" })
                Expect.True(!KeyFile.Take(folder, bad) && !KeyFile.Exists(folder), "refused: " + bad);
            Expect.True(KeyFile.Take(folder, "  number=3\r\nshared=" + key + "\r\n"), "as the server wrote it");
            Expect.Same(3, new KeyFile(folder).Number);
            Expect.True(KeyFile.Take(folder, "number=4 shared=" + key), "in one line, as a chat may send it");
            Expect.Same(3, new KeyFile(folder).Number, "but the first key stays");
            string owner = Path.Combine(Run.Folder, "sent back");
            Expect.True(KeyFile.Take(owner, "number=0\nshared=" + key), "the PC that made the server lost its key and gets it back");
            Expect.Same("0 000102", new KeyFile(owner).Number + " " + new KeyFile(owner).Key.Substring(0, 6));
        }

        public static void ADamagedKeyFileIsNeverReplaced()
        {
            foreach (string text in new[] { "client=x", "shared=abc", "number=9\r\nshared=" + Convert.ToBase64String(new byte[32]) })
            {
                string folder = New("key-bad", "keys.txt", text);
                var key = new KeyFile(folder);
                Expect.Same("The app's key file is damaged: " + Path.Combine(folder, "keys.txt"), key.Error);
                Expect.Same(null, key.Key, "the key");
                Expect.Same(text, File.ReadAllText(Path.Combine(folder, "keys.txt")), "the file");
            }
        }

        public static void TheServerTextIsComplete()
        {
            var script = new ServerScript(new EmbeddedAssets());
            string key = new string('7', 64), setup = script.For(key, "some-db.europe-west1.firebasedatabase.app"), update = script.For("", null);
            Expect.True(setup.Contains(key) && !update.Contains(key), "only the text for a new server holds the key");
            Expect.True(setup.Contains("DETOUR='some-db.europe-west1.firebasedatabase.app'") && update.Contains("DETOUR=''"), "it names the detour if there is one");
            foreach (string text in new[] { setup, update })
            {
                Expect.True(text.StartsWith("#!") && !text.Contains("\r") && new[] { "@KEY@", "@SOURCE@", "@DETOUR@" }.All(gap => !text.Contains(gap)), "it is a complete Linux script");
                int size = Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).Length;
                Expect.True(size < 60000, "Azure takes 64 KB, and this is " + size);
            }
        }
    }

    /// <summary>A PC that knew the app under its former name keeps its key, its settings and its place in Windows' start-up list.</summary>
    public static class FormerNameTests
    {
        static string Place(string name, params string[] apps)
        {
            string place = Path.Combine(Run.Folder, name);
            foreach (string app in apps) File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(place, app)).FullName, "keys.txt"), "from " + app);
            return place;
        }

        static string KeyIn(string place) { return File.ReadAllText(Path.Combine(DataFolder.Find(place), "keys.txt")); }

        public static void TheFolderMovesOverOnce()
        {
            string old = Place("old", Product.FormerName), both = Place("both", Product.FormerName, Product.Name), fresh = Place("fresh");
            Expect.Same("from " + Product.FormerName, KeyIn(old), "the key after moving");
            Expect.Same(Path.Combine(old, Product.Name), DataFolder.Find(old));
            Expect.True(!Directory.Exists(Path.Combine(old, Product.FormerName)), "the key isn't in two places");
            Expect.Same("from " + Product.Name, KeyIn(both), "a folder that is there already stays as it is");
            Expect.Same(Path.Combine(fresh, Product.Name), DataFolder.Find(fresh), "a new PC");
        }

        public static void AFolderInUseIsUsedWhereItIs()
        {
            string place = Place("busy", Product.FormerName), file = Path.Combine(place, Product.FormerName, "keys.txt");
            using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                Expect.Same(Path.Combine(place, Product.FormerName), DataFolder.Find(place), "the folder with the key");
            Expect.Same(Path.Combine(place, Product.Name), DataFolder.Find(place), "and the next time it moves");
        }

        public static void TheStartUpEntryIsReplaced()
        {
            const string list = @"Software\SkipprTest";
            try
            {
                var start = new AutoStart(@"C:\new\Skippr.exe", list);
                start.CarryOver();
                Expect.True(!start.On, "nothing appears where nothing was");
                using (RegistryKey run = Registry.CurrentUser.CreateSubKey(list))
                {
                    run.SetValue(Product.FormerName, "\"C:\\old\\PingShift.exe\" --tray");
                    start.CarryOver();
                    Expect.True(start.On, "the new entry");
                    Expect.SameList(new[] { Product.Name }, run.GetValueNames());
                    run.SetValue(Product.Name, "\"C:\\elsewhere\\Skippr.exe\" --tray");
                    start.CarryOver();
                    Expect.True(start.On, "a copy that was moved opens from its new place");
                }
                start.On = false;
                Expect.True(!start.On, "it can be switched off");
            }
            finally { Registry.CurrentUser.DeleteSubKeyTree(list, false); }
        }
    }

    public static class LeagueLogTests
    {
        static string Write(string name, string text, double age = 0)
        {
            string match = Directory.CreateDirectory(Path.Combine(Run.Folder, name, "2026-12-29T20-00-00")).FullName, file = Path.Combine(match, "x_netstats.csv");
            File.WriteAllText(file, text);
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(-age));
            return Path.Combine(Run.Folder, name);
        }

        static string Server(string rows, double age = 0)
        {
            return new LeagueLog(Some.Riot, Write("log-server", "network.packets_sent,network.peer_address,network.peer_port\n" + rows, age)).MatchServer();
        }

        public static void TheMatchServerIsFound()
        {
            Expect.Same("104.160.141.3", Server("9,162.249.72.5,7024\n9,104.160.141.3,7024\n"), "the newest one");
            Expect.Same("162.249.72.5", Server("9,162.249.72.5,7024\n9,104.160.14"), "with a line that is still being written");
            foreach (string a in new[] { "127.0.0.1", "192.168.1.4", "", "1.2.3" }) Expect.Same(null, Server("9," + a + ",1\n"), "from '" + a + "'");
            Expect.Same(null, Server("9,162.249.72.5,7024\n", 40), "from the last match");
        }

        public static void LeagueIsFoundInAnyFolder()
        {
            string root = Path.Combine(Run.Folder, "find"), note = Directory.CreateDirectory(Path.Combine(root, "metadata", RiotProduct.League)).FullName;
            string games = Directory.CreateDirectory(Path.Combine(root, @"Spiele é\LoL")).FullName, drive = Path.Combine(root, "drive"), usual = Path.Combine(drive, @"Riot Games\League of Legends\Logs\GameLogs");
            Func<string> find = () => LeagueLog.FindFolder(new RiotProduct(RiotProduct.League, Path.Combine(root, "metadata")), new[] { Path.Combine(root, "empty drive"), drive });
            Expect.Same(null, find(), "League isn't on this PC");
            Directory.CreateDirectory(usual);
            Expect.Same(usual, find(), "Riot's client says nothing, but it is where it usually is");
            File.WriteAllText(Path.Combine(note, RiotProduct.League + ".product_settings.yaml"), "patching_policy: \"manual\"\nproduct_install_full_path: \"" + games.Replace('\\', '/') + "\"\nproduct_install_root: \"" + root.Replace('\\', '/') + "\"\n");
            Expect.Same(Path.Combine(games, @"Logs\GameLogs"), find(), "what Riot's client says comes first, even before the first match has made that folder");
            Directory.Delete(games);
            Expect.Same(usual, find(), "a place that is gone");
        }

        public static void TheReadingsAreRead()
        {
            const string Head = "time,network.rtt_average,network.packets_lost,network.packets_sent,network.rtt_jitter\n";
            var log = new LeagueLog(Some.Riot, Write("log-readings", Head + "1,0,0,0,0\n2,0.05,0,300,0.001\n3,0.0625,3,300,0.002\n4,0.07"));
            MatchReadings m = log.Read(2);
            Expect.Same("62.5 2 3 300, 70 0 0 0", string.Join(", ", m.Samples.Select(s => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} {2} {3}", s.Ping, s.Jitter, s.Lost, s.Sent))));
            Expect.True(m.IsLive(DateTime.UtcNow), "it was written just now");
            Expect.Same(null, new LeagueLog(Some.Riot, Write("log-empty", Head)).Read(30), "a log without readings");
            Expect.Same(null, new LeagueLog(Some.Riot, null).Read(30), "no log");
            Expect.Same(null, new LeagueLog(Some.Riot, Path.Combine(Run.Folder, "log-gone")).Read(30), "a folder that is gone");
        }
    }

    public static class RelayAndServiceTests
    {
        public static void TheStatusLineIsRead()
        {
            PathStatus s = StatusLine.Parse("status in_use=31:0,-:100 all=61:0,31.5:0,-:100 open=1002 received=5000");
            Expect.Same("31||61|31.5||1002|5000", string.Join("|", s.InUse.Concat(s.All).Select(x => x == null ? "" : x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))) + "|" + s.Open + "|" + s.Received);
            Expect.SameList(new[] { 31.0 }, s.Answers);
            Expect.True(!s.Detoured && StatusLine.Parse("status in_use=31:0,83:0d all=31:0,83:0d open=1 received=1").Detours.SequenceEqual(new[] { false, true }), "it says which ones go over the detour");
            foreach (string bad in new[] { null, "", "hello", "status in_use=1:0 all=1:0 open=x received=1", "status in_use=1:0 all=1:0 open=1", "status all=1:0 in_use=1:0 open=1 received=1" })
                Expect.Same(null, StatusLine.Parse(bad), "'" + bad + "'");
        }

        /// <summary>server/detour.py says the same about the same key.</summary>
        public static void TheServerFindsThisPcsRoom() { Expect.Same("fa921cd4717f72d9fe18a20b26f228a4e4f292ba3e17d9ed997d386fae8bc64c", Detour.Room(string.Concat(Enumerable.Repeat("07", 32)))); }

        public static void PacketsSurviveTheDatabase()
        {
            var chance = new Random(1);
            for (int size = 1; size <= 1400; size += size < 8 ? 1 : 97)
            {
                var packet = new byte[size];
                chance.NextBytes(packet);
                string text = DetourLane.TextOf(packet, size);
                Expect.True(System.Text.RegularExpressions.Regex.IsMatch(text, "^[0-9][A-Za-z0-9_-]+$") && text.Length < 3000, "the database's rules let it pass");
                Expect.Same(Convert.ToBase64String(packet), Convert.ToBase64String(DetourLane.PacketOf("{\"t\":\"d\",\"d\":{\"b\":{\"p\":\"r/0/d0\",\"d\":\"" + text + "\"},\"a\":\"d\"}}")), size + " bytes");
            }
            foreach (string other in new[] { "", "{\"t\":\"d\",\"d\":{\"r\":3,\"b\":{\"s\":\"ok\",\"d\":\"\"}}}", "{\"t\":\"d\",\"d\":{\"b\":{\"p\":\"r/0/d0\",\"d\":null},\"a\":\"d\"}}", "{\"d\":\"1A\"}" })
                Expect.Same(null, DetourLane.PacketOf(other), "'" + other + "'");
        }

        public static void AMissingRelayFileIsNoCrash() { Expect.True(!new RelayProcess(Path.Combine(Run.Folder, "nothing.exe"), "none", new Detour(null, null)).Start("203.0.113.7:51900", new[] { "127.9.9.9" }), "it says that it didn't start"); }

        public static void TheServiceChecksItsOrder()
        {
            Func<string, string> read = text =>
            {
                ServiceOrder o = ServiceOrder.Parse(text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), Some.Riot);
                return o == null ? "refused" : string.Join(" ", o.Arguments);
            };
            foreach (string good in new[] { "12 162.249.72.5", "12 162.249.72.5 104.160.141.3" }) Expect.Same(good, read(good));
            foreach (string bad in new[] { "", "12", "x 162.249.72.5", "-1 162.249.72.5", "12 162.249.72.5 93.184.216.34", "12" + string.Concat(Enumerable.Repeat(" 162.249.72.5", 10)) })
                Expect.Same("refused", read(bad), "'" + bad + "'");
        }

        public static void TheServiceIsInstalledWithTheRightRights()
        {
            string user;
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) user = me.User.Value;
            CommonAce mine = new RawSecurityDescriptor(ServiceInstaller.Rights(user)).DiscretionaryAcl.Cast<CommonAce>().Single(a => a.SecurityIdentifier.Value == user);
            Expect.Same(0x34, mine.AccessMask, "this user's rights: see, start, stop");
            string[] steps = ServiceInstaller.Steps(@"C:\Program Files\Skippr\Skippr.exe", user);
            Expect.Same("create Skippr binPath= \"\\\"C:\\Program Files\\Skippr\\Skippr.exe\\\" --service\" start= demand DisplayName= Skippr", steps[0]);
            Expect.Same("failure Skippr reset= 60 actions= restart/500", steps[2]);
        }

        // Error 5 is "refused". Any other one means that the request itself is wrong. With full rights this would change the PC.
        public static void OnlyTheServiceMayAddAnAddress()
        {
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) if (new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator)) return;
            try { new Claims(Some.Riot).Add("162.249.72.5"); }
            catch (Win32Exception e) { Expect.Same(5, e.NativeErrorCode, "Windows' answer"); return; }
            throw new InvalidOperationException("An address was added without permission");
        }
    }
}
