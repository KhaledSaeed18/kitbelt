using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Yaml;

/// <summary>Turns JSON into YAML, and YAML into JSON. It sees by itself which one it got.</summary>
public static partial class JsonYamlTool
{
    private const string Indent = "indent";

    public static TextTool Tool { get; } = new()
    {
        Id = "json-yaml",
        Command = "yaml",
        Name = "JSON and YAML",
        Description = "Turn JSON into YAML and back",
        Group = ToolGroups.Text,
        Section = "Convert",
        Icon = "\uE8AB",
        OtherWords = ["yaml", "yml", "json to yaml", "yaml to json"],
        InputHint = "Paste or type JSON or YAML",
        Options = [new(Indent, "Indent", "2 spaces", "4 spaces")],
        KeepLines = true,
        Fits = text => text.AsSpan().TrimStart("\uFEFF \t\r\n") is ['{' or '[', _, ..] || LooksLikeYaml().IsMatch(text),
        Run = Run,
    };

    /// <summary>Several lines, and the first one is --- or a name with a colon.</summary>
    [GeneratedRegex(@"\A\s*(---|(- )?[\w.""'/-]+:( [^\n]*)?)\r?\n\s*\S")]
    private static partial Regex LooksLikeYaml();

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
            return Convert(input.Text[mark..], input.Options[Indent] == "4 spaces" ? 4 : 2);
        }
        catch (JsonMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
        catch (YamlMistake mistake)
        {
            return new TextResult("") { Problem = new(mistake.Message, mistake.Position + mark) };
        }
    }

    private static TextResult Convert(string text, int indent)
    {
        try
        {
            return ToYaml(text, indent);
        }
        catch (JsonMistake) when (!IsMeantAsJson(text))
        {
            return ToJson(text, indent);
        }
    }

    private static TextResult ToYaml(string text, int indent)
    {
        var source = JsonSource.Read(text);

        return new TextResult(new YamlWriter(indent).Write(source.Root))
        {
            Note = source.HasComments ? "Comments left out" : "JSON to YAML",
        };
    }

    private static TextResult ToJson(string text, int indent)
    {
        var source = YamlSource.Read(text);
        var documents = source.Documents;

        if (documents.Count == 0)
        {
            return TextResult.Empty;
        }

        var result = documents.Count == 1
            ? documents[0]
            : new JsonItem(JsonKind.Array)
            {
                Entries = [.. documents.Select(document => new JsonEntry(null, null, document))],
            };

        return new TextResult(new JsonWriter(new string(' ', indent), sort: false).Write(result))
        {
            Note = source.HasComments ? source.HasTags ? "Comments, tags left out" : "Comments left out"
                : source.HasTags ? "Tags left out"
                : documents.Count > 1 ? $"{documents.Count} documents, as a list"
                : "YAML to JSON",
        };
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
