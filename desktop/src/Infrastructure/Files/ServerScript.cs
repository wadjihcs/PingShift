using System;

namespace Skippr.Infrastructure.Files
{
    /// <summary>
    /// The text that sets up a new server by itself. It holds this PC's key and pathrelay's source, and is pasted into the box for
    /// start-up scripts when the server is created. Without the key it updates a server that is already set up.
    /// </summary>
    public class ServerScript
    {
        readonly EmbeddedAssets assets;

        public ServerScript(EmbeddedAssets assets) { this.assets = assets; }

        /// <summary>key: this PC's key, or nothing for an update. detour: the database's address, or null.</summary>
        public string For(string key, string detour)
        {
            string source = Convert.ToBase64String(assets.Bytes("pathrelay.tgz"), Base64FormattingOptions.InsertLineBreaks);
            return assets.Text("setup.sh").Replace("@KEY@", key).Replace("@SOURCE@", source).Replace("@DETOUR@", detour ?? "").Replace("\r\n", "\n");
        }
    }
}
