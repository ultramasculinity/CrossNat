using System.Net;
using static System.Buffers.Binary.BinaryPrimitives;

namespace CrossNat.Client.Stun;

internal enum StunMessageType : ushort
{
    BindingRequest = 0x0001,
    BindingSuccessResponse = 0x0101,
    BindingErrorResponse = 0x0111
}

internal enum StunAttributeType : ushort
{
    MappedAddress = 0x0001,
    XorMappedAddress = 0x0020
}

internal enum StunAddressFamily : byte
{
    IPv4 = 0x01,
    IPv6 = 0x02
}

internal readonly ref struct StunMessage
{
    public const int HeaderSize = 20;
    public const uint MagicCookie = 0x2112A442;

    private const int TypeOffset = 0;
    private const int LengthOffset = 2;
    private const int CookieOffset = 4;
    private const int TransactionIdOffset = 8;
    private const byte ReservedTypeBits = 0xC0;

    private readonly Span<byte> _buffer;

    public StunMessage(Span<byte> buffer) => _buffer = buffer;

    public StunMessageType Type
    {
        get => (StunMessageType)ReadUInt16BigEndian(_buffer[TypeOffset..]);
        set => WriteUInt16BigEndian(_buffer[TypeOffset..], (ushort)value);
    }

    public ushort Length
    {
        get => ReadUInt16BigEndian(_buffer[LengthOffset..]);
        set => WriteUInt16BigEndian(_buffer[LengthOffset..], value);
    }

    public uint Cookie
    {
        get => ReadUInt32BigEndian(_buffer[CookieOffset..]);
        set => WriteUInt32BigEndian(_buffer[CookieOffset..], value);
    }

    public Span<byte> TransactionId => _buffer[TransactionIdOffset..HeaderSize];

    public Span<byte> XorKey => _buffer[CookieOffset..HeaderSize];

    public StunAttribute FirstAttribute => new(_buffer.Slice(HeaderSize, Length));

    public bool IsValid =>
        _buffer.Length >= HeaderSize &&
        (_buffer[TypeOffset] & ReservedTypeBits) == 0 &&
        Cookie == MagicCookie &&
        _buffer.Length >= HeaderSize + Length;
}

internal readonly ref struct StunAttribute
{
    private const int TypeOffset = 0;
    private const int LengthOffset = 2;
    private const int ValueOffset = 4;
    private const int Alignment = 4;

    private readonly Span<byte> _buffer;

    public StunAttribute(Span<byte> buffer) => _buffer = buffer;

    public StunAttributeType Type => (StunAttributeType)ReadUInt16BigEndian(_buffer[TypeOffset..]);

    public ushort Length => ReadUInt16BigEndian(_buffer[LengthOffset..]);

    public Span<byte> Value => _buffer.Slice(ValueOffset, Length);

    public StunAttribute Next => new(_buffer[Math.Min(PaddedSize, _buffer.Length)..]);

    public bool IsValid => _buffer.Length >= ValueOffset && _buffer.Length >= ValueOffset + Length;

    private int PaddedSize => ValueOffset + ((Length + Alignment - 1) & ~(Alignment - 1));
}

internal readonly ref struct StunXorAddress
{
    private const int FamilyOffset = 1;
    private const int PortOffset = 2;
    private const int AddressOffset = 4;
    private const int IPv4Size = 4;
    private const int IPv6Size = 16;

    private readonly Span<byte> _buffer;

    public StunXorAddress(Span<byte> buffer) => _buffer = buffer;

    public StunAddressFamily Family => (StunAddressFamily)_buffer[FamilyOffset];

    public ushort XorPort => ReadUInt16BigEndian(_buffer[PortOffset..]);

    public Span<byte> XorAddress => _buffer[AddressOffset..];

    public bool IsValid =>
        _buffer.Length >= AddressOffset &&
        ((Family == StunAddressFamily.IPv4 && XorAddress.Length == IPv4Size) ||
         (Family == StunAddressFamily.IPv6 && XorAddress.Length == IPv6Size));

    public IPEndPoint ToEndPoint(ReadOnlySpan<byte> xorKey)
    {
        ushort port = (ushort)(XorPort ^ ReadUInt16BigEndian(xorKey));
        Span<byte> address = stackalloc byte[XorAddress.Length];

        for (int i = 0; i < address.Length; i++)
            address[i] = (byte)(XorAddress[i] ^ xorKey[i]);

        return new IPEndPoint(new IPAddress(address), port);
    }
}