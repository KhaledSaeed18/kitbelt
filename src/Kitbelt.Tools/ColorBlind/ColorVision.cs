namespace Kitbelt.Tools.ColorBlind;

/// <summary>
/// Works out what a color looks like to someone color-blind. The numbers are from Machado, Oliveira and Fernandes,
/// "A Physiologically-based Model for Simulation of Color Vision Deficiency" (2009), for a missing kind of cone.
/// </summary>
internal static class ColorVision
{
    private const int Bytes = 4;
    private const int Steps = 65535;

    // How much light a color value stands for, from 0 to 1, and the other way round.
    private static readonly float[] Light = [.. Enumerable.Range(0, 256).Select(value => (float)ToLight(value / 255.0))];
    private static readonly byte[] Value = [.. Enumerable.Range(0, Steps + 1).Select(step => (byte)Math.Round(ToValue(step / (double)Steps) * 255))];

    /// <summary>What becomes of red, green and blue light. Each line adds up to 1, so gray stays gray.</summary>
    public static IReadOnlyList<float> NoRed { get; } =
        [0.152286f, 1.052583f, -0.204868f, 0.114503f, 0.786281f, 0.099216f, -0.003882f, -0.048116f, 1.051998f];

    public static IReadOnlyList<float> NoGreen { get; } =
        [0.367322f, 0.860646f, -0.227968f, 0.280085f, 0.672501f, 0.047413f, -0.011820f, 0.042940f, 0.968881f];

    public static IReadOnlyList<float> NoBlue { get; } =
        [1.255528f, -0.076749f, -0.178779f, -0.078411f, 0.930809f, 0.147602f, 0.004733f, 0.691367f, 0.303900f];

    /// <summary>Only how bright it is.</summary>
    public static IReadOnlyList<float> NoColor { get; } =
        [0.2126f, 0.7152f, 0.0722f, 0.2126f, 0.7152f, 0.0722f, 0.2126f, 0.7152f, 0.0722f];

    /// <param name="pixels">One byte for each of blue, green and red, and one that isn't used.</param>
    public static byte[] Simulate(byte[] pixels, IReadOnlyList<float> change)
    {
        const int together = 16384;
        float[] part = [.. change];
        var result = new byte[pixels.Length];
        var count = pixels.Length / Bytes;

        Parallel.For(0, (count + together - 1) / together, block =>
        {
            for (var at = block * together * Bytes; at < Math.Min(count, (block + 1) * together) * Bytes; at += Bytes)
            {
                var (red, green, blue) = (Light[pixels[at + 2]], Light[pixels[at + 1]], Light[pixels[at]]);

                result[at + 2] = Encode((part[0] * red) + (part[1] * green) + (part[2] * blue));
                result[at + 1] = Encode((part[3] * red) + (part[4] * green) + (part[5] * blue));
                result[at] = Encode((part[6] * red) + (part[7] * green) + (part[8] * blue));
                result[at + 3] = pixels[at + 3];
            }
        });

        return result;
    }

    /// <summary>A screen can't show less than no light, or more than all of it.</summary>
    private static byte Encode(float light) => Value[(int)((Math.Clamp(light, 0, 1) * Steps) + 0.5f)];

    private static double ToLight(double value) =>
        value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private static double ToValue(double light) =>
        light <= 0.0031308 ? light * 12.92 : (1.055 * Math.Pow(light, 1 / 2.4)) - 0.055;
}
