using System.Text;

namespace Kitbelt.Tools.Qr;

/// <summary>A text as the bits of a QR code. Digits and capital letters take less room than the rest.</summary>
internal sealed class QrText
{
    private const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    private readonly string _text;
    private readonly byte[] _bytes;
    private readonly Kind _kind;

    public QrText(string text)
    {
        _text = text;
        _bytes = Encoding.UTF8.GetBytes(text);
        _kind = text.All(char.IsAsciiDigit) ? Kind.Digits : text.All(Capitals.Contains) ? Kind.Capitals : Kind.Bytes;
    }

    private enum Kind
    {
        Digits,
        Capitals,
        Bytes,
    }

    private int Length => _kind == Kind.Bytes ? _bytes.Length : _text.Length;

    /// <summary>How many bits it takes, with what comes before the text.</summary>
    public int BitsIn(int version) => 4 + LengthBits(version) + _kind switch
    {
        Kind.Digits => (Length / 3 * 10) + (Length % 3) switch { 1 => 4, 2 => 7, _ => 0 },
        Kind.Capitals => (Length / 2 * 11) + (Length % 2 * 6),
        _ => Length * 8,
    };

    /// <param name="room">How many bytes there are to fill.</param>
    public byte[] Write(int version, int room)
    {
        var bits = new List<bool>(room * 8);
        Add(1 << (int)_kind, 4);
        Add(Length, LengthBits(version));

        switch (_kind)
        {
            case Kind.Digits:
                foreach (var part in _text.Chunk(3))
                {
                    Add(int.Parse(part), (part.Length * 3) + 1);
                }

                break;
            case Kind.Capitals:
                foreach (var pair in _text.Chunk(2))
                {
                    var first = Capitals.IndexOf(pair[0]);
                    Add(pair.Length == 2 ? (first * 45) + Capitals.IndexOf(pair[1]) : first, pair.Length == 2 ? 11 : 6);
                }

                break;
            default:
                foreach (var part in _bytes)
                {
                    Add(part, 8);
                }

                break;
        }

        // Up to four zeros say that it is over. What is still free gets two bytes in turn.
        Add(0, Math.Min(4, (room * 8) - bits.Count));
        Add(0, (8 - (bits.Count % 8)) % 8);

        for (var filler = 0xEC; bits.Count < room * 8; filler ^= 0xEC ^ 0x11)
        {
            Add(filler, 8);
        }

        return [.. bits.Chunk(8).Select(eight => (byte)eight.Aggregate(0, (value, bit) => (value << 1) | (bit ? 1 : 0)))];

        void Add(int value, int count)
        {
            for (var at = count - 1; at >= 0; at--)
            {
                bits.Add(((value >> at) & 1) != 0);
            }
        }
    }

    private int LengthBits(int version)
    {
        var step = version < 10 ? 0 : version < 27 ? 1 : 2;

        return _kind switch
        {
            Kind.Digits => 10 + (step * 2),
            Kind.Capitals => 9 + (step * 2),
            _ => step == 0 ? 8 : 16,
        };
    }
}
