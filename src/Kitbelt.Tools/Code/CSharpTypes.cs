using System.Text;

namespace Kitbelt.Tools.Code;

/// <summary>Writes the types of a JSON as records for System.Text.Json.</summary>
internal static class CSharpTypes
{
    public static string Write(NamedTypes types)
    {
        var text = new StringBuilder();

        foreach (var (name, shape) in types.All)
        {
            // A property can't have the name of its type.
            var names = new HashSet<string> { name };
            var fields = shape.Fields.Select(field =>
                $"\n    [property: JsonPropertyName({Quoted.Double(field.Name)})] {TypeOf(field.Shape, types, field.IsOptional)} {NamedTypes.Identifier(field.Name, isCapital: true, names)}");

            text.Append($"public sealed record {name}({string.Join(',', fields)});\n\n");
        }

        var usings = text.ToString().Contains(" JsonElement", StringComparison.Ordinal) || text.ToString().Contains("<JsonElement", StringComparison.Ordinal)
            ? "using System.Text.Json;\nusing System.Text.Json.Serialization;"
            : "using System.Text.Json.Serialization;";

        return $"{usings}\n\n{text.ToString().TrimEnd('\n')}";
    }

    private static string TypeOf(Shape shape, NamedTypes types, bool isOptional = false)
    {
        var type = shape.Kind switch
        {
            ShapeKind.Flag => "bool",
            ShapeKind.Whole => "int",
            ShapeKind.LargeWhole => "long",
            ShapeKind.Number => "double",
            ShapeKind.Time => "DateTimeOffset",
            ShapeKind.Text => "string",
            ShapeKind.Object => types[shape],
            ShapeKind.List => $"IReadOnlyList<{TypeOf(shape.Inside!, types)}>",
            _ => "JsonElement",
        };

        return shape.CanBeNull || isOptional ? type + "?" : type;
    }
}
