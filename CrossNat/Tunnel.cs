using CrossNat.Client.Stun;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace CrossNat.Client
{
    internal class Tunnel
    {
        private readonly UdpClient udp;

        public Tunnel(UdpClient udp)
        {
            this.udp = udp;
        }


        public static async Task<Tunnel> CreateAsync(UdpClient udp, IPEndPoint peer)
        {

        }
    }
}
