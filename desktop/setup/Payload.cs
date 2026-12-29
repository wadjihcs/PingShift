using System.IO;
using System.Linq;
using Skippr.Infrastructure.Files;

namespace Skippr.Setup
{
    /// <summary>The app's files, which build.ps1 put into the installer.</summary>
    public class Payload
    {
        const string Start = "app/";
        readonly EmbeddedAssets assets;

        public Payload(EmbeddedAssets assets) { this.assets = assets; }

        /// <summary>Whether the app comes with a server. Then every PC needs a key which that server knows.</summary>
        public bool HasServer { get { return assets.Names(Start + ServerFile.Name).Any(); } }

        /// <summary>Writes the files, or only those from one of the app's folders. Returns how many bytes that were.</summary>
        public long WriteTo(string folder, string part = "")
        {
            long size = 0;
            foreach (string name in assets.Names(Start + part))
            {
                string file = Path.Combine(folder, name.Substring(Start.Length).Replace('/', '\\'));
                byte[] content = assets.Bytes(name);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                SafeFiles.Insist(() => File.WriteAllBytes(file, content));
                size += content.Length;
            }
            return size;
        }
    }
}
