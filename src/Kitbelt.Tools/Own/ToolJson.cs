using System.Globalization;
using System.Text.Json;
using Kitbelt.Core;

namespace Kitbelt.Tools.Own;

/// <summary>A tool.json that can't be used, with a message to show.</summary>
internal sealed class ToolJsonMistake(string message) : Exception(message);

/// <summary>What the user wrote about a tool of their own.</summary>
/// <param name="Run">A command, as it is typed in a terminal.</param>
internal sealed record ToolJson(string Name, string Run)
{
    private const int MaxName = 40;
    private const int MaxLine = 200;

    private static readonly string[] Known =
        ["$schema", "name", "run", "description", "hint", "live", "words", "icon", "options"];

    public string? Description { get; private init; }

    public string? Hint { get; private init; }

    /// <summary>Whether it runs while the user types, and not only when asked.</summary>
    public bool IsLive { get; private init; }

    public IReadOnlyList<string> Words { get; private init; } = [];

    public string? Icon { get; private init; }

    public IReadOnlyList<ToolOption> Options { get; private init; } = [];

    /// <exception cref="ToolJsonMistake">Something in it is missing or wrong.</exception>
    public static ToolJson Read(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(
                text, new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return From(document.RootElement);
        }
        catch (JsonException mistake)
        {
            throw new ToolJsonMistake($"There is a mistake on line {mistake.LineNumber + 1}.");
        }
        catch (InvalidOperationException)
        {
            // Half an emoji, which .NET doesn't read.
            throw new ToolJsonMistake("It has a text that can't be read.");
        }
    }

    private static ToolJson From(JsonElement file)
    {
        if (file.ValueKind != JsonValueKind.Object)
        {
            throw new ToolJsonMistake("It has to start with { and end with }.");
        }

        // A letter too much would otherwise be left out without a word.
        if (file.EnumerateObject().Select(entry => entry.Name).FirstOrDefault(name => !Known.Contains(name)) is { } unknown)
        {
            throw new ToolJsonMistake($"\"{unknown}\" isn't known. It can have {string.Join(", ", Known[1..])}.");
        }

        return new(Line(file, "name", MaxName) ?? throw Missing("name"), Line(file, "run", int.MaxValue) ?? throw Missing("run"))
        {
            Description = Line(file, "description", MaxLine)?.TrimEnd('.'),
            Hint = Line(file, "hint", MaxLine)?.TrimEnd('.'),
            IsLive = ValueOf(file, "live") is { } live
                && (live.ValueKind is JsonValueKind.True or JsonValueKind.False ? live.GetBoolean() : throw new ToolJsonMistake("\"live\" has to be true or false.")),
            Words = Texts(file, "words", "\"words\""),
            Icon = ToIcon(Line(file, "icon", MaxLine)),
            Options = ToOptions(ValueOf(file, "options")),
        };
    }

    private static ToolJsonMistake Missing(string name) => new($"\"{name}\" is missing.");

    private static JsonElement? ValueOf(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static string? Line(JsonElement item, string name, int maxLength)
    {
        if (ValueOf(item, name) is not { } value)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new ToolJsonMistake($"\"{name}\" has to be a text in quotes.");
        }

        var text = value.GetString()!.Trim();

        if (text.Any(char.IsControl))
        {
            throw new ToolJsonMistake($"\"{name}\" has to be one line.");
        }

        if (text.Length > maxLength)
        {
            throw new ToolJsonMistake($"\"{name}\" is too long. {maxLength} letters fit.");
        }

        return text.Length > 0 ? text : null;
    }

    private static IReadOnlyList<string> Texts(JsonElement item, string name, string shown)
    {
        if (ValueOf(item, name) is not { } value)
        {
            return [];
        }

        return value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().All(entry => entry.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(entry.GetString()))
            ? [.. value.EnumerateArray().Select(entry => entry.GetString()!.Trim())]
            : throw new ToolJsonMistake($"{shown} has to be a list of texts, such as [\"one\", \"two\"].");
    }

    private static string? ToIcon(string? code) =>
        code is null ? null
        : ushort.TryParse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var letter) && !char.IsSurrogate((char)letter)
            ? ((char)letter).ToString()
            : throw new ToolJsonMistake("\"icon\" has to be a code such as \"E8A5\".");

    private static IReadOnlyList<ToolOption> ToOptions(JsonElement? list)
    {
        if (list is not { } value)
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(entry => entry.ValueKind != JsonValueKind.Object))
        {
            throw new ToolJsonMistake("\"options\" has to be a list, such as [{ \"name\": \"Separator\", \"choices\": [\"-\", \"_\"] }].");
        }

        var options = value.EnumerateArray().Select(entry =>
        {
            var name = Line(entry, "name", MaxName) ?? throw new ToolJsonMistake("An option has no \"name\".");
            var choices = Texts(entry, "choices", $"\"choices\" of {name}");

            return choices.Count > 0 && choices.Distinct(StringComparer.OrdinalIgnoreCase).Count() == choices.Count
                ? new ToolOption(OwnName.From(name), name, choices)
                : throw new ToolJsonMistake($"\"choices\" of {name} needs at least one text, and none twice.");
        }).ToArray();

        // The command has them as --separator, next to --help.
        return options.Select(option => option.Id).Append("help").Append("").GroupBy(id => id).FirstOrDefault(same => same.Count() > 1) is { } twice
            ? throw new ToolJsonMistake(twice.Key.Length == 0
                ? "The name of an option needs letters from a to z."
                : $"Two options have the name \"{twice.Key}\", or it is the one for help.")
            : options;
    }
}

/// <summary>Names to type, such as make-a-slug.</summary>
internal static class OwnName
{
    /// <summary>Small letters and digits, with a - between the words. Empty when there are none.</summary>
    public static string From(string name) =>
        string.Join('-', string.Concat(name.ToLowerInvariant().Select(letter => char.IsAsciiLetterOrDigit(letter) ? letter : ' '))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
