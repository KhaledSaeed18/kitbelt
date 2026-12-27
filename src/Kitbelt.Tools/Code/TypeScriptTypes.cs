using System.Text;
using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Code;

/// <summary>Writes the types of a JSON as interfaces.</summary>
internal static partial class TypeScriptTypes
{
    public static string Write(NamedTypes types)
    {
        var text = new StringBuilder();

        foreach (var (name, shape) in types.All)
        {
            text.Append($"export interface {name} {{\n");

            foreach (var field in shape.Fields)
            {
                text.Append($"  {(Name().IsMatch(field.Name) ? field.Name : Quoted.Double(field.Name))}{(field.IsOptional ? "?" : "")}: {TypeOf(field.Shape, types)};\n");
            }

            text.Append("}\n\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private static string TypeOf(Shape shape, NamedTypes types)
    {
        var type = shape.Kind switch
        {
            ShapeKind.Flag => "boolean",
            ShapeKind.Whole or ShapeKind.LargeWhole or ShapeKind.Number => "number",
            ShapeKind.Time or ShapeKind.Text => "string",
            ShapeKind.Object => types[shape],
            ShapeKind.List => TypeOf(shape.Inside!, types) is var inside && inside.Contains(' ') ? $"({inside})[]" : $"{inside}[]",
            _ => "unknown",
        };

        return shape.CanBeNull && type != "unknown" ? $"{type} | null" : type;
    }

    [GeneratedRegex(@"\A[A-Za-z_$][A-Za-z0-9_$]*\z")]
    private static partial Regex Name();
}
