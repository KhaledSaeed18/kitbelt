using System.Xml;
using System.Xml.Schema;

namespace Kitbelt.Tools.Xml;

/// <summary>Checks XML against an XSD.</summary>
internal static class XmlSchemas
{
    /// <returns>What doesn't fit, in the order of the text.</returns>
    /// <exception cref="XmlSchemaException">The XSD has a mistake itself.</exception>
    /// <exception cref="XmlException">The XSD isn't XML.</exception>
    public static IReadOnlyList<XmlMistake> Check(string text, FileInfo schema)
    {
        var problems = new List<XmlMistake>();
        var schemas = new XmlSchemaSet { XmlResolver = new LocalFiles() };

        using (var data = TypedFile.OpenShared(schema))
        using (var reader = XmlReader.Create(data, new() { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore }, new Uri(schema.FullName).AbsoluteUri))
        {
            schemas.Add(null, reader);
        }

        schemas.Compile();

        var settings = XmlTool.Settings();
        settings.Schemas = schemas;
        settings.ValidationType = ValidationType.Schema;
        settings.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings;
        settings.ValidationEventHandler += (_, e) =>
            problems.Add(new(XmlMistake.Clean(e.Message), XmlMistake.PositionOf(text, e.Exception.LineNumber, e.Exception.LinePosition)));

        using var checking = XmlReader.Create(new StringReader(text), settings);

        while (checking.Read())
        {
        }

        return problems;
    }

    /// <summary>An XSD can use others next to it, but nothing is ever loaded from the internet or another PC.</summary>
    private sealed class LocalFiles : XmlUrlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            absoluteUri is { IsFile: true, IsUnc: false }
                ? base.GetEntity(absoluteUri, role, ofObjectToReturn)
                : throw new XmlException($"It needs {absoluteUri}, and Kitbelt only reads files of this PC.");
    }
}
