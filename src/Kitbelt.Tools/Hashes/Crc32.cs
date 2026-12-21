using System.Buffers.Binary;

namespace Kitbelt.Tools.Hashes;

/// <summary>
/// The checksum of ZIP, PNG and Ethernet. It finds damage, but anyone can make two texts with the same one.
/// </summary>
internal sealed class Crc32
{
    private static readonly uint[] Table = MakeTable();

    private uint _value = uint.MaxValue;

    public void Append(ReadOnlySpan<byte> bytes)
    {
        var value = _value;

        foreach (var next in bytes)
        {
            value = Table[(byte)(value ^ next)] ^ (value >> 8);
        }

        _value = value;
    }

    /// <summary>Four bytes, with the highest first, as tools write it.</summary>
    public byte[] Result()
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, ~_value);

        return bytes;
    }

    private static uint[] MakeTable()
    {
        var table = new uint[256];

        for (uint at = 0; at < 256; at++)
        {
            var value = at;

            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            }

            table[at] = value;
        }

        return table;
    }
}
