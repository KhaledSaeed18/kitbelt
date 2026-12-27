using System.Text.RegularExpressions;
using Kitbelt.Core;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Code;

/// <summary>Writes the types that fit a JSON.</summary>
public static partial class JsonToCodeTool
{
    private const string Language = "language";
    private const string TypeScript = "TypeScript";
    private const string CSharp = "C#";
    private const string Dart = "Dart";

    public static TextTool Tool { get; } = new()
    {
        Id = "json-to-code",
        Command = "types",
        Name = "JSON to code",
        Description = "Types for TypeScript, C# or Dart",
        Group = ToolGroups.Text,
        Section = "Make code",
        Icon = "\uE943",
        OtherWords = ["json to typescript", "json to c#", "json to dart", "interface from json", "class from json", "quicktype"],
        InputHint = "Paste an example of the JSON",
        Field = new("name", "Name", "The name of the type, such as Order") { IsFor = text => !string.IsNullOrWhiteSpace(text) },
        Options = [new(Language, "Language", TypeScript, CSharp, Dart)],
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        var name = input.Field.Trim();

        if (name.Length > 0 && !Name().IsMatch(name))
        {
            return new("") { Problem = new("A type is one word of letters and digits, such as Order.", 0, InField: true) };
        }

        JsonItem root;

        try
        {
            root = JsonSource.ReadLines(input.Text[0] == '\uFEFF' ? ' ' + input.Text[1..] : input.Text).Root;
        }
        catch (JsonMistake mistake)
        {
            return new("") { Problem = new(mistake.Message, mistake.Position) };
        }

        var shape = Shape.Of(root);
        var types = new NamedTypes(shape, name.Length > 0 ? name : "Root");

        if (types.All.Count == 0)
        {
            return new("") { Problem = new("There is no object in this JSON, so it needs no type.", 0) { IsAboutAll = true } };
        }

        return new(input.Options[Language] switch
        {
            CSharp => CSharpTypes.Write(types),
            Dart => DartTypes.Write(types),
            _ => TypeScriptTypes.Write(types),
        })
        {
            Note = (types.All.Count == 1 ? "1 type" : $"{types.All.Count} types") + (shape.Kind == ShapeKind.List ? $", the JSON is a list of {types.All[0].Name}" : ""),
        };
    }

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9]*\z")]
    private static partial Regex Name();
}
