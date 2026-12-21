using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class AccentShadesTests
{
    private static readonly Rgb White = new(255, 255, 255);
    private static readonly Rgb Black = new(0, 0, 0);

    [Fact]
    public void Any_accent_can_be_read()
    {
        var random = new Random(1);
        var colors = Look.Accents.Select(choice => Rgb.FromHex(choice.Value)).OfType<Rgb>()
            .Concat([White, Black, Rgb.FromHex("#d9634a")!.Value])
            .Concat(Enumerable.Range(0, 20_000).Select(_ => Random(random)));

        foreach (var color in colors)
        {
            var shades = AccentShades.From(color);

            Assert.True(Rgb.Contrast(shades.Light2, Black) >= 4.5, $"{color}: black on a button in dark mode");
            Assert.True(Rgb.Contrast(shades.Dark1, White) >= 4.5, $"{color}: white on a button in light mode");
            Assert.True(Rgb.Contrast(shades.Base, White) >= 4.5, $"{color}: selected text");
            Assert.True(Rgb.Contrast(shades.Light3, Rgb.FromHex("#333333")!.Value) >= 4.5, $"{color}: text on dark");
            Assert.True(Rgb.Contrast(shades.Dark2, Rgb.FromHex("#e3ddd3")!.Value) >= 4.5, $"{color}: text on light");
        }

        static Rgb Random(Random random) =>
            new((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
    }

    [Fact]
    public void An_accent_that_can_be_read_stays_as_it_is()
    {
        var terracotta = Rgb.FromHex("#d9634a")!.Value;

        Assert.Equal(terracotta, AccentShades.From(terracotta).Light2);
    }
}
