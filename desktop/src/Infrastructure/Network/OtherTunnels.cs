using System;
using System.Collections.Generic;
using System.Linq;
using PingShift.UseCases.Ports;

namespace PingShift.Infrastructure.Network
{
    /// <summary>Finds other programs' tunnels by the names of their network cards.</summary>
    public class OtherTunnels : IOtherTunnels
    {
        // A part of the card's name, and what the user knows the program as.
        static readonly Dictionary<string, string> Known = new Dictionary<string, string> { { "ShadowPing", "ShadowPing" }, { "CloudflareWARP", "Cloudflare" } };

        public string Find()
        {
            List<string> cards = NetworkCards.Find(all => all.Where(c => c.IsUp()).Select(c => c.Name + " " + c.Description));
            return Known.Where(k => cards.Any(c => c.IndexOf(k.Key, StringComparison.OrdinalIgnoreCase) >= 0)).Select(k => k.Value).FirstOrDefault();
        }
    }
}
