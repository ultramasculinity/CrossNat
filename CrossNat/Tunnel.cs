using CrossNat.Client.Stun;
using System.Net;
using System.Net.Sockets;
using static CrossNat.Client.UdpUtils;

namespace CrossNat.Client
{
    internal class Tunnel
    {
        public const int PingInterval = 500;
        private readonly UdpClient udp;

        private Tunnel() : this(default) { }
        private Tunnel(UdpClient udp)
        {
            this.udp = udp ?? throw new ArgumentNullException("Non null udp client expected");
        }

        public async Task<bool> SendBytesAsync(byte[] data)
        {
            return await this.udp.SendAsync(data) == data.Length;
        }

        public async Task<byte[]> RecieveBytes()
        {
            return (await this.udp.ReceiveAsync()).Buffer;
        }

        public static async Task<Tunnel> CreateAndInitializeAsync()
        {
            using UdpClient udp = new(new IPEndPoint(IPAddress.Any, 0));
            StunClient stun = new(udp);
            IPEndPoint me = await stun.GetMappedEndPointAsync();
            // now get the peer ip.

            IPEndPoint exitNode = default;
            return await InitializeAsync(udp, exitNode);
        }

        private static async Task<Tunnel> InitializeAsync(UdpClient udp, IPEndPoint peer)
        {
            udp.Client.ReceiveBufferSize = 4 * 1024 * 1024;
            CancellationTokenSource cts = new();

            Task sending = udp.SendPingsAsync(peer, PingInterval, cts.Token);

            while (true)
            {
                Handshake shake = await udp.RecieveFromPeerAsync(peer);// expected to be recieving pings with the same intervals we send them or near.
                if (shake is Handshake.Ping)
                {
                    await udp.SendPongAsync(peer);
                }
                else if (shake is Handshake.Pong)
                {
                    cts.Cancel();
                    await sending;
                    return new Tunnel(udp);
                }
                else
                {
                    throw new InvalidOperationException("Unexpected data recieved from peer");
                }
            }
        }
    }
}
