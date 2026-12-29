using System.Collections.Generic;
using System.IO;

namespace Skippr.Infrastructure.Files
{
    /// <summary>A text file with one name=value on each line. Lines that don't look like that are skipped.</summary>
    class ValueFile
    {
        readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public ValueFile(IEnumerable<string> lines)
        {
            foreach (string line in lines)
            {
                int i = line.IndexOf('=');
                if (i > 0) values[line.Substring(0, i)] = line.Substring(i + 1).Trim();
            }
        }

        public static ValueFile Read(string file) { return new ValueFile(File.Exists(file) ? File.ReadAllLines(file) : new string[0]); }

        /// <summary>A value, or "" if the file doesn't have it.</summary>
        public string this[string name]
        {
            get
            {
                string value;
                return values.TryGetValue(name, out value) ? value : "";
            }
        }
    }
}
