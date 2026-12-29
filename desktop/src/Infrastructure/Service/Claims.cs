using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using PingShift.Domain;
using PingShift.Infrastructure.Network;

namespace PingShift.Infrastructure.Service
{
    /// <summary>
    /// The addresses this PC takes over, on the network card that only exists inside Windows (loopback). It needs no driver: only a
    /// program with full rights may add addresses, and that is all the service does.
    /// </summary>
    public class Claims
    {
        readonly Networks riot;

        public Claims(Networks riot) { this.riot = riot; }

        /// <summary>Riot's addresses that this PC has right now.</summary>
        public List<string> Now
        {
            get { return NetworkCards.Find(all => all.Where(c => c.IsLoopback()).SelectMany(c => c.GetIPProperties().UnicastAddresses).Select(a => a.Address.ToString()).Where(riot.Contain)); }
        }

        /// <summary>Takes an address. Windows forgets it at the next restart, whatever happens.</summary>
        public void Add(string address)
        {
            int error = Change(address, true);
            if (error != 0 && error != AlreadyThere) throw new Win32Exception(error);
        }

        /// <summary>Gives every address back. From then on the game's packets take their normal route.</summary>
        public void Clear() { foreach (string a in Now) Change(a, false); }

        const int AlreadyThere = 5010;

        // MIB_UNICASTIPADDRESS_ROW is 80 bytes. These are the places of the fields that matter.
        const int Size = 80, Family = 0, Address = 4, Interface = 40, Prefix = 60, SkipAsSource = 61, State = 64;

        static int Change(string address, bool add)
        {
            IntPtr row = Marshal.AllocHGlobal(Size);
            try
            {
                InitializeUnicastIpAddressEntry(row);
                Marshal.WriteInt16(row, Family, 2);                                         // IPv4
                Marshal.Copy(IPAddress.Parse(address).GetAddressBytes(), 0, row + Address, 4);
                Marshal.WriteInt32(row, Interface, NetworkInterface.LoopbackInterfaceIndex);
                Marshal.WriteByte(row, Prefix, 32);
                Marshal.WriteByte(row, SkipAsSource, 1);                                    // nothing else leaves from this address
                Marshal.WriteInt32(row, State, 4);                                          // usable at once
                return add ? CreateUnicastIpAddressEntry(row) : DeleteUnicastIpAddressEntry(row);
            }
            finally { Marshal.FreeHGlobal(row); }
        }

        [DllImport("iphlpapi.dll")] static extern void InitializeUnicastIpAddressEntry(IntPtr row);
        [DllImport("iphlpapi.dll")] static extern int CreateUnicastIpAddressEntry(IntPtr row);
        [DllImport("iphlpapi.dll")] static extern int DeleteUnicastIpAddressEntry(IntPtr row);
    }
}
