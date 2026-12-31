using System.Net;
using System.Net.Sockets;
using static CrossNat.Client.UdpUtils;

namespace CrossNat.Client
{
    internal class Tunnel
    {
        public const int PingInterval = 500;
        private readonly UdpClient udp;
        private readonly IPEndPoint peer;

        private Tunnel() : this(default, default) { }
        private Tunnel(UdpClient udp, IPEndPoint peer)
        {
            this.udp = udp ?? throw new ArgumentNullException(nameof(udp));
            this.peer = peer ?? throw new ArgumentNullException(nameof(peer));
        }

        public async ValueTask<bool> SendBytesAsync(byte[] data)
        {
            return await this.udp.SendAsync(data, this.peer) == data.Length;
        }

        public async ValueTask<byte[]> RecieveBytes()
        {
            return (await this.udp.ReceiveAsync()).Buffer;
        }

        public static async ValueTask<Tunnel> InitializeAsync(UdpClient udp, IPEndPoint peer)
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
                    return new Tunnel(udp, peer);
                }
                else { }
            }
        }
    }
}
