using System;
using System.IO;

namespace PingShift.Infrastructure.Files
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
    }
}
