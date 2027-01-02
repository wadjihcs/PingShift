using System;
using System.IO;
using System.Net;
using Skippr.Domain;

namespace Skippr.Infrastructure.Updates
{
    /// <summary>Gets a small file from the internet.</summary>
    static class Download
    {
        static readonly TimeSpan Patience = TimeSpan.FromSeconds(10), Altogether = TimeSpan.FromMinutes(3);

        /// <summary>Returns null if it can't be had, or if it is larger than this many bytes.</summary>
        public static byte[] Get(string address, int most)
        {
            // Programs for this .NET don't offer it by themselves, and GitHub takes nothing older.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            DateTime end = DateTime.UtcNow + Altogether;
            try
            {
                var ask = (HttpWebRequest)WebRequest.Create(address);
                ask.UserAgent = Product.Name;
                ask.Timeout = ask.ReadWriteTimeout = (int)Patience.TotalMilliseconds;
                using (WebResponse answer = ask.GetResponse())
                using (Stream from = answer.GetResponseStream())
                using (var to = new MemoryStream())
                {
                    var part = new byte[64 * 1024];
                    for (int n; (n = from.Read(part, 0, part.Length)) > 0;)
                    {
                        to.Write(part, 0, n);
                        if (to.Length > most || DateTime.UtcNow > end) return null;
                    }
                    return to.ToArray();
                }
            }
            catch (WebException) { return null; }
            catch (IOException) { return null; }
        }
    }
}
