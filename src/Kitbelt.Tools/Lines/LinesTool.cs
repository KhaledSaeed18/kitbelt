using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Lines;

/// <summary>Changes the case of a text, and puts its lines in order.</summary>
public static class LinesTool
{
    private const string To = "to";
    private const string AllForms = "All cases, for one line";
    private const string Unchanged = "Keep it";

    private const string Order = "order";
    private const string AsTheyAre = "Keep their order";
    private const string Up = "Sort from A to Z";
    private const string Down = "Sort from Z to A";
    private const string Around = "Turn them around";

    private const string Remove = "remove";
    private const string Nothing = "Nothing";
    private const string Empty = "Empty lines";
    private const string Duplicates = "Duplicates";
    private const string Both = "Duplicates and empty lines";

    private static readonly (string Name, Func<string, string> Change)[] Cases =
    [
        ("camelCase", LetterCase.Camel),
        ("PascalCase", LetterCase.Pascal),
        ("snake_case", LetterCase.Snake),
        ("CONSTANT_CASE", LetterCase.Constant),
        ("kebab-case", LetterCase.Kebab),
        ("url-slug", LetterCase.Slug),
        ("UPPERCASE", line => line.ToUpperInvariant()),
        ("lowercase", line => line.ToLowerInvariant()),
        ("Title Case", LetterCase.Title),
        ("Sentence case", LetterCase.Sentence),
    ];

    // So that file 2 comes before file 10.
    private static readonly StringComparer ByName =
        CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

    public static TextTool Tool { get; } = new()
    {
        Id = "letter-case",
        Command = "case",
        Name = "Letter case and lines",
        Description = "Change the case, sort and clean up lines",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE8D2",
        OtherWords =
        [
            "camelcase", "snake case", "kebab case", "uppercase", "lowercase", "title case", "sort lines", "remove duplicates", "slug",
        ],
        InputHint = "Type a name or a title, or paste a list",
        Options =
        [
            new(To, "Letter case", [AllForms, Unchanged, .. Cases.Select(one => one.Name)]),
            new(Order, "Lines", AsTheyAre, Up, Down, Around),
            new(Remove, "Remove", Nothing, Empty, Duplicates, Both),
        ],
        KeepLines = true,
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        var (to, order, remove) = (input.Options[To], input.Options[Order], input.Options[Remove]);
        var text = input.Text.Replace("\r\n", "\n");
        var isOne = !text.Trim().Contains('\n');

        if (to == AllForms && isOne)
        {
            var width = Cases.Max(one => one.Name.Length) + 2;
            return new(string.Join('\n', Cases.Select(one => one.Name.PadRight(width) + one.Change(text.Trim()))));
        }

        // The break at the end isn't a line of its own, and would be sorted to the top.
        var end = text.EndsWith('\n') ? "\n" : "";
        var lines = text[..^end.Length].Split('\n');
        var changed = Clean(lines, remove).ToList();

        if (Cases.FirstOrDefault(one => one.Name == to).Change is { } change)
        {
            changed = [.. changed.Select(change)];
        }

        IEnumerable<string> sorted = order switch
        {
            Up => changed.Order(ByName),
            Down => changed.OrderDescending(ByName),
            Around => changed.AsEnumerable().Reverse(),
            _ => changed,
        };

        return new(string.Join('\n', sorted) + end)
        {
            Note = lines.Length > changed.Count ? string.Create(CultureInfo.InvariantCulture, $"{lines.Length - changed.Count:N0} removed")
                : to == AllForms && order == AsTheyAre ? "Choose under Options"
                : isOne ? null
                : string.Create(CultureInfo.InvariantCulture, $"{changed.Count:N0} lines"),
        };
    }

    private static IEnumerable<string> Clean(IEnumerable<string> lines, string remove)
    {
        // Spaces at the end can't be seen, and would hide that two lines are the same.
        var seen = new HashSet<string>(StringComparer.Ordinal);

        return lines.Where(line =>
            string.IsNullOrWhiteSpace(line) ? remove is not (Empty or Both) && (remove != Duplicates || seen.Add(""))
            : remove is not (Duplicates or Both) || seen.Add(line.TrimEnd()));
    }
}
