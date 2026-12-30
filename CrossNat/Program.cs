using CrossNat.Client.Stun;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CrossNat.Client;

internal static class Program
{
    private static readonly (string Host, int Port)[] Servers =
    {
        ("stun.l.google.com", 19302),
        ("stun.cloudflare.com", 3478)
    };

    private static async Task Main()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Any, 0));
        Console.WriteLine($"Local port is : {((IPEndPoint)udp.Client.LocalEndPoint!).Port}");

        StunClient stun = new(udp);
        List<((string Host, int Port) Server, IPEndPoint Mapped)> results = new();

        foreach ((string host, int port) in Servers)
        {
            try
            {
                IPEndPoint mapped = await stun.GetMappedEndPointAsync(host, port);
                Console.WriteLine($"{host}: {mapped}");
                results.Add(((host, port), mapped));
            }
            catch (Exception e) when (e is SocketException or TimeoutException or InvalidDataException)
            {
                Console.WriteLine($"{host}: {e.Message}");
            }
        }

        if (results.Count == 0) return;

        if (results.Select(r => r.Mapped).Distinct().Count() > 1)
            Console.WriteLine("Public Ip is floating");

        Console.WriteLine($"Ip is: {results[0].Mapped}");

        // пока ждём ввод, поддерживаем маппинг
        IPEndPoint? peer;
        using (CancellationTokenSource cts = new())
        {
            Task keepAlive = KeepAliveAsync(stun, results[0].Server, results[0].Mapped, cts.Token);
            peer = await ReadPeerAsync();
            cts.Cancel();
            await keepAlive; // дальше из сокета читает только PeerSession
        }

        if (peer is null) return;

        PeerSession session = new(udp, peer);
        Console.WriteLine("Punching...");

        if (!await session.PunchAsync(TimeSpan.FromMinutes(2)))
        {
            Console.WriteLine("Failed to punch");
            return;
        }

        Console.WriteLine("Punched. Type, /q for exit.");
        await session.ChatAsync();
    }

    private static async Task<IPEndPoint?> ReadPeerAsync()
    {
        while (true)
        {
            Console.Write("Адрес друга (ip:port): ");
            string? line = await Task.Run(Console.ReadLine);
            if (line is null) return null;

            if (IPEndPoint.TryParse(line.Trim(), out IPEndPoint? peer) && peer.Port != 0)
                return peer;
        }
    }

    private static async Task KeepAliveAsync(
        StunClient stun, (string Host, int Port) server, IPEndPoint mapped, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), token);
                IPEndPoint current = await stun.GetMappedEndPointAsync(server.Host, server.Port, token);

                if (!current.Equals(mapped))
                {
                    mapped = current;
                    Console.WriteLine($"\nВнешний адрес изменился: {current}");
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception e) when (e is SocketException or TimeoutException or InvalidDataException)
            {
                // попробуем в следующий раз
            }
        }
    }
}

internal sealed class PeerSession
{
    // первый байт пакета; не пересекается со STUN
    private const byte Punch = 0xF0;
    private const byte PunchAck = 0xF1;
    private const byte Message = 0xF2;
    private const byte Ping = 0xF3;

    private readonly UdpClient _udp;
    private IPEndPoint _peer;

    public PeerSession(UdpClient udp, IPEndPoint peer)
    {
        _udp = udp;
        _peer = peer;
    }

    public async Task<bool> PunchAsync(TimeSpan timeout)
    {
        using CancellationTokenSource cts = new(timeout);
        using CancellationTokenSource sending = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
        try
        {
            while (true)
            {
                byte[] packet = await ReceiveFromPeerAsync(cts.Token);

                if (packet[0] != Punch) return true; // друг нас уже слышит
                await SendAsync(PunchAck);
            }
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            sending.Cancel();
            await sender;
        }
    }

    public async Task ChatAsync()
    {
        using CancellationTokenSource cts = new();
        Task receiver = ReceiveLoopAsync(cts.Token);
        Task pinger = SendPeriodicallyAsync(Ping, TimeSpan.FromSeconds(15), cts.Token);

        while (await Task.Run(Console.ReadLine) is { } line && line != "/q")
            await SendAsync(Message, line);

        cts.Cancel();
        await Task.WhenAll(receiver, pinger);
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        try
        {
            while (true)
            {
                byte[] packet = await ReceiveFromPeerAsync(token);

                if (packet[0] == Punch)
                    await SendAsync(PunchAck); // наш прошлый ack мог потеряться
                else if (packet[0] == Message)
                    Console.WriteLine($"< {Encoding.UTF8.GetString(packet, 1, packet.Length - 1)}");
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task<byte[]> ReceiveFromPeerAsync(CancellationToken token)
    {
        while (true)
        {
            try
            {
                UdpReceiveResult result = await _udp.ReceiveAsync(token);

                if (result.Buffer.Length == 0 || result.Buffer[0] is < Punch or > Ping) continue;
                if (!result.RemoteEndPoint.Address.Equals(_peer.Address)) continue;

                _peer = result.RemoteEndPoint; // порт мог оказаться не тем, что видел STUN
                return result.Buffer;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset)
            {
                // Windows так сообщает об ICMP port unreachable, при пробивке это нормально
            }
        }
    }

    private async Task SendPeriodicallyAsync(byte type, TimeSpan interval, CancellationToken token)
    {
        try
        {
            while (true)
            {
                await SendAsync(type);
                await Task.Delay(interval, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task SendAsync(byte type, string text = "")
    {
        byte[] packet = new byte[1 + Encoding.UTF8.GetByteCount(text)];
        packet[0] = type;
        Encoding.UTF8.GetBytes(text, 0, text.Length, packet, 1);
        await _udp.SendAsync(packet, _peer);
    }
}