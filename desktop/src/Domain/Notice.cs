using System;

namespace Skippr.Domain
{
    /// <summary>What Skippr's maker tells every PC: which version is the newest, and whether Skippr has ended.</summary>
    public class Notice
    {
        /// <summary>Counts up. The highest one counts, so that nobody can bring back an old notice.</summary>
        public readonly int Number;
        public readonly Version Newest;
        /// <summary>The update's size in bytes, and its SHA-256 in small hexadecimal letters. Only the file that has both is the update.</summary>
        public readonly int Size;
        public readonly string Hash;
        /// <summary>Nobody may start Skippr any more.</summary>
        public readonly bool Ended;

        public Notice(int number, Version newest, int size, string hash, bool ended)
        {
            Number = number;
            Newest = newest;
            Size = size;
            Hash = hash;
            Ended = ended;
        }
    }
}
