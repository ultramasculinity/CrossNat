namespace CrossNat.Contracts
{
    public class IpDto
    {
        public string Ip { get; set; }
        public string Port { get; set; }
        public override int GetHashCode()
        {
            return (Ip?.GetHashCode() ^ Port?.GetHashCode()) ?? 0;
        }
    }
}
