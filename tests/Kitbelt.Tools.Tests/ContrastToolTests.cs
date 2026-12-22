using Kitbelt.Core;
using Kitbelt.Tools.ContrastCheck;

namespace Kitbelt.Tools.Tests;

public class ContrastToolTests
{
    // #767676 is well known as the lightest gray that still passes on white.
    [Theory]
    [InlineData("#777 on white", "4.47:1", "only for large text")]
    [InlineData("#767676 #ffffff", "4.54:1", "readable")]
    [InlineData("black, white", "21:1", "readable")]
    [InlineData("fff #fff", "1:1", "too weak")]
    [InlineData("color: rgb(119, 119, 119); background: rgb(255 255 255);", "4.47:1", "only for large text")]
    [InlineData("color: #777; background-color: #fff", "4.47:1", "only for large text")]
    [InlineData("777 on fff", "4.47:1", "only for large text")]
    [InlineData("hsl(0, 0%, 46.7%) on white", "4.47:1", "only for large text")]
    [InlineData("hsl(210, 50%, 40%) on white", "5.99:1", "readable")]
    [InlineData("HSL(210deg 50% 40%) on hsl(0 0 100)", "5.99:1", "readable")]
    [InlineData("oklch(56.91% 0 0) on oklch(1 0 0)", "4.47:1", "only for large text")]
    [InlineData("oklch(62.8% 0.25768 29.23) on white", "3.99:1", "only for large text")]
    [InlineData("oklch(0.628 64.42% 29.23deg) on white", "3.99:1", "only for large text")]
    public void Typed_colors_give_the_ratio(string typed, string ratio, string remark)
    {
        var result = Typed(typed)!;

        Assert.Equal((ratio, remark), (result.Text, result.Remark));
    }

    [Theory]
    [InlineData("")]
    [InlineData("#777")]
    [InlineData("#777 #888 #999")]
    [InlineData("#77777780 white")]
    [InlineData("rgb(300, 0, 0) white")]
    [InlineData("rgba(0, 0, 0, 0.5) white")]
    [InlineData("rgba(119, 0, 0, .5) on white")]
    [InlineData("rgb(100 0 0 / 50%) on #fff")]
    [InlineData("rgb(10%, 20%, 30%) on #fff")]
    [InlineData("hsl(210 50% 40% / 50%) on white")]
    [InlineData("hsla(210, 50%, 40%, 1) on white")]
    [InlineData("hsl(210, 150%, 40%) on white")]
    [InlineData("oklch(55 0.12 250) on white")]
    [InlineData("oklch(0.55 0.12 250 / .5) on white")]
    [InlineData("oklab(0.55 0.123 0.100) on white")]
    [InlineData("color(display-p3 1 0.123 0) on white 100")]
    [InlineData("red #777 on white")]
    [InlineData("gray-500 on 123456")]
    [InlineData("font-size 100 add")]
    [InlineData("bad on ace")]
    [InlineData("blackboard white")]
    public void Anything_else_is_not_guessed(string typed) => Assert.Null(Typed(typed));

    [Fact]
    public void The_first_pixel_is_the_text_and_the_second_the_background()
    {
        var spot = new ScreenSpot(new TwoColors(), 1, 0);

        Assert.Equal("Click the text", ContrastTool.Tool.Read(spot, new Dictionary<string, string>()).Text);

        var result = ContrastTool.Tool.Read(spot with { First = (0, 0) }, new Dictionary<string, string>());

        Assert.Equal((new Rgb(119, 119, 119), new Rgb(255, 255, 255)), (result.TextColor, result.Color));
        Assert.Equal("#777777", result.Values.Single(value => value.Name == "Text").Text);
    }

    [Theory]
    [InlineData("#767676 #fff", "Passes AA", "Passes AA and AAA", "Passes AA")]
    [InlineData("#949494 #fff", "Too weak, AA needs 4.5:1", "Passes AA", "Passes AA")]
    [InlineData("#ccc #fff", "Too weak, AA needs 4.5:1", "Too weak, AA needs 3:1", "Too weak, AA needs 3:1")]
    [InlineData("#000 #fff", "Passes AA and AAA", "Passes AA and AAA", "Passes AA")]
    public void Says_what_it_is_enough_for(string typed, string normal, string large, string icons) =>
        Assert.Equal([normal, large, icons], Typed(typed)!.Values.Where(value => !value.IsToCopy).Select(value => value.Text));

    [Fact]
    public void A_better_color_passes_on_any_background_and_only_shows_when_it_is_needed()
    {
        Assert.DoesNotContain(Typed("#000 #fff")!.Values, value => value.Name == "Better text");

        var random = new Random(1);

        for (var i = 0; i < 2000; i++)
        {
            Rgb text = new(Next(), Next(), Next()), background = new(Next(), Next(), Next());
            var values = Typed($"rgb({text.Red},{text.Green},{text.Blue}) rgb({background.Red},{background.Green},{background.Blue})")!.Values;

            if (values.FirstOrDefault(value => value.Name == "Better text") is { } better)
            {
                Assert.True(Rgb.Contrast(Rgb.FromHex(better.Text)!.Value, background) >= 4.5);
                Assert.True(Rgb.Contrast(text, background) < 4.5);
            }
        }

        byte Next() => (byte)random.Next(256);
    }

    private static ScreenResult? Typed(string text) => ContrastTool.Tool.Typing!.Read(text);

    private sealed class TwoColors : IScreenPicture
    {
        public Rgb this[int x, int y] => x == 0 ? new(119, 119, 119) : new(255, 255, 255);
    }
}
