using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Csv;

/// <summary>Turns JSON into a table, and a table into JSON. It sees by itself which one it got.</summary>
public static partial class JsonCsvTool
{
    private const string Make = "make";
    private const string Other = "The other one";
    private const string Commas = "CSV with commas";
    private const string Semicolons = "CSV with semicolons";
    private const string Tabs = "Tabs, to paste into Excel";
    private const string Markdown = "Markdown table";

    private const string Values = "values";
    private const string OnlyText = "Everything as text";

    public static TextTool Tool { get; } = new()
    {
        Id = "json-csv",
        Command = "csv",
        Name = "JSON and CSV",
        Description = "Turn JSON into a table and back",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE80A",
        OtherWords = ["csv", "table", "spreadsheet", "json to csv", "csv to json", "excel"],
        InputHint = "Paste JSON, CSV or cells from Excel",
        Options =
        [
            new(Make, "Make", Other, Commas, Semicolons, Tabs, Markdown),
            new(Values, "Values in JSON", "Numbers, true and false as such", OnlyText),
        ],
        KeepLines = true,
        Fits = text => ListOfObjects().IsMatch(text) || LooksLikeTable().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(@"\A\s*\[\s*\{")]
    private static partial Regex ListOfObjects();

    /// <summary>
    /// Two lines with tabs, or with two or more commas or semicolons that have no space behind them, as a sentence has.
    /// </summary>
    [GeneratedRegex(
        @"\A(?:[^\n\t]*\t[^\n]*\n[^\n\t]*\t|(?:[^\n,;{}()]*[,;][^ \n,;{}()]){2}[^\n{}()]*\n(?:[^\n,;{}()]*[,;][^ \n,;{}()]){2})",
        RegexOptions.NonBacktracking)]
    private static partial Regex LooksLikeTable();

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        // Files from Windows can start with an invisible mark that belongs to neither.
        var mark = input.Text[0] == '\uFEFF' ? 1 : 0;
        var text = input.Text[mark..];

        try
        {
            return text.AsSpan().TrimStart() is ['{' or '[', ..] ? FromJson(text, input.Options[Make]) : FromTable(text, input.Options);
        }
        catch (JsonMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
        catch (CsvMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
    }

    private static TextResult FromJson(string text, string make) =>
        JsonTable.ToRows(JsonSource.ReadLines(text).Root) is { } rows
            ? new(Write(rows, make)) { Note = Size(rows.Count - 1, rows[0].Count) }
            : new("") { Problem = new("This has no rows. A table comes from a list of objects or a list of lists.", 0) };

    private static TextResult FromTable(string text, IReadOnlyDictionary<string, string> options)
    {
        var rows = CsvTable.Read(text, CsvTable.SeparatorOf(text));

        if (rows.Count == 0)
        {
            return TextResult.Empty;
        }

        return new(options[Make] == Other
            ? new JsonWriter("  ", sort: false).Write(JsonTable.ToJson(rows, options[Values] == OnlyText))
            : Write([.. JsonTable.Even(rows)], options[Make]))
        {
            Note = Size(rows.Count - 1, rows[0].Cells.Count),
        };
    }

    private static string Write(IReadOnlyList<IReadOnlyList<string>> rows, string make) =>
        make == Markdown ? CsvTable.WriteMarkdown(rows)
        : CsvTable.Write(rows, make switch { Semicolons => ';', Tabs => '\t', _ => ',' });

    private static string Size(int rows, int columns) => string.Create(
        CultureInfo.InvariantCulture,
        $"{rows:N0} {(rows == 1 ? "row" : "rows")}, {columns:N0} {(columns == 1 ? "column" : "columns")}");
}
