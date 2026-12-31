using System.Net;

namespace CrossNat.Client;

internal static class Program
{
    public static async ValueTask Main()
    {
        IPAddress ip = IPAddress.Parse("192.168.1.1");
        IPEndPoint ie = new IPEndPoint(ip, 80);

        string serialized = ie.ToString();
        IPEndPoint clone = IPEndPoint.Parse(serialized);
        Console.WriteLine(serialized);
        Console.WriteLine(clone.Equals(ie));
        Console.Read();
    }
}