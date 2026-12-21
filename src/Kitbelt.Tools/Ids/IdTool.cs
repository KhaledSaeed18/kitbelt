using System.Globalization;
using Kitbelt.Core;
using Kitbelt.Tools.Dates;

namespace Kitbelt.Tools.Ids;

/// <summary>Makes new UUIDs and ULIDs, and reads pasted ones.</summary>
public static class IdTool
{
    private const int Most = 10_000;

    private const string Kind = "kind";
    private const string Random = "UUID version 4, random";
    private const string Sorted = "UUID version 7, sorted by time";
    private const string UlidKind = "ULID, sorted by time";

    private const string Form = "form";
    private const string Usual = "As usual";
    private const string Capitals = "In capital letters";
    private const string NoHyphens = "Without hyphens";
    private const string Braces = "In braces, as in C#";

    public static TextTool Tool { get; } = new()
    {
        Id = "uuid",
        Name = "UUID and ULID",
        Description = "Create unique ids",
        Group = ToolGroups.Text,
        Section = "Generate",
        Icon = "\uE8EC",
        OtherWords = ["guid", "ulid", "unique id", "random id"],
        InputHint = "Type how many to make, or paste ids to read them",
        Options =
        [
            new(Kind, "Make", Random, Sorted, UlidKind),
            new(Form, "Write UUIDs", Usual, Capitals, NoHyphens, Braces),
        ],
        KeepLines = true,
        Fits = text => IdReader.Read(text.Trim().Split('\n')[0]) is not null,
        Again = "New",
        Run = input =>
        {
            TimeZoneInfo.ClearCachedData();
            return Run(input, DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        },
    };

    internal static TextResult Run(TextInput input, DateTimeOffset now, TimeZoneInfo local)
    {
        var text = input.Text.Trim();

        if (text.Length == 0)
        {
            return Make(1, input.Options, now);
        }

        // A ULID or a UUID without hyphens can be all digits too, but it is 26 or 32 of them.
        if (text.Length < Ulid.Length && text.All(char.IsAsciiDigit))
        {
            return int.TryParse(text, CultureInfo.InvariantCulture, out var count) && count is >= 1 and <= Most
                ? Make(count, input.Options, now)
                : Problem(string.Create(CultureInfo.InvariantCulture, $"Type a number from 1 to {Most:N0}."), input.Text.IndexOf(text[0]));
        }

        return ReadAll(input.Text, new Moment(now.ToUnixTimeSeconds(), 0), local);
    }

    private static TextResult Make(int count, IReadOnlyDictionary<string, string> options, DateTimeOffset now)
    {
        var kind = options[Kind];
        var ids = Enumerable.Range(0, count).Select(_ => kind switch
        {
            UlidKind => Ulid.Write(Ulid.New(now.ToUnixTimeMilliseconds())),
            Sorted => Write(Guid.CreateVersion7(now), options[Form]),
            _ => Write(Guid.NewGuid(), options[Form]),
        }).ToList();

        // Made in the same millisecond, they only differ by chance, so the list is put in order.
        if (kind != Random)
        {
            ids.Sort(StringComparer.OrdinalIgnoreCase);
        }

        return new TextResult(string.Join('\n', ids))
        {
            Note = kind == Random ? "Random" : "Sorted by time",
        };
    }

    private static string Write(Guid id, string form) => form switch
    {
        Capitals => id.ToString().ToUpperInvariant(),
        NoHyphens => id.ToString("N"),
        Braces => id.ToString("B"),
        _ => id.ToString(),
    };

    private static TextResult ReadAll(string text, Moment now, TimeZoneInfo local)
    {
        var described = new List<string>();
        var start = 0;

        foreach (var line in text.Split('\n'))
        {
            if (line.Trim().Length > 0)
            {
                if (IdReader.Read(line) is not { } id)
                {
                    var place = start + (line.Length - line.TrimStart().Length);

                    return Problem(
                        line.Trim().Length == Ulid.Length
                            ? "This isn't a ULID. One has only 0-9 and A-Z without I, L, O and U, and starts with 0 to 7."
                            : "This isn't a UUID or a ULID. A UUID has 32 hex digits, as in 0190f3a2-7c1e-7b3d-9a4f-1c2d3e4f5a6b.",
                        place);
                }

                described.Add(IdReader.Describe(id.Bytes, id.IsUlid, now, local));
            }

            start += line.Length + 1;
        }

        return new TextResult(string.Join("\n\n", described))
        {
            Note = described.Count == 1 ? "Read 1 id" : $"Read {described.Count} ids",
        };
    }

    private static TextResult Problem(string message, int position) =>
        new("") { Problem = new(message, Math.Max(position, 0)) };
}
