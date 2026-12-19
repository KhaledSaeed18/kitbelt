using Kitbelt.Core;

namespace Kitbelt.Core.Tests;

/// <summary>Made-up tools, so the tests don't depend on the real list.</summary>
internal static class SampleTools
{
    public static readonly Tool Dice = Make("Dice", ToolGroups.Everyday, "Games", "roll", "random number");
    public static readonly Tool CoinFlip = Make("Coin flip", ToolGroups.Everyday, "Games", "heads or tails", "toss");
    public static readonly Tool TeaTimer = Make("Tea timer", ToolGroups.Everyday, "Kitchen", "kettle", "brew");
    public static readonly Tool DiceTower = Make("Dice tower", ToolGroups.Everyday, "Games", "stack");
    public static readonly Tool Distances = Make("Miles and kilometers", ToolGroups.Text, null, "café crawl", "distance");

    public static IReadOnlyList<Tool> All { get; } = [DiceTower, Dice, CoinFlip, TeaTimer, Distances];

    public static Tool Make(string name, ToolGroup group, string? section = null, params string[] otherWords) => new()
    {
        Id = name.ToLowerInvariant().Replace(' ', '-'),
        Name = name,
        Description = $"Something about the {name.ToLowerInvariant()}",
        Group = group,
        Section = section,
        Icon = "\uE8A5",
        OtherWords = otherWords,
    };
}
