using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

public class ShortcutPlanTests
{
    private readonly ToolArrangement _arrangement = new(SampleTools.All);

    [Fact]
    public void Knows_what_each_shortcut_opens()
    {
        var plan = Plan("Ctrl+Alt+K", new() { ["dice"] = "alt+ctrl+d", ["from-the-future"] = "Ctrl+Alt+F" });

        Assert.Empty(plan.Problems);
        Assert.Equal(2, plan.Tools.Count);
        Assert.Null(plan.Tools[Keys("Ctrl+Alt+K")]);
        Assert.Equal(SampleTools.Dice, plan.Tools[Keys("Ctrl+Alt+D")]);
    }

    [Fact]
    public void Needs_no_shortcut_at_all()
    {
        var plan = Plan("", new() { ["dice"] = "", ["coin-flip"] = null! });

        Assert.Empty(plan.Tools);
        Assert.Empty(plan.Problems);
    }

    [Fact]
    public void Says_what_is_wrong_and_keeps_the_others()
    {
        var plan = Plan("Ctrl+Alt+K", new()
        {
            ["dice-tower"] = "Hyper+K",
            ["dice"] = "Ctrl+Alt+K",
            ["coin-flip"] = "Ctrl+Alt+C",
            ["tea-timer"] = "Ctrl+Alt+C",
        });

        Assert.Equal(
            [
                "\"Hyper+K\" for Dice tower can't be a shortcut. Use one like Ctrl+Alt+K.",
                "Ctrl+Alt+K for Dice already opens search.",
                "Ctrl+Alt+C for Tea timer already opens Coin flip.",
            ],
            plan.Problems);
        Assert.Equal([null, SampleTools.CoinFlip], plan.Tools.Values);
    }

    [Fact]
    public void Lets_the_shortcut_of_a_hidden_tool_rest()
    {
        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Everyday, hidden: true, Keys("Ctrl+Alt+D"));

        Assert.Empty(ShortcutPlan.From("", _arrangement).Tools);

        _arrangement.SetHidden(SampleTools.Dice, false);

        Assert.Equal([SampleTools.Dice], ShortcutPlan.From("", _arrangement).Tools.Values);
    }

    [Theory]
    [InlineData("Ctrl+Alt+D", null)]
    [InlineData("Ctrl+Alt+J", null)]
    [InlineData("Win+J", null)]
    [InlineData("Ctrl+Alt+K", "Ctrl+Alt+K already opens search.")]
    [InlineData("Ctrl+Alt+C", "Ctrl+Alt+C already opens Coin flip.")]
    [InlineData("Ctrl+Shift+C", "Ctrl+Shift+C already copies a result in Kitbelt.")]
    [InlineData("Ctrl+C", "Many apps use Ctrl+C themselves. Hold another key too, as in Ctrl+Alt+K.")]
    [InlineData("Alt+F4", "Many apps use Alt+F4 themselves. Hold another key too, as in Ctrl+Alt+K.")]
    public void Objects_to_a_bad_choice(string pressed, string? objection)
    {
        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Everyday, hidden: false, Keys("Ctrl+Alt+D"));
        _arrangement.Change(SampleTools.CoinFlip, "", ToolGroups.Everyday, hidden: true, Keys("Ctrl+Alt+C"));

        Assert.Equal(
            objection, ShortcutPlan.Objection(Keys(pressed), SampleTools.Dice, Keys("Ctrl+Alt+K"), _arrangement));
    }

    [Fact]
    public void Search_can_keep_its_own_but_not_take_that_of_a_tool()
    {
        _arrangement.Change(SampleTools.Dice, "", ToolGroups.Everyday, hidden: false, Keys("Ctrl+Alt+D"));

        Assert.Null(ShortcutPlan.Objection(Keys("Ctrl+Alt+K"), null, Keys("Ctrl+Alt+K"), _arrangement));
        Assert.Equal(
            "Ctrl+Alt+D already opens Dice.",
            ShortcutPlan.Objection(Keys("Ctrl+Alt+D"), null, Keys("Ctrl+Alt+K"), _arrangement));
    }

    private ShortcutPlan Plan(string search, Dictionary<string, string> shortcuts)
    {
        _arrangement.Restore([], [], [], shortcuts);
        return ShortcutPlan.From(search, _arrangement);
    }

    private static Shortcut Keys(string text) => Shortcut.Parse(text)!;
}
