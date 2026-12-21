using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class LookTests
{
    [Fact]
    public void Leaves_everything_to_windows_at_first()
    {
        var look = Look.From(new LookSettings());

        Assert.Null(look.IsDark);
        Assert.False(look.IsTerracotta);
        Assert.Null(look.Accent);
        Assert.Null(look.Font);
        Assert.Null(look.CodeFont);
        Assert.False(look.IsSquare);
        Assert.False(look.IsCompact);
        Assert.Empty(look.Problems);
    }

    [Fact]
    public void Reads_what_was_chosen()
    {
        var look = Look.From(new LookSettings
        {
            Mode = "Dark",
            Accent = " #0F8 ",
            Font = " Georgia ",
            Corners = "square",
            Spacing = "COMPACT",
        });

        Assert.True(look.IsDark);
        Assert.Equal(new Rgb(0, 255, 136), look.Accent);
        Assert.Equal("Georgia", look.Font);
        Assert.True(look.IsSquare);
        Assert.True(look.IsCompact);
        Assert.Empty(look.Problems);
    }

    [Fact]
    public void Terracotta_brings_its_accent_and_corners_unless_others_are_chosen()
    {
        var look = Look.From(new LookSettings { Colors = "terracotta" });

        Assert.Equal(Rgb.FromHex("#d9634a"), look.Accent);
        Assert.True(look.IsSquare);

        look = Look.From(new LookSettings { Colors = "terracotta", Accent = "#038387", Corners = "round" });

        Assert.Equal(Rgb.FromHex("#038387"), look.Accent);
        Assert.False(look.IsSquare);
    }

    [Fact]
    public void Says_what_is_wrong_and_uses_the_rest()
    {
        var look = Look.From(new LookSettings { Mode = "dim", Colors = "pink", Accent = "red", Spacing = "compact" });

        Assert.Null(look.IsDark);
        Assert.Null(look.Accent);
        Assert.True(look.IsCompact);
        Assert.Equal(
            [
                "\"dim\" can't be the mode. Use light or dark, or leave it empty.",
                "\"pink\" can't be the colors. Use terracotta, or leave it empty.",
                "\"red\" can't be the accent. Use a color like #d9634a.",
            ],
            look.Problems);
    }

    [Fact]
    public void Every_choice_can_be_used()
    {
        Assert.All(Look.Modes, choice => Assert.Empty(Look.From(new() { Mode = choice.Value }).Problems));
        Assert.All(Look.Colors, choice => Assert.Empty(Look.From(new() { Colors = choice.Value }).Problems));
        Assert.All(Look.Accents, choice => Assert.Empty(Look.From(new() { Accent = choice.Value }).Problems));
        Assert.All(Look.Corners, choice => Assert.Empty(Look.From(new() { Corners = choice.Value }).Problems));
        Assert.All(Look.Spacings, choice => Assert.Empty(Look.From(new() { Spacing = choice.Value }).Problems));
    }

    [Fact]
    public void Is_kept_in_the_settings_file()
    {
        using var folder = new TemporaryFolder();
        var path = Path.Combine(folder.Path, "settings.json");
        File.WriteAllText(path, """{ "look": { "colors": "terracotta", "from-the-future": 1 } }""");
        var file = new JsonFile<Settings>(path, SettingsJson.Readable.Settings);
        file.Load();

        Assert.Equal("terracotta", file.Value.Look.Colors);
        Assert.Equal("", file.Value.Look.Font);

        file.Save(file.Value with { Look = file.Value.Look with { Font = "Georgia" } });

        var text = File.ReadAllText(path);
        Assert.Contains("from-the-future", text);
        Assert.Contains("\"font\": \"Georgia\"", text);
    }

    [Fact]
    public void Null_in_the_settings_file_is_a_mistake_and_not_a_look()
    {
        using var folder = new TemporaryFolder();
        var path = Path.Combine(folder.Path, "settings.json");
        File.WriteAllText(path, """{ "look": { "mode": null } }""");
        var file = new JsonFile<Settings>(path, SettingsJson.Readable.Settings);
        file.Load();

        Assert.NotNull(file.Problem);
        Assert.Equal("", file.Value.Look.Mode);
    }
}
