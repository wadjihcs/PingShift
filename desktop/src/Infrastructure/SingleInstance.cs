using System;
using System.Threading;
using Skippr.Domain;

namespace Skippr.Infrastructure
{
    /// <summary>Only one copy of the app runs at a time. Through this, a second copy and the installer reach the one that does.</summary>
    public sealed class SingleInstance : IDisposable
    {
        const string One = ".SingleInstance", ShowWish = ".Show", QuitWish = ".Quit";
        readonly Mutex mutex;
        readonly EventWaitHandle show, quit;

        /// <summary>Whether this is the copy that runs.</summary>
        public readonly bool First;

        public SingleInstance(string name = Product.Name)
        {
            mutex = new Mutex(true, name + One, out First);
            show = new EventWaitHandle(false, EventResetMode.AutoReset, name + ShowWish);
            quit = new EventWaitHandle(false, EventResetMode.AutoReset, name + QuitWish);
        }

        /// <summary>Asks the copy that runs to open its window.</summary>
        public void Show() { show.Set(); }

        /// <summary>What to do when another program asks for something. Neither is called on the window's own thread.</summary>
        public void Listen(Action onShow, Action onQuit)
        {
            ThreadPool.RegisterWaitForSingleObject(show, (o, timedOut) => onShow(), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (o, timedOut) => onQuit(), null, -1, false);
        }

        public static bool Runs(string name = Product.Name)
        {
            Mutex found;
            if (!Mutex.TryOpenExisting(name + One, out found)) return false;
            found.Dispose();
            return true;
        }

        /// <summary>Asks the copy that runs to quit, and waits until it has. Returns false if it is still there after that.</summary>
        public static bool Quit(string name = Product.Name)
        {
            EventWaitHandle wish;
            if (!EventWaitHandle.TryOpenExisting(name + QuitWish, out wish)) return !Runs(name);    // older versions don't know this wish
            using (wish) wish.Set();
            for (int i = 0; i < 100 && Runs(name); i++) Thread.Sleep(100);
            return !Runs(name);
        }

        public void Dispose()
        {
            show.Dispose();
            quit.Dispose();
            mutex.Dispose();
        }
    }
}
