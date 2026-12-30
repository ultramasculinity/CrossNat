using System.Net;
using System.Net.Sockets;

namespace CrossNat.Client
{
    public static class UdpUtils
    {
        public enum Handshake : byte
        {
            Ping = 0xF3,
            Pong = 0xF4
        }

        public static async Task SendPingsAsync(this UdpClient udp, IPEndPoint peer, int interval = 500, CancellationToken ct = default)
        {
            while (!ct.IsCancellationRequested)
            {
                await udp.SendPingAsync(peer);
                await Task.Delay(TimeSpan.FromMilliseconds(interval), ct);
            }
        }

        public static async Task SendPingAsync(this UdpClient udp, IPEndPoint peer)
        {
            await udp.SendAsync(GetPingData(), peer);
        }

        public static async Task SendPongAsync(this UdpClient udp, IPEndPoint peer)
        {
            await udp.SendAsync(GetPongData(), peer);
        }

        public static async Task<Handshake> RecieveFromPeerAsync(this UdpClient udp, IPEndPoint peer)
        {
            UdpReceiveResult responce = await udp.ReceiveAsync();
            if (responce.RemoteEndPoint.Equals(peer) && responce.Buffer.Length == 1)
            {
                return (Handshake)responce.Buffer[0];
            }
            throw new InvalidOperationException($"Recieved non handhaske packet from {peer.Address}");
        }

        public static byte[] GetPingData()
        {
            return [(byte)Handshake.Ping];
        }

        public static byte[] GetPongData()
        {
            return [(byte)Handshake.Pong];
        }
    }
}
