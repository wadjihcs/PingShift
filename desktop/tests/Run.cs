using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace PingShift.Tests
{
    /// <summary>
    /// Runs the tests of one kind: every public method of the classes in PingShift.Tests.(kind). A test fails by throwing.
    /// Started by test.ps1.
    /// </summary>
    static class Run
    {
        /// <summary>An empty folder of this run's own, and the folder with the built app.</summary>
        public static string Folder, App;

        [STAThread]
        static int Main(string[] args)
        {
            Folder = System.IO.Path.GetFullPath(args[1]);
            App = System.IO.Path.GetFullPath(args[2]);
            List<MethodInfo> tests = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.Namespace == "PingShift.Tests." + args[0] && t.IsPublic)
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)).ToList();
            int failed = tests.Count(t => !Passes(t));
            Console.WriteLine(args[0] + ": " + (tests.Count - failed) + " of " + tests.Count + " tests passed");
            return failed == 0 && tests.Count > 0 ? 0 : 1;
        }

        static bool Passes(MethodInfo test)
        {
            try
            {
                var task = test.Invoke(null, null) as Task;
                if (task != null && !task.Wait(60000)) throw new TimeoutException("It didn't end within a minute.");
                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine("FAILED " + test.DeclaringType.Name + "." + test.Name + ": " + e.GetBaseException().Message);
                return false;
            }
        }
    }

    static class Expect
    {
        public static void Same<T>(T expected, T actual, string what = "")
        {
            if (!Equals(expected, actual)) throw new InvalidOperationException(what + " should be '" + expected + "', but is '" + actual + "'");
        }

        public static void SameList<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what = "") { Same(string.Join(", ", expected), string.Join(", ", actual), what); }

        public static void True(bool fact, string what) { if (!fact) throw new InvalidOperationException("Not true: " + what); }

        /// <summary>Waits for something that takes a moment.</summary>
        public static void Soon(Func<bool> fact, int seconds, string what)
        {
            for (int i = 0; i < seconds * 20 && !fact(); i++) Thread.Sleep(50);
            True(fact(), what);
        }
    }
}
