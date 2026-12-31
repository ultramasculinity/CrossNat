using System.Net;
using System.Net.Sockets;

namespace CrossNat.Client
{
    internal readonly struct Client
    {
        private readonly UdpClient udp;
        public Client()
        {
            this.udp = new(new IPEndPoint(IPAddress.Any, 0));
        }

        public async ValueTask<bool> Start()
        {
            IPEndPoint me = await new StunClient(udp).GetMappedEndPointAsync();
            IPEndPoint peer = GetPeerAdress(me);

            return default;
        }

        private IPEndPoint GetPeerAdress(IPEndPoint me)
        {
            HttpClient client = new();
            //form correct request and response.
            return default;
        }
    }
}
