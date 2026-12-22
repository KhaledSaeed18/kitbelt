using Kitbelt.Core;
using Kitbelt.Tools.ScreenPictures;

namespace Kitbelt.Tools.Tests;

public class ScreenshotToolTests
{
    [Fact]
    public void Shows_the_size_of_the_window_and_then_of_the_area()
    {
        var spot = new ScreenSpot(new Black(), 109, 59) { Window = new(0, 0, 640, 480) };

        Assert.Equal("640 × 480", Read(spot));
        Assert.Equal("100 × 50", Read(spot with { First = (10, 10) }));
    }

    private static string Read(ScreenSpot spot) => ScreenshotTool.Tool.Read(spot, new Dictionary<string, string>()).Text;

    private sealed class Black : IScreenPicture
    {
        public Rgb this[int x, int y] => new(0, 0, 0);
    }
}
