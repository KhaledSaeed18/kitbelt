using System.Globalization;
using Kitbelt.Core;

namespace Kitbelt.Tools.Json;

/// <summary>Formats, checks and searches JSON.</summary>
public static class JsonTool
{
    private const string Indent = "indent";
    private const string Order = "order";

    public static TextTool Tool { get; } = new()
    {
        Id = "json",
        Name = "JSON",
        Description = "Format, check and search JSON",
        Group = ToolGroups.Text,
        Section = "Format and check",
        Icon = "\uE943",
        OtherWords =
        [
            "beautify", "prettify", "pretty print", "minify", "validate json", "jsonpath", "json formatter",
        ],
        InputHint = "Paste or type JSON",
        Field = new("path", "JSONPath", "Search with JSONPath, such as $.items[*].name"),
        Options =
        [
            new(Indent, "Indent", "2 spaces", "4 spaces", "Tabs", "One line"),
            new(Order, "Names", "Keep their order", "Sort from A to Z"),
        ],
        KeepLines = true,
        // Also when it is broken, because then the page shows where.
        Fits = text => text.AsSpan().TrimStart("\uFEFF \t\r\n") is ['{' or '[', _, ..],
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        try
        {
            // Files from Windows can start with an invisible mark that isn't JSON.
            var text = input.Text[0] == '\uFEFF' ? ' ' + input.Text[1..] : input.Text;
            var source = JsonSource.ReadLines(text);
            var writer = new JsonWriter(
                input.Options[Indent] switch
                {
                    "4 spaces" => "    ",
                    "Tabs" => "\t",
                    "One line" => null,
                    _ => "  ",
                },
                sort: input.Options[Order] == "Sort from A to Z");

            return string.IsNullOrWhiteSpace(input.Field)
                ? new TextResult(writer.Write(source)) { Note = Describe(source, input.Options[Indent]) }
                : Search(source.Root, input.Field, writer);
        }
        catch (JsonMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position) };
        }
        catch (JsonPathMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position, InField: true) };
        }
    }

    private static string Describe(JsonSource source, string indent) =>
        source.IsLines ? string.Create(CultureInfo.InvariantCulture, $"JSON Lines, {source.Document.Entries.Count:N0} values")
        : source.HasComments ? indent == "One line" ? "Comments left out" : "JSON with comments"
        : source.HasExtraComma ? "Extra comma left out"
        : "Valid JSON";

    private static TextResult Search(JsonItem root, string field, JsonWriter writer)
    {
        var path = JsonPath.Parse(field);
        var found = path.Select(root);

        if (found.Count == 0)
        {
            return new TextResult("") { Note = "Nothing found", IsNo = true };
        }

        // A path that can only lead to one value gives that value, and any other path a list.
        var result = path.IsSingular
            ? found[0]
            : new JsonItem(JsonKind.Array) { Entries = [.. found.Select(item => new JsonEntry(null, null, item))] };

        return new TextResult(writer.Write(result)) { Note = found.Count == 1 ? "1 found" : $"{found.Count} found" };
    }
}
