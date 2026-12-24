using System.Text.Json;
using System.Xml.Linq;
using Kitbelt.Core;
using Kitbelt.Tools.Images;

namespace Kitbelt.Tools.Tests;

[Collection(Alone.Name)]
public class AppIconsToolTests
{
    private static Picture Square(int size, byte solid = 255) => new("logo.png", [.. Enumerable.Repeat(solid, size * size * 4)], size, size);

    private static PictureSet Make(Picture picture, string system = "everything", string behind = "white") =>
        AppIconsTool.Tool.Make(picture, new Dictionary<string, string> { ["for"] = system, ["behind"] = behind });

    private static Picture Only(PictureSet set, string path) => Assert.Single(set.Files.Single(file => file.Path == path).Pictures);

    [Fact]
    public void Has_every_size_the_four_need()
    {
        var set = Make(Square(64));

        Assert.Equal("logo icons", set.Name);
        Assert.Equal(set.Files.Count, set.Files.Select(file => file.Path).Distinct().Count());
        Assert.All(set.Files.SelectMany(file => file.Pictures), picture => Assert.Equal(picture.Width, picture.Height));
        Assert.Equal([16, 32, 48], set.Files.Single(file => file.Path == "web/favicon.ico").Pictures.Select(picture => picture.Width));
        Assert.Equal([16, 20, 24, 32, 40, 48, 64, 256], set.Files.Single(file => file.Path == "windows/app.ico").Pictures.Select(picture => picture.Width));
        Assert.Equal(1024, Only(set, "ios/AppIcon.appiconset/AppIcon.png").Width);

        foreach (var (screen, icon, layer) in new[] { ("mdpi", 48, 108), ("hdpi", 72, 162), ("xhdpi", 96, 216), ("xxhdpi", 144, 324), ("xxxhdpi", 192, 432) })
        {
            Assert.Equal(icon, Only(set, $"android/res/mipmap-{screen}/ic_launcher.png").Width);
            Assert.Equal(icon, Only(set, $"android/res/mipmap-{screen}/ic_launcher_round.png").Width);
            Assert.Equal(layer, Only(set, $"android/res/mipmap-{screen}/ic_launcher_foreground.png").Width);
        }
    }

    [Theory]
    [InlineData("web")]
    [InlineData("Windows")]
    [InlineData("Android")]
    [InlineData("iOS")]
    public void Only_the_chosen_one(string system)
    {
        var set = Make(Square(8), system);

        Assert.Single(set.About);
        Assert.All(set.Files, file => Assert.StartsWith(system.ToLowerInvariant() + "/", file.Path));
    }

    [Fact]
    public void What_has_to_be_solid_is_solid()
    {
        var set = Make(Square(8, solid: 100), behind: "black");

        Assert.All(
            new[] { "web/apple-touch-icon.png", "web/icon-maskable-512.png", "android/play-store.png", "ios/AppIcon.appiconset/AppIcon.png" },
            path => Assert.False(Only(set, path).IsSeeThrough));
        Assert.True(Only(set, "web/icon-512.png").IsSeeThrough);
        Assert.Contains("#000000", set.Files.Single(file => file.Path.EndsWith("ic_launcher_background.xml")).Text);
    }

    /// <summary>Phones cut everything outside of the circle.</summary>
    [Fact]
    public void Nothing_is_cut_off_and_no_room_is_wasted()
    {
        var set = Make(Square(64), "Android");

        foreach (var file in set.Files.Where(file => file.Path.EndsWith("_foreground.png")))
        {
            Assert.InRange(file.Pictures[0].Reach, 0.285, 33 / 108.0);
        }

        foreach (var file in set.Files.Where(file => file.Path.EndsWith("_round.png")))
        {
            Assert.InRange(file.Pictures[0].Reach, 0.46, 0.5);
        }
    }

    [Fact]
    public void The_color_of_a_solid_image_goes_on_behind_it()
    {
        var red = new Picture("logo.png", [.. Enumerable.Repeat(new byte[] { 0, 0, 255, 255 }, 16).SelectMany(pixel => pixel)], 4, 4);

        Assert.DoesNotContain(
            Only(Make(red, "web"), "web/icon-maskable-512.png").Pixels.Chunk(4), pixel => !pixel.SequenceEqual(red.Pixels[..4]));
        Assert.Contains("#FF0000", Make(red, "Android").Files.Single(file => file.Path.EndsWith("ic_launcher_background.xml")).Text);
    }

    [Fact]
    public void The_other_files_can_be_read_and_name_files_that_are_there()
    {
        var set = Make(Square(8));
        var text = set.Files.Where(file => file.Text is not null).ToDictionary(file => file.Path, file => file.Text!);
        var manifest = JsonDocument.Parse(text["web/site.webmanifest"]).RootElement.GetProperty("icons").EnumerateArray();

        Assert.All(manifest, icon => Assert.Equal($"{Only(set, "web/" + icon.GetProperty("src").GetString()).Width}x", icon.GetProperty("sizes").GetString()![..4]));
        Assert.Equal("AppIcon.png", JsonDocument.Parse(text["ios/AppIcon.appiconset/Contents.json"]).RootElement.GetProperty("images")[0].GetProperty("filename").GetString());
        Assert.All(text.Where(file => file.Key.EndsWith(".xml")), file => XDocument.Parse(file.Value));
    }

    [Theory]
    [InlineData(1023, true)]
    [InlineData(1024, false)]
    public void Says_when_the_image_is_small(int size, bool isSmall) =>
        Assert.Equal(isSmall, Make(Square(size), "Windows").Note is not null);

    [Fact]
    public void An_empty_image_is_no_problem() => Make(Square(4, solid: 0), "Android");
}
