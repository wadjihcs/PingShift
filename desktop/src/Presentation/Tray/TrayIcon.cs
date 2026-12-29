using System;
using System.Drawing;
using System.Windows.Forms;
using PingShift.Domain;
using PingShift.UseCases;

namespace PingShift.Presentation.Tray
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
            icon = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(program), Text = Product.Name };
            icon.MouseUp += (o, e) => { if (e.Button == MouseButtons.Left) Clicked(); else RightClicked(); };
        }

        public void Show() { icon.Visible = true; }
        public void Draw(Status s) { icon.Text = Product.Name + ": " + (s.Live ? Wording.Ping(s) : "no match running"); }
        public void Dispose() { icon.Dispose(); }
    }
}
