using System;
using System.IO;
using Skippr.Domain;

namespace Skippr.Infrastructure.Files
{
    /// <summary>Where this user's settings and key are kept: outside the app's folder, so that neither ends up on GitHub.</summary>
    public static class DataFolder
    {
        public static string Find() { return Find(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)); }

        /// <summary>
        /// A folder with the app's former name gets the new one. If Windows refuses that, it is used as it is: the server only knows
        /// the key inside, so a fresh folder would cut this PC off.
        /// </summary>
        public static string Find(string place)
        {
            string now = Path.Combine(place, Product.Name), former = Path.Combine(place, Product.FormerName);
            if (Directory.Exists(now) || !Directory.Exists(former)) return now;
            return SafeFiles.Try(() => Directory.Move(former, now)) ? now : former;
        }
    }
}
