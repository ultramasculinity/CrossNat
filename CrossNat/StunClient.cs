using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace CrossNat.Client.Stun;

internal sealed class StunClient
{
    private static readonly (string Host, int Port)[] Servers =
{
        ("stun.l.google.com", 19302),
        ("stun.cloudflare.com", 3478)
    };
    private const int Attempts = 3;
    private static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(1);

    private readonly UdpClient _udp;

    public StunClient(UdpClient udp) => _udp = udp;

    public async Task<IPEndPoint> GetMappedEndPointAsync()
    {
        List<IPEndPoint> ips = [];
        foreach ((string host, int port) in Servers)
        {
            ips.Add(await this.GetMappedEndPointAsync(host, port, CancellationToken.None));
        }
        IPEndPoint prev = null;

        for (int i = 0; i < ips.Count; i++)
        {
            if (prev is null || prev.Equals(ips[i]))
            {
                prev = ips[i];
            }
            else
            {
                throw new InvalidOperationException("Public Ip seems to be floating. You may be behing symmetric NAT.");
            }
        }

        return prev ?? throw new InvalidOperationException("Zero public ip's found");
    }

    public async Task<IPEndPoint> GetMappedEndPointAsync(
        string host, int port, CancellationToken token = default)
    {
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, token);
        IPEndPoint server = new(addresses[0], port);
        byte[] request = CreateRequest();

        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            await _udp.SendAsync(request, server, token);

            using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            cts.CancelAfter(AttemptTimeout);

            try
            {
                while (true)
                {
                    UdpReceiveResult result = await _udp.ReceiveAsync(cts.Token);

                    if (TryReadResponse(result.Buffer, request, out IPEndPoint? mapped))
                    {
                        return mapped;
                    }
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {

            }
        }

        throw new TimeoutException($"STUN {host}:{port} не ответил");
    }

    private static byte[] CreateRequest()
    {
        byte[] buffer = new byte[StunMessage.HeaderSize];

        StunMessage request = new(buffer)
        {
            Type = StunMessageType.BindingRequest,
            Length = 0,
            Cookie = StunMessage.MagicCookie
        };
        RandomNumberGenerator.Fill(request.TransactionId);

        return buffer;
    }

    private static bool TryReadResponse(
        Span<byte> datagram, Span<byte> sent, [NotNullWhen(true)] out IPEndPoint? mapped)
    {
        mapped = null;
        StunMessage response = new(datagram);

        if (!response.IsValid ||
            response.Type != StunMessageType.BindingSuccessResponse ||
            !response.TransactionId.SequenceEqual(new StunMessage(sent).TransactionId))
        {
            return false;
        }

        for (StunAttribute attribute = response.FirstAttribute; attribute.IsValid; attribute = attribute.Next)
        {
            if (attribute.Type != StunAttributeType.XorMappedAddress) continue;

            StunXorAddress address = new(attribute.Value);
            if (!address.IsValid) continue;

            mapped = address.ToEndPoint(response.XorKey);
            return true;
        }

        throw new InvalidDataException("В ответе нет XOR-MAPPED-ADDRESS");
    }
}