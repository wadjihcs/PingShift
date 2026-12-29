using System;
using System.IO;
using System.Threading;

namespace Skippr.Infrastructure.Files
{
    /// <summary>Files can be locked or forbidden at any moment. Whoever uses one says here what counts instead.</summary>
    static class SafeFiles
    {
        public static T Try<T>(Func<T> step, Func<Exception, T> otherwise)
        {
            try { return step(); }
            catch (IOException e) { return otherwise(e); }
            catch (UnauthorizedAccessException e) { return otherwise(e); }
        }

        public static T Try<T>(Func<T> step, T otherwise) { return Try(step, e => otherwise); }

        public static bool Try(Action step) { return Try(() => { step(); return true; }, false); }

        /// <summary>For a file that another program is just letting go of. Tries for five seconds; after that a failure counts.</summary>
        public static void Insist(Action step)
        {
            for (int i = 0; i < 20; i++)
            {
                if (Try(step)) return;
                Thread.Sleep(250);
            }
            step();
        }
    }
}
