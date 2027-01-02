using System.IO;
using System.Text;
using System.Threading.Tasks;
using Skippr.Domain;
using Skippr.Infrastructure.Files;
using Skippr.UseCases.Ports;

namespace Skippr.Infrastructure.Updates
{
    /// <summary>The notice is a small signed text in Skippr's public code. The newest one that was seen is kept, for a PC that is offline.</summary>
    public class NoticeBoard : INoticeBoard
    {
        /// <summary>Only works while the code on GitHub is public.</summary>
        public const string Address = "https://raw.githubusercontent.com/wadjihcs/Skippr/main/release/notice.txt";
        const int MostBytes = 4096;
        readonly string address, file;
        readonly Seal seal;

        /// <summary>folder: where the newest notice is kept.</summary>
        public NoticeBoard(string address, string folder, Seal seal)
        {
            this.address = address;
            this.seal = seal;
            file = Path.Combine(folder, "notice.txt");
            Last = seal.Read(SafeFiles.Try(() => File.Exists(file) ? File.ReadAllText(file) : "", ""));
        }

        public Notice Last { get; private set; }

        public async Task<bool> Ask()
        {
            string text = Encoding.UTF8.GetString(await Task.Run(() => Download.Get(address, MostBytes)) ?? new byte[0]);
            Notice found = seal.Read(text);
            if (found == null) return false;
            if (Last != null && found.Number <= Last.Number) return true;
            Last = found;
            SafeFiles.Try(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, text);
            });
            return true;
        }
    }
}
