using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Emoji;

/// <summary>Finds an emoji or a symbol by its name.</summary>
public static class EmojiTool
{
    private const int MostRows = 100;

    // What people look for, and Unicode calls something else.
    private static readonly Dictionary<int, string> AlsoCalled = new()
    {
        [0x1F600] = "smile happy", [0x1F602] = "laugh lol funny", [0x1F609] = "wink", [0x1F60A] = "happy blush", [0x1F60D] = "love",
        [0x1F60E] = "cool", [0x1F622] = "sad", [0x1F62D] = "cry sad", [0x1F621] = "angry", [0x1F914] = "hmm", [0x1F644] = "eye roll",
        [0x1F605] = "phew nervous", [0x1F923] = "lol rofl laugh", [0x1F44D] = "ok yes like +1", [0x1F44E] = "no dislike -1", [0x1F64F] = "please thanks pray",
        [0x1F44F] = "bravo", [0x1F4AA] = "strong", [0x1F44B] = "hello bye hi", [0x1F389] = "tada celebrate release", [0x1F680] = "launch ship deploy",
        [0x1F525] = "hot", [0x2728] = "new feature", [0x1F41B] = "insect error", [0x1F527] = "tool config fix", [0x1F6A7] = "work in progress wip",
        [0x2705] = "done yes ok check", [0x2714] = "ok yes done tick", [0x274C] = "no error wrong", [0x26A0] = "attention", [0x1F512] = "secure", [0x1F511] = "password",
        [0x1F4DD] = "docs note write", [0x1F4E6] = "box release", [0x267B] = "refactor", [0x26A1] = "fast performance lightning", [0x1F4A1] = "idea",
        [0x1F6D1] = "stop", [0x2764] = "love red", [0x1F494] = "sad", [0x1F916] = "ai bot", [0x1F440] = "look watch", [0x1F4AF] = "perfect", [0x2B50] = "favorite",
        [0x2192] = "right arrow", [0x2190] = "left arrow", [0x2191] = "up arrow", [0x2193] = "down arrow", [0x2014] = "long dash", [0x2013] = "short dash",
        [0x27A1] = "right arrow", [0x2B05] = "left arrow", [0x2B06] = "up arrow", [0x2B07] = "down arrow",
        [0x2026] = "dots ellipsis", [0x2022] = "point", [0xB7] = "point dot", [0xD7] = "times", [0x2264] = "smaller <=", [0x2265] = "larger >=", [0x2260] = "!= unequal",
        [0x2248] = "about approximately", [0x2318] = "command mac", [0x2325] = "alt mac", [0x21E7] = "shift", [0x23CE] = "enter", [0x232B] = "backspace delete",
        [0xB0] = "temperature", [0xB5] = "mu", [0x2713] = "tick ok yes",
    };

    private static readonly int[] OftenUsed =
    [
        0x1F600, 0x1F602, 0x1F609, 0x1F60D, 0x1F914, 0x1F44D, 0x1F64F, 0x1F389, 0x1F680, 0x1F525, 0x2728, 0x1F41B, 0x1F527, 0x2705, 0x274C, 0x26A0, 0x1F4A1, 0x2764,
        0x2192, 0x2190, 0x2191, 0x2193, 0x2713, 0x2022, 0x2026, 0x2014, 0x2013, 0xD7, 0x2264, 0x2265, 0x2260, 0x2248, 0x20AC, 0xB0, 0xA9, 0x2122,
    ];

    public static ListTool Tool { get; } = new()
    {
        Id = "emoji",
        Name = "Emoji and symbols",
        Description = "Find and copy an emoji, an arrow or a sign",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE899",
        OtherWords = ["emoji", "special characters", "unicode", "arrows", "smiley", "character map"],
        SearchHint = "Search by name, such as rocket or arrow",
        Answer = (typed, _, _) => List(typed),
    };

    internal static ListAnswer List(string typed)
    {
        var words = typed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            var known = Characters.All.ToDictionary(one => one.Code);
            var often = OftenUsed.Where(known.ContainsKey).Select(code => Row(known[code])).ToArray();
            return new(often.Length == 0 ? [] : [new("often", "Often used", often) { Note = "Search finds all the others" }], "This version of Windows doesn't know their names.");
        }

        // One that was pasted shows what it is.
        var found = Characters.All
            .Select(one => (Character: one, Rank: typed.Contains(one.Text.TrimEnd('\uFE0F'), StringComparison.Ordinal) ? 0 : RankOf(one, words)))
            .Where(one => one.Rank is not null)
            .OrderBy(one => one.Rank)
            .ThenBy(one => one.Character.Name.Length)
            .ToArray();

        return new(
            [
                .. Section("emoji", "Emoji", found.Where(one => one.Character.IsEmoji)),
                .. Section("symbols", "Symbols", found.Where(one => !one.Character.IsEmoji)),
            ],
            $"Nothing found for \"{typed.Trim()}\". The names are in English.");

        static IEnumerable<ListSection> Section(string id, string name, IEnumerable<(Character Character, int? Rank)> all)
        {
            var rows = all.Select(one => Row(one.Character)).ToArray();
            return rows.Length == 0 ? [] : [new(id, name, [.. rows.Take(MostRows)]) { Note = rows.Length > MostRows ? $"The first {MostRows} of {rows.Length}" : null }];
        }
    }

    /// <summary>Whole words first, then those that only begin with what was typed.</summary>
    private static int? RankOf(Character one, string[] words)
    {
        var all = $"{one.Name} {AlsoCalled.GetValueOrDefault(one.Code)} {Code(one)}".Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
        var rank = AlsoCalled.ContainsKey(one.Code) ? 1 : 2;

        foreach (var word in words)
        {
            if (!all.Any(part => part.Equals(word, StringComparison.OrdinalIgnoreCase)))
            {
                if (!all.Any(part => part.StartsWith(word, StringComparison.OrdinalIgnoreCase)))
                {
                    return null;
                }

                rank += 2;
            }
        }

        return rank;
    }

    private static string Code(Character one) => string.Create(CultureInfo.InvariantCulture, $"U+{one.Code:X4}");

    private static ListRow Row(Character one) => new(Code(one), $"{one.Text}  {one.Name}")
    {
        Value = Code(one),
        Main = new CopyAction("Copy", one.Text),
        More =
        [
            new CopyAction("Copy for HTML", string.Create(CultureInfo.InvariantCulture, $"&#x{one.Code:X};")),
            new CopyAction("Copy for JavaScript", string.Create(CultureInfo.InvariantCulture, $"\\u{{{one.Code:X}}}")),
            new CopyAction("Copy its number", Code(one)),
        ],
    };
}
