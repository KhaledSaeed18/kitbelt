using System.Text.Json;

namespace Kitbelt.Core.Tests;

public class WindowSpotTests
{
    private static readonly ScreenArea Screen = new(0, 0, 1920, 1040);

    [Fact]
    public void Stays_where_it_was() => Assert.Equal(new ScreenArea(300, 200, 1100, 720), new WindowSpot(300, 200, 1100, 720, 1).On(Screen, 1));

    [Fact]
    public void Keeps_the_invisible_edge_of_a_window_at_the_side() =>
        Assert.Equal(new ScreenArea(-7, 0, 974, 1047), new WindowSpot(-7, 0, 974, 1047, 1).On(Screen, 1));

    [Theory]
    [InlineData(2500, 300)]
    [InlineData(-900, 300)]
    [InlineData(300, 1030)]
    [InlineData(300, -500)]
    public void Comes_back_from_outside(int left, int top)
    {
        var area = new WindowSpot(left, top, 1100, 720, 1).On(Screen, 1);

        Assert.True(new ScreenArea(-16, -16, 1952, 1072).Contains(area));
        Assert.Equal((1100, 720), (area.Width, area.Height));
    }

    [Fact]
    public void Gets_smaller_on_a_smaller_screen()
    {
        var area = new WindowSpot(100, 100, 3000, 1800, 1).On(Screen, 1);

        Assert.True(new ScreenArea(-16, -16, 1952, 1072).Contains(area));
    }

    [Fact]
    public void Looks_the_same_with_another_scaling()
    {
        var area = new WindowSpot(0, 0, 1000, 600, 1).On(new(0, 0, 3840, 2080), 2);

        Assert.Equal((2000, 1200), (area.Width, area.Height));
    }

    [Fact]
    public void Is_kept_in_the_file()
    {
        var memory = new Memory { Window = new(1, 2, 3, 4, 1.5, true) };
        var text = JsonSerializer.Serialize(memory, SettingsJson.Readable.Memory);

        Assert.Equal(memory.Window, JsonSerializer.Deserialize(text, SettingsJson.Default.Memory)!.Window);
        Assert.Null(JsonSerializer.Deserialize("{}", SettingsJson.Default.Memory)!.Window);
    }
}
