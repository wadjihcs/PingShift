using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Files
{
    /// <summary>The files that build.ps1 puts into the program.</summary>
    public class EmbeddedAssets : IAssets
    {
        static readonly Assembly Own = Assembly.GetExecutingAssembly();

        /// <summary>The program's own file.</summary>
        public static string Program { get { return Own.Location; } }

        public Stream Open(string name)
        {
            Stream found = Own.GetManifestResourceStream(name);
            if (found == null) throw new InvalidOperationException("The program was built without " + name);
            return found;
        }

        /// <summary>The names of all files that begin like this.</summary>
        public IEnumerable<string> Names(string start) { return Own.GetManifestResourceNames().Where(n => n.StartsWith(start, StringComparison.Ordinal)); }

        public string Text(string name) { using (var r = new StreamReader(Open(name))) return r.ReadToEnd(); }

        public IEnumerable<string> Lines(string name) { return Text(name).Split('\n').Select(l => l.Trim()); }

        public byte[] Bytes(string name)
        {
            using (Stream s = Open(name))
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
    }
}
