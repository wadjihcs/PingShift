using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using Skippr.Domain;
using Skippr.Infrastructure;
using Skippr.Infrastructure.Updates;
using Skippr.Setup;
using Skippr.UseCases;

namespace Skippr.Tests
{
    /// <summary>Skippr's maker, with a key of their own.</summary>
    sealed class Maker : IDisposable
    {
        readonly RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048) { PersistKeyInCsp = false };
        public readonly Seal Seal;
        public Maker() { Seal = new Seal(rsa.ToXmlString(false)); }

        public static string Text(int number, string version, byte[] file = null, string state = "open")
        {
            file = file ?? new byte[] { 1, 2, 3 };
            using (var sha = SHA256.Create())
                return "number=" + number + "\nversion=" + version + "\nsize=" + file.Length + "\nsha256=" + BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant() + "\nstate=" + state + "\n";
        }

        public string Sign(string text) { return text + "signature=" + Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(text), "SHA256")) + "\n"; }
        public void Dispose() { rsa.Dispose(); }
    }

    /// <summary>A page on this PC that stands for GitHub.</summary>
    sealed class Page : IDisposable
    {
        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
        public int Asked;
        /// <summary>Breaks off after this many bytes.</summary>
        public int Most = int.MaxValue;

        public Page()
        {
            listener.Start();
            new Thread(Serve) { IsBackground = true }.Start();
        }

        public string Address { get { return "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port; } }
        public void Put(string name, byte[] file) { lock (files) files[name] = file; }
        public void Put(string name, string text) { Put(name, Encoding.UTF8.GetBytes(text)); }

        void Serve()
        {
            try
            {
                while (true)
                    using (TcpClient client = listener.AcceptTcpClient())
                    using (NetworkStream s = client.GetStream())
                    {
                        string name = new StreamReader(s).ReadLine().Split(' ')[1];
                        Asked++;
                        byte[] file;
                        lock (files) files.TryGetValue(name, out file);
                        // Like GitHub, which sends everybody on to another address.
                        string head = name.StartsWith("/there") ? "HTTP/1.1 302 Found\r\nLocation: " + Address + name.Substring(6) + "\r\nContent-Length: 0" : file == null ? "HTTP/1.1 404 Not Found\r\nContent-Length: 0" : "HTTP/1.1 200 OK\r\nContent-Length: " + file.Length;
                        byte[] answer = Encoding.ASCII.GetBytes(head + "\r\nConnection: close\r\n\r\n").Concat((name.StartsWith("/there") || file == null ? new byte[0] : file).Take(Most)).ToArray();
                        s.Write(answer, 0, answer.Length);
                    }
            }
            catch (SocketException) { }         // the test is over
            catch (IOException) { }
        }

        public void Dispose() { listener.Stop(); }
    }
}

namespace Skippr.Tests.Fast
{
    public static class NoticeTests
    {
        public static void OnlyTheMakersNoticesCount()
        {
            using (var maker = new Maker())
            using (var other = new Maker())
            {
                string text = maker.Sign(Maker.Text(7, "0.7.1"));
                Notice read = maker.Seal.Read(text);
                Expect.Same("7 0.7.1 3 039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81 False", string.Join(" ", read.Number, read.Newest, read.Size, read.Hash, read.Ended));
                Expect.True(maker.Seal.Read(text.Replace("\n", "\r\n")) != null, "other ends of lines mean nothing");
                Expect.True(maker.Seal.Read(maker.Sign(Maker.Text(7, "0.7.1", null, "ended"))).Ended, "it has ended");
                Expect.True(other.Seal.Read(text) == null, "someone else's signature");
                foreach (string change in new[] { "number=8", "version=0.9.1", "size=4", "sha256=00", "state=ended" })
                {
                    string name = change.Split('=')[0];
                    string changed = string.Join("\n", text.Split('\n').Select(l => l.StartsWith(name + "=") ? change : l));
                    Expect.True(changed != text && maker.Seal.Read(changed) == null, "changed: " + change);
                }
                Expect.True(maker.Seal.Read(text.Replace("signature=", "state=ended\nsignature=")) == null, "an added line");
            }
        }

        public static void ABrokenNoticeIsNone()
        {
            using (var maker = new Maker())
            {
                string good = Maker.Text(7, "0.7.1");
                foreach (string text in new[] { "", "404: Not Found", "signature=", good, good + "signature=", good + "signature=%%%", good + "signature=AAAA" }) Expect.True(maker.Seal.Read(text) == null, "no notice: " + text);
                foreach (string bad in new[] { good.Replace("number=7", "number=seven"), good.Replace("0.7.1", "new"), good.Replace("size=3", "size=0"), good.Replace("size=3", "size=99999999"), good.Replace("size=3\n", "") })
                    Expect.True(maker.Seal.Read(maker.Sign(bad)) == null, "signed, but not complete: " + bad);
            }
        }

        public static void TheAppKnowsTheMakersKey()
        {
            string key = new Skippr.Infrastructure.Files.EmbeddedAssets().Text(Seal.KeyName);
            Expect.True(key.Contains("<Modulus>") && !key.Contains("<D>") && !key.Contains("<P>"), "the public half, and nothing of the other one");
            using (var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false })
            {
                rsa.FromXmlString(key);
                Expect.Same(3072, rsa.KeySize, "its length");
            }
        }

        public static async Task TheNewestNoticeIsKept()
        {
            string folder = Path.Combine(Run.Folder, "board", "data");
            using (var maker = new Maker())
            using (var page = new Page())
            {
                Func<NoticeBoard> start = () => new NoticeBoard(page.Address + "/notice.txt", folder, maker.Seal);
                NoticeBoard board = start();
                Expect.True(board.Last == null && !await board.Ask() && board.Last == null, "nothing hangs there yet");
                page.Put("/notice.txt", maker.Sign(Maker.Text(4, "0.7.1")));
                Expect.True(await board.Ask() && board.Last.Number == 4, "the first one");
                page.Put("/notice.txt", maker.Sign(Maker.Text(3, "0.7.0", null, "ended")));
                Expect.True(await board.Ask() && board.Last.Number == 4, "an older one doesn't count");
                page.Put("/notice.txt", maker.Sign(Maker.Text(5, "0.7.2")).Replace("0.7.2", "0.7.3"));
                Expect.True(!await board.Ask() && board.Last.Number == 4, "a forged one neither");
                page.Put("/notice.txt", maker.Sign("more=" + new string('x', 5000) + "\n" + Maker.Text(6, "0.7.2")));
                Expect.True(!await board.Ask(), "one that is far too long neither");
                page.Put("/notice.txt", maker.Sign(Maker.Text(6, "0.7.2", null, "ended")));
                Expect.True(await board.Ask() && board.Last.Ended, "a newer one");
                page.Put("/notice.txt", "");
                Expect.True(start().Last.Number == 6 && start().Last.Ended, "the next start still knows it");
                File.WriteAllText(Path.Combine(folder, "notice.txt"), maker.Sign(Maker.Text(6, "0.7.2")).Replace("number=6", "number=9"));
                Expect.True(start().Last == null, "a changed file on this PC doesn't count");
                Expect.True(!await new NoticeBoard("http://127.0.0.1:9/notice.txt", folder, maker.Seal).Ask(), "offline");
            }
        }

        public static async Task OnlyTheRightFileIsStarted()
        {
            string folder = Path.Combine(Run.Folder, "setup"), update = Path.Combine(folder, "waiting", "Skippr-Update.exe");
            byte[] file = Enumerable.Range(0, 200000).Select(i => (byte)(i * 7)).ToArray();
            var started = new List<string>();
            bool blocked = false;
            using (var maker = new Maker())
            using (var page = new Page())
            {
                Notice notice = maker.Seal.Read(maker.Sign(Maker.Text(1, "0.7.1", file)));
                var setup = new SetupProgram(page.Address + "/there", folder, Path.Combine(folder, "waiting"), (program, words) =>
                {
                    if (blocked) throw new System.ComponentModel.Win32Exception(5);
                    started.Add(program + " " + words);
                });
                Expect.True(!await setup.Fetch(notice) && !setup.Update(notice), "it isn't there yet");
                page.Put("/v0.7.1/Skippr-Update.exe", file.Reverse().ToArray());
                Expect.True(!await setup.Fetch(notice) && !File.Exists(update), "another file of the same size");
                page.Put("/v0.7.1/Skippr-Update.exe", file.Concat(new byte[1]).ToArray());
                Expect.True(!await setup.Fetch(notice), "a longer file");
                page.Put("/v0.7.1/Skippr-Update.exe", file);
                page.Most = 1000;
                Expect.True(!await setup.Fetch(notice) && !File.Exists(update), "half a file");
                page.Most = int.MaxValue;
                Expect.True(await setup.Fetch(notice), "the right one");
                int asked = page.Asked;
                Expect.True(await setup.Fetch(notice) && page.Asked == asked, "it is only fetched once");
                blocked = true;
                Expect.True(!setup.Update(notice), "Windows says no");
                blocked = false;
                Expect.True(setup.Update(notice), "it starts");
                setup.Remove();
                Expect.SameList(new[] { update + " --update", Path.Combine(folder, "Skippr-Setup.exe") + " --remove" }, started, "what was started");
                File.WriteAllBytes(update, file.Reverse().ToArray());
                Expect.True(!setup.Update(notice) && started.Count == 2, "a file that was changed while it waited");
            }
        }
    }

    public static class UpdateRuleTests
    {
        sealed class Fake
        {
            public readonly FakeBoard Board = new FakeBoard();
            public readonly FakeSetup Setup = new FakeSetup();
            public readonly FakeLeague League = new FakeLeague();
            public readonly FakeUser User = new FakeUser();
            public readonly FakeClock Clock = new FakeClock();
            public readonly Updates Updates;

            public Fake(string there, bool ended = false)
            {
                Board.There = there == null ? null : FakeBoard.Says(there, ended);
                Updates = new Updates(Board, Setup, League, User, User, Clock, new Version("0.7.0"));
            }

            /// <summary>Looks every two seconds, as the app does. Returns whether the app has to end.</summary>
            public async Task<bool> For(double seconds, bool visible = true, bool turnedOn = false, double step = 2)
            {
                for (double s = 0; s < seconds; s += step)
                {
                    if (await Updates.Look(visible, turnedOn)) return true;
                    Clock.Pass(step);
                }
                return false;
            }

            /// <summary>The same for a long time, with a look each minute.</summary>
            public Task<bool> ForMinutes(double minutes) { return For(minutes * 60, step: 60); }
        }

        public static async Task ANewVersionIsOffered()
        {
            var pc = new Fake("0.7.1");
            await pc.For(6);
            Expect.True(pc.Board.Asked == 1 && pc.User.Questions.Count == 0, "the start animation comes first");
            await pc.For(10);
            Expect.SameList(new[] { "Skippr 0.7.1 is ready. It installs in a few seconds. Your key and your settings stay." }, pc.User.Questions, "the question");
            Expect.True(pc.Setup.Fetched == 1 && pc.Setup.Updated == 1, "the file was there before the question");
            var on = new Fake("0.10.0");
            await on.For(12, true, true);
            Expect.SameList(new[] { "Skippr 0.10.0 is ready. It installs in a few seconds. Turn Skippr on again afterwards." }, on.User.Questions, "for a user who has it on");
        }

        public static async Task ThisVersionAndOlderOnesAreNoNews()
        {
            foreach (string version in new[] { "0.7.0", "0.6.9", null })
            {
                var pc = new Fake(version);
                Expect.True(!await pc.For(60), "the app goes on");
                Expect.True(pc.User.Questions.Count + pc.User.Told.Count + pc.Setup.Fetched == 0, "nothing to say about " + version);
            }
        }

        public static async Task LaterMeansTomorrow()
        {
            var pc = new Fake("0.7.1");
            pc.User.Answer = false;
            await pc.ForMinutes(23 * 60);
            Expect.True(pc.User.Questions.Count == 1 && pc.Setup.Updated == 0, "one question, and no update");
            await pc.ForMinutes(90);
            Expect.Same(2, pc.User.Questions.Count, "questions after a day");
        }

        public static async Task OutOfSightItOnlyTellsOnce()
        {
            var pc = new Fake("0.7.1");
            await pc.For(600, false);
            Expect.SameList(new[] { "Skippr 0.7.1 is ready: Open Skippr to update it." }, pc.User.Told, "the message");
            Expect.Same(0, pc.User.Questions.Count, "questions without a window");
            await pc.For(4);
            Expect.Same(1, pc.Setup.Updated, "updates once the window is open");
        }

        public static async Task AMatchIsLeftAlone()
        {
            var pc = new Fake("0.7.1");
            pc.League.InMatch = true;
            await pc.ForMinutes(30);
            Expect.True(pc.Board.Asked + pc.Setup.Fetched + pc.User.Questions.Count + pc.User.Told.Count == 0, "nothing happens during a match");
            pc.League.InMatch = false;
            pc.Setup.Meanwhile = () => pc.League.InMatch = true;
            await pc.For(4);
            Expect.True(pc.Setup.Fetched == 1 && pc.User.Questions.Count == 0, "a match that begins while it fetches");
            pc.Setup.Meanwhile = delegate { };
            pc.League.InMatch = false;
            await pc.For(4);
            Expect.Same(1, pc.User.Questions.Count, "questions after the match");
        }

        public static async Task AProblemIsTriedAgainLater()
        {
            var pc = new Fake(null);
            await pc.ForMinutes(29);
            Expect.Same(1, pc.Board.Asked, "looks while GitHub can't be reached");
            pc.Board.There = FakeBoard.Says("0.7.1");
            pc.Setup.Offline = true;
            await pc.ForMinutes(29);
            Expect.True(pc.Board.Asked == 2 && pc.Setup.Fetched == 1 && pc.User.Questions.Count == 0, "no question about a file that isn't there");
            pc.Setup.Offline = false;
            pc.Setup.Blocked = true;
            await pc.ForMinutes(5 * 60);
            Expect.SameList(new[] { "Skippr wasn't updated: Windows didn't let the new version start." }, pc.User.Told, "what it says if Windows says no");
            Expect.Same(2, pc.Board.Asked, "looks in six hours");
            await pc.ForMinutes(2 * 60);
            Expect.Same(3, pc.Board.Asked, "looks after six hours");
        }

        public static async Task TheEndEndsTheApp()
        {
            var pc = new Fake("0.7.1", true);
            pc.League.InMatch = true;
            Expect.True(!await pc.For(60), "not during a match");
            pc.League.InMatch = false;
            Expect.True(await pc.For(2), "at the next look");
            pc.League.InMatch = true;
            Expect.True(!await pc.For(2), "a match that began since then is left alone too");
            Expect.True(pc.Setup.Fetched == 0 && pc.User.Questions.Count == 0, "there is no update any more");
            pc.Updates.SayGoodbye();
            Expect.SameList(new[] { "Skippr has ended. Thank you for using it. Your game keeps its normal route, so you can remove Skippr." }, pc.User.Questions, "the last words");
            Expect.Same(1, pc.Setup.Removed, "removals");
        }

        public static async Task ItStaysEndedUntilTheMakerSaysOtherwise()
        {
            var pc = new Fake(null);
            Expect.True(!await pc.Updates.StillEnded() && pc.Board.Asked == 0, "a start that isn't held up");
            pc.Board.Last = FakeBoard.Says("0.7.0", true);
            Expect.True(await pc.Updates.StillEnded(), "offline, what it knew counts");
            pc.Board.There = FakeBoard.Says("0.7.0");
            Expect.True(!await pc.Updates.StillEnded(), "it has begun again");
        }
    }
}

