using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Skippr.Domain;
using Skippr.Infrastructure.Files;

namespace Skippr.Infrastructure.Updates
{
    /// <summary>
    /// Reads notices, and only those that Skippr's maker signed. The key that signs is on the maker's PC alone. This one can only check,
    /// so nobody else can pass a program off as an update, whatever happens to the page it comes from. release.ps1 writes the notices.
    /// </summary>
    public class Seal
    {
        public const string KeyName = "release-key.xml";
        const string Signature = "signature=";
        const int MostBytes = 50 * 1024 * 1024;
        readonly string key;

        /// <summary>key: the public half, as .NET writes it in XML.</summary>
        public Seal(string key) { this.key = key; }

        /// <summary>The notice in a text, or null if there is none, or if it isn't genuine.</summary>
        public Notice Read(string text)
        {
            // Git and editors change the ends of lines, which mean nothing.
            string plain = text.Replace("\r\n", "\n");
            int end = plain.IndexOf("\n" + Signature, StringComparison.Ordinal) + 1;
            if (end == 0 || !IsGenuine(plain.Substring(0, end), plain.Substring(end + Signature.Length).Trim())) return null;
            var said = new ValueFile(plain.Substring(0, end).Split('\n'));
            int number, size;
            Version newest;
            bool complete = int.TryParse(said["number"], out number) & Version.TryParse(said["version"], out newest) & int.TryParse(said["size"], out size);
            return complete && size > 0 && size <= MostBytes ? new Notice(number, newest, size, said["sha256"], said["state"] == "ended") : null;
        }

        bool IsGenuine(string said, string signature)
        {
            try
            {
                using (var rsa = new RSACryptoServiceProvider { PersistKeyInCsp = false })
                {
                    rsa.FromXmlString(key);
                    return rsa.VerifyData(Encoding.UTF8.GetBytes(said), "SHA256", Convert.FromBase64String(signature));
                }
            }
            catch (FormatException) { return false; }
            catch (CryptographicException) { return false; }
        }

        /// <summary>Whether a file is the one a notice speaks of.</summary>
        public static bool Fits(byte[] file, Notice notice)
        {
            if (file.Length != notice.Size) return false;
            using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(file).Select(b => b.ToString("x2"))) == notice.Hash;
        }
    }
}
