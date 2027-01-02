using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Skippr.Domain;
using Skippr.UseCases;

namespace Skippr.Presentation.Tray
{
    /// <summary>The icon next to the clock.</summary>
    public sealed class TrayIcon : IDisposable
    {
        readonly NotifyIcon icon;

        /// <summary>The left and the right mouse button.</summary>
        public event Action Clicked = delegate { }, RightClicked = delegate { };

        /// <summary>program: the file whose icon it shows.</summary>
        public TrayIcon(string program)
        {
            icon = new NotifyIcon { Icon = Small(program), Text = Product.Name };
            icon.MouseUp += (o, e) => { if (e.Button == MouseButtons.Left) Clicked(); else RightClicked(); };
        }

        public void Show() { icon.Visible = true; }
        public void Draw(Status s) { icon.Text = Hint(s); }

        public void Dispose() { icon.Dispose(); }

        /// <summary>What it says under the mouse: the state and the ping of a running match. Windows takes 63 letters at most.</summary>
        public static string Hint(Status s)
        {
            string state = Wording.Title(s);
            return (state.StartsWith(Product.Name) ? state : Product.Name + ": " + state.ToLowerInvariant()) + ", " + (!s.Live ? "no match running" : Wording.Ping(s) == null ? "no answer" : Wording.Ms(Wording.Ping(s).Value));
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, int count);

        // Windows draws each size of the icon as it was made. Shrinking the large one would blur the letter.
        static Icon Small(string program)
        {
            var found = new IntPtr[1];
            return ExtractIconEx(program, 0, null, found, 1) > 0 && found[0] != IntPtr.Zero ? Icon.FromHandle(found[0]) : Icon.ExtractAssociatedIcon(program);
        }
    }
}
