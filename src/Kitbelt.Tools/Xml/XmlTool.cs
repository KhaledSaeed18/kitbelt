using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Schema;
using Kitbelt.Core;

namespace Kitbelt.Tools.Xml;

/// <summary>Formats XML and checks it.</summary>
public static partial class XmlTool
{
    private const string Indent = "indent";

    public static TextTool Tool { get; } = new()
    {
        Id = "xml",
        Name = "XML",
        Description = "Format XML and check it against an XSD",
        Group = ToolGroups.Text,
        Section = "Format and check",
        Icon = "\uE8A5",
        OtherWords = ["xsd", "schema", "xml formatter", "soap"],
        InputHint = "Paste or type XML",
        Field = new("xsd", "XSD", "The path of an XSD to check it against"),
        Options = [new(Indent, "Indent", "2 spaces", "4 spaces", "Tabs", "One line")],
        KeepLines = true,
        // Also when it is broken, because then the page shows where.
        Fits = text => LooksLikeXml().IsMatch(text),
        Run = Run,
    };

    /// <summary>
    /// An entity can stand for many others, which is a known way to fill the memory with a few lines. Nothing is
    /// loaded from outside either.
    /// </summary>
    internal static XmlReaderSettings Settings() => new()
    {
        DtdProcessing = DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = 1_000_000,
    };

    [GeneratedRegex(@"\A\s*<(\?xml|!--|!DOCTYPE|[\w:.-]+(\s[^<>]*)?/?>)", RegexOptions.IgnoreCase)]
    private static partial Regex LooksLikeXml();

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        // The first line of XML has to be the very first, which is easily lost when copying.
        var text = input.Text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
        var before = input.Text.Length - text.Length;

        try
        {
            using (var reader = XmlReader.Create(new StringReader(text), Settings()))
            {
                while (reader.Read())
                {
                }
            }
        }
        catch (XmlException problem)
        {
            var mistake = XmlMistake.From(text, problem);
            return new("") { Problem = new(mistake.Message, mistake.Position + before) };
        }

        if (!string.IsNullOrWhiteSpace(input.Field) && Check(text, input.Field, before) is { } wrong)
        {
            return wrong;
        }

        return new(new XmlFormatter(input.Options[Indent] switch
        {
            "4 spaces" => "    ",
            "Tabs" => "\t",
            "One line" => null,
            _ => "  ",
        }).Write(text))
        {
            Note = string.IsNullOrWhiteSpace(input.Field) ? "Valid XML" : "Fits the XSD",
        };
    }

    /// <returns>Null when it fits.</returns>
    private static TextResult? Check(string text, string path, int before)
    {
        if (TypedFile.In(path) is not { } schema)
        {
            return InField("There is no file with this path. Copy as path in the menu of a file gives the whole one.");
        }

        try
        {
            var problems = XmlSchemas.Check(text, schema);

            return problems.Count == 0 ? null : new("")
            {
                Problem = new(problems.Count == 1 ? problems[0].Message : $"{problems[0].Message} This is the first of {problems.Count} problems.", problems[0].Position + before),
            };
        }
        catch (Exception problem) when (problem is XmlSchemaException or XmlException or IOException or UnauthorizedAccessException)
        {
            return InField($"Kitbelt can't use this XSD. {XmlMistake.Clean(problem.Message)}");
        }

        static TextResult InField(string message) => new("") { Problem = new(message, 0, InField: true) };
    }
}