namespace Skippr.Tests.Window
{
    public static class UpdatingTests
    {
        public static void TheInstallerUpdatesAtOnceIfTheUserSaidYes()
        {
            using (var pc = new NewPc("update"))
            {
                Func<Action<SetupWindow>, string> says = before =>
                {
                    var window = new SetupWindow(Screen.Theme, pc.Installer, () => { });
                    Border inside = Screen.Inside(window.Window);
                    before(window);
                    Screen.Pass(0.9);
                    return string.Join(" ", new[] { "Heading", "Problem" }.Select(name => Screen.All<TextBlock>(inside).Single(t => t.Name == name).Text)).Trim();
                };
                Expect.Same("Install Skippr", says(w => w.Update()), "a PC without Skippr is asked, and nothing complains");
                Screen.Wait(pc.Installer.Install(NewPc.Key));
                string server = Path.Combine(pc.Places.Program, "server.txt");
                File.WriteAllText(pc.Places.App, "old");
                Expect.Same("Skippr is updated", says(w => w.Update()), "a PC with Skippr");
                Expect.True(new FileInfo(pc.Places.App).Length > 1000 && File.Exists(server) && !pc.Installer.NeedsKey, "the new app, the server and the key are there");
                pc.League.InMatch = true;
                Expect.Same("Skippr is already installed You are in a match. Finish it first, then try again.", says(w => w.Update()), "during a match it waits, and says why");
            }
        }
    }
}
