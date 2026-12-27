using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Toml;

namespace Kitbelt.Tools.Yaml;

/// <summary>Turns JSON, YAML and TOML into each other. It sees by itself which one it got.</summary>
public static partial class JsonYamlTool
{
    private const string Make = "make";
    private const string Other = "JSON, or YAML from JSON";
    private const string Indent = "indent";

    public static TextTool Tool { get; } = new()
    {
        Id = "json-yaml",
        Command = "yaml",
        Name = "JSON, YAML and TOML",
        Description = "Turn one of them into another",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE8AB",
        OtherWords = ["yaml", "yml", "toml", "json to yaml", "yaml to json", "toml to json", "yaml to toml"],
        InputHint = "Paste or type JSON, YAML or TOML",
        Options = [new(Make, "Make", Other, "JSON", "YAML", "TOML"), new(Indent, "Indent", "2 spaces", "4 spaces")],
        KeepLines = true,
        Fits = text => text.AsSpan().TrimStart("\uFEFF \t\r\n") is ['{' or '[', _, ..] || LooksLikeYaml().IsMatch(text) || LooksLikeToml().IsMatch(text),
        Run = Run,
    };

    /// <summary>Several lines, and the first one is --- or a name with a colon.</summary>
    [GeneratedRegex(@"\A\s*(---|(- )?[\w.""'/-]+:( [^\n]*)?)\r?\n\s*\S")]
    private static partial Regex LooksLikeYaml();

    /// <summary>
    /// After comments, a name with = and a value that has quotes, digits or brackets, or the head of a table with such a
    /// line behind it. Other files with = , such as .env, have bare words there.
    /// </summary>
    [GeneratedRegex(
        """\A(\s*(#[^\n]*)?\n)*[ \t]*(\[\[?[^\[\]{},\n]+\]\]?[ \t]*(#[^\n]*)?\r?\n(\s*(#[^\n]*)?\n)*(\s*\[\[?[^\[\]{},\n]+\]\]?[ \t]*\r?\n)*[ \t]*)?("[^"\n]*"|'[^'\n]*'|[A-Za-z0-9_-]+)([ \t]*\.[ \t]*("[^"\n]*"|'[^'\n]*'|[A-Za-z0-9_-]+))*[ \t]*=[ \t]*(["'\[{0-9+-]|true\b|false\b|inf\b|nan\b)""")]
    private static partial Regex LooksLikeToml();

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        // Files from Windows can start with an invisible mark that belongs to neither.
        var mark = input.Text[0] == '\uFEFF' ? 1 : 0;

        try
        {
            return Convert(input.Text[mark..], input.Options[Indent] == "4 spaces" ? 4 : 2, input.Options[Make]);
        }
        catch (JsonMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
        catch (YamlMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
        catch (TomlMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
    }

    private static TextResult Convert(string text, int indent, string make)
    {
        var (root, from, note) = Read(text);

        if (root is null)
        {
            return TextResult.Empty;
        }

        var to = make != Other ? make : from == "JSON" ? "YAML" : "JSON";

        if (to == "TOML")
        {
            var writer = new TomlWriter();
            var result = writer.Write(root);
            return new(result) { Note = note ?? (writer.LeftOutNull ? "Values that are null left out" : $"{from} to TOML") };
        }

        return new(to == "YAML" ? new YamlWriter(indent).Write(root) : new JsonWriter(new string(' ', indent), sort: false).Write(root))
        {
            Note = note ?? (from == to ? $"Valid {from}" : $"{from} to {to}"),
        };
    }

    /// <returns>What is in it, what it was, and what got lost. Without a root there is nothing in it.</returns>
    private static (JsonItem? Root, string From, string? Note) Read(string text)
    {
        if (LooksLikeToml().IsMatch(text))
        {
            var toml = TomlSource.Read(text);
            return (toml.Root, "TOML", toml.HasComments ? "Comments left out" : null);
        }

        try
        {
            var json = JsonSource.Read(text);
            return (json.Root, "JSON", json.HasComments ? "Comments left out" : null);
        }
        catch (JsonMistake) when (!IsMeantAsJson(text))
        {
            var yaml = YamlSource.Read(text);
            var documents = yaml.Documents;

            return documents.Count == 0 ? (null, "YAML", null) : (
                documents.Count == 1 ? documents[0] : new JsonItem(JsonKind.Array) { Entries = [.. documents.Select(document => new JsonEntry(null, null, document))] },
                "YAML",
                yaml.HasComments ? yaml.HasTags ? "Comments, tags left out" : "Comments left out"
                    : yaml.HasTags ? "Tags left out"
                    : documents.Count > 1 ? $"{documents.Count} documents, as a list"
                    : null);
        }
    }

    /// <summary>
    /// YAML can look like JSON too, such as [{a: 1}]. But with a double quote behind the brackets, or with
    /// a comment like in JavaScript, it was meant to be JSON, and what is wrong with that is what helps.
    /// </summary>
    private static bool IsMeantAsJson(string text)
    {
        var start = text.AsSpan().TrimStart();

        return start.StartsWith("//")
            || start.StartsWith("/*")
            || (start is ['{' or '[', ..] && start.TrimStart("[{ \t\r\n") is [] or ['"', ..]);
    }
}
