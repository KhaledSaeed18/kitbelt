using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Sql;

/// <summary>Formats SQL of all the common databases. It only changes spaces, line breaks and the case of keywords.</summary>
public static partial class SqlTool
{
    private const string Indent = "indent";

    private const string Keywords = "keywords";
    private const string Capitals = "In capital letters";
    private const string AsTheyAre = "Keep them";

    public static TextTool Tool { get; } = new()
    {
        Id = "sql",
        Name = "SQL",
        Description = "Format SQL queries",
        Group = ToolGroups.Text,
        Section = "Format and check",
        Icon = "\uEE94",
        OtherWords = ["query", "database", "select statement", "sql formatter", "postgres", "mysql"],
        InputHint = "Paste or type SQL",
        Options = [new(Indent, "Indent", "2 spaces", "4 spaces", "Tabs"), new(Keywords, "Keywords", Capitals, AsTheyAre)],
        KeepLines = true,
        Fits = text => LooksLikeSql().IsMatch(text),
        Run = Run,
    };

    [GeneratedRegex(
        @"\A\s*(?:select\s[^\n]*(?:\n[^\n]*){0,40}?\bfrom\s|insert\s+into\s|update\s+\S+\s+set\s+\S+\s*=|delete\s+from\s|create\s+(?:or\s+replace\s+)?(?:table|view|index|unique\s+index)\s|with\s+(?:recursive\s+)?\w+\s+as\s*\()",
        RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex LooksLikeSql();

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        try
        {
            var parts = SqlSpacing.Of(SqlTokens.Of(input.Text), input.Options[Keywords] == Capitals);

            return new(new SqlWriter(input.Options[Indent] switch { "4 spaces" => "    ", "Tabs" => "\t", _ => "  " }).Write(SqlNode.Of(parts)));
        }
        catch (SqlMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position) };
        }
    }
}
