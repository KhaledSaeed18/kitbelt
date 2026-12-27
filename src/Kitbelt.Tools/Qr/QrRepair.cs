namespace Kitbelt.Tools.Qr;

/// <summary>Finds and mends the wrong bytes of a block, with those that were added for it (Reed-Solomon).</summary>
internal static class QrRepair
{
    private static readonly byte[] Powers = new byte[255];
    private static readonly byte[] Logs = new byte[256];

    static QrRepair()
    {
        byte value = 1;

        for (var power = 0; power < 255; power++)
        {
            Powers[power] = value;
            Logs[value] = (byte)power;
            value = QrCorrection.Multiply(value, 2);
        }
    }

    /// <param name="block">Is mended in place.</param>
    /// <param name="each">How many of its last bytes are there to repair it.</param>
    /// <returns>False when more is wrong than can be mended.</returns>
    public static bool Mend(byte[] block, int each)
    {
        var signs = Signs(block, each);

        if (signs.All(sign => sign == 0))
        {
            return true;
        }

        // The shortest rule that explains the signs has a zero at each wrong byte (Berlekamp-Massey).
        var rule = new byte[each + 1];
        var before = new byte[each + 1];
        rule[0] = before[0] = 1;
        var (length, gap, last) = (0, 1, (byte)1);

        for (var at = 0; at < each; at++)
        {
            var wrong = signs[at];

            for (var step = 1; step <= length; step++)
            {
                wrong ^= Times(rule[step], signs[at - step]);
            }

            if (wrong == 0)
            {
                gap++;
                continue;
            }

            var kept = (byte[])rule.Clone();
            var factor = Times(wrong, Inverse(last));

            for (var step = 0; step + gap <= each; step++)
            {
                rule[step + gap] ^= Times(factor, before[step]);
            }

            if (2 * length <= at)
            {
                (length, before, last, gap) = (at + 1 - length, kept, wrong, 1);
            }
            else
            {
                gap++;
            }
        }

        if (length > each / 2)
        {
            return false;
        }

        var places = Enumerable.Range(0, block.Length).Where(power => Value(rule, Powers[(255 - power) % 255]) == 0).ToArray();

        if (places.Length != length)
        {
            return false;
        }

        // How far each one is off (Forney).
        var sizes = new byte[each];

        for (var first = 0; first < each; first++)
        {
            for (var second = 0; first + second < each; second++)
            {
                sizes[first + second] ^= Times(signs[first], rule[second]);
            }
        }

        foreach (var power in places)
        {
            var inverse = Powers[(255 - power) % 255];
            byte slope = 0;

            for (var step = 1; step <= each; step += 2)
            {
                slope ^= Times(rule[step], Powers[Logs[inverse] * (step - 1) % 255]);
            }

            if (slope == 0)
            {
                return false;
            }

            block[block.Length - 1 - power] ^= Times(Powers[power], Times(Value(sizes, inverse), Inverse(slope)));
        }

        return Signs(block, each).All(sign => sign == 0);
    }

    /// <summary>All zero when nothing is wrong.</summary>
    private static byte[] Signs(byte[] block, int each) =>
        [.. Enumerable.Range(0, each).Select(power => block.Aggregate((byte)0, (sum, part) => (byte)(Times(sum, Powers[power]) ^ part)))];

    private static byte Value(byte[] parts, byte place)
    {
        byte sum = 0;

        for (var at = parts.Length - 1; at >= 0; at--)
        {
            sum = (byte)(Times(sum, place) ^ parts[at]);
        }

        return sum;
    }

    private static byte Times(byte first, byte second) => first == 0 || second == 0 ? (byte)0 : Powers[(Logs[first] + Logs[second]) % 255];

    private static byte Inverse(byte value) => Powers[(255 - Logs[value]) % 255];
}
