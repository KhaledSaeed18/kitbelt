using System.Globalization;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Yaml;
using Tomlyn;
using Tomlyn.Model;
using Tomlyn.Parsing;
using Tomlyn.Syntax;

namespace Kitbelt.Tools.Toml;

/// <summary>TOML that was read from a text, as JSON values.</summary>
internal sealed record TomlSource(JsonItem Root, bool HasComments)
{
    /// <exception cref="TomlMistake">The text isn't TOML.</exception>
    public static TomlSource Read(string text)
    {
        try
        {
            var table = TomlSerializer.Deserialize<TomlTable>(text) ?? [];
            var hasComments = text.Contains('#') && HasComment(SyntaxParser.Parse(text));
            return new(Item(table), hasComments);
        }
        catch (TomlException problem)
        {
            throw new TomlMistake(Explain(problem.Message), PlaceOf(text, problem));
        }
        catch (Exception problem) when (problem is ArgumentException or InvalidOperationException or FormatException or OverflowException)
        {
            // Such as tables that are nested too deep.
            throw new TomlMistake("Something here isn't TOML.", 0);
        }
    }

    private static bool HasComment(DocumentSyntax document) =>
        document.Descendants(true).Prepend(document).OfType<SyntaxNode>()
            .Any(node => (node.LeadingTrivia ?? []).Concat(node.TrailingTrivia ?? []).Any(part => part.Kind == TokenKind.Comment));

    private static JsonItem Item(object? value) => value switch
    {
        TomlTable table => new(JsonKind.Object) { Entries = [.. table.Select(entry => new JsonEntry(YamlScalar.Escape(entry.Key), entry.Key, Item(entry.Value)))] },
        string text => YamlScalar.Text(text),
        bool yes => new(yes ? JsonKind.True : JsonKind.False),
        long whole => new(JsonKind.Number, whole.ToString(CultureInfo.InvariantCulture)),
        double number => Number(number),

        // JSON has no dates, so they become texts, as they were written.
        TomlDateTime time => YamlScalar.Text(time.ToString()),
        System.Collections.IEnumerable items => new(JsonKind.Array) { Entries = [.. items.Cast<object?>().Select(item => new JsonEntry(null, null, Item(item)))] },
        _ => YamlScalar.Text(Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""),
    };

    private static JsonItem Number(double number)
    {
        if (!double.IsFinite(number))
        {
            return YamlScalar.Text(double.IsNaN(number) ? "nan" : number > 0 ? "inf" : "-inf");
        }

        // 1.0 has to keep its point, because it isn't a whole number for everybody.
        var written = number.ToString("R", CultureInfo.InvariantCulture);
        return new(JsonKind.Number, written.AsSpan().ContainsAny('.', 'E') ? written : written + ".0");
    }

    private static int PlaceOf(string text, TomlException problem)
    {
        if (problem.Line is not > 0 and not 0 || problem.Line is not { } line)
        {
            return 0;
        }

        var at = 0;

        for (var left = line - 1; left > 0 && text.IndexOf('\n', at) is >= 0 and var end; left--)
        {
            at = end + 1;
        }

        return Math.Clamp(at + Math.Max(0, (problem.Column ?? 1) - 1), 0, text.Length);
    }

    /// <summary>The reader writes the place in front, which the page shows in its own way.</summary>
    private static string Explain(string message)
    {
        var start = message.IndexOf(": error : ", StringComparison.Ordinal);
        var words = (start < 0 ? message : message[(start + ": error : ".Length)..]).Split('\n')[0].Trim().TrimEnd('.');
        return words.Length == 0 ? "This isn't TOML." : $"This isn't TOML. {char.ToUpperInvariant(words[0])}{words[1..]}.";
    }
}

/// <param name="position">Where the mistake is, counted in characters.</param>
internal sealed class TomlMistake(string message, int position) : Exception(message)
{
    public int Position => position;
}
