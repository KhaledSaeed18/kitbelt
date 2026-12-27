using System.Text;

namespace Kitbelt.Tools.Code;

/// <summary>Writes the types of a JSON as classes with fromJson and toJson.</summary>
internal static class DartTypes
{
    private static readonly HashSet<string> Words =
    [
        "assert", "await", "break", "case", "catch", "class", "const", "continue", "default", "do", "else", "enum", "extends", "false", "final",
        "finally", "for", "if", "in", "is", "new", "null", "rethrow", "return", "super", "switch", "this", "throw", "true", "try", "var", "void",
        "while", "with", "yield", "hashCode", "runtimeType", "toString", "noSuchMethod", "toJson", "json",
    ];

    public static string Write(NamedTypes types)
    {
        var text = new StringBuilder();

        foreach (var (name, shape) in types.All)
        {
            var names = new HashSet<string>(Words);
            var fields = shape.Fields.Select(field => (Name: NamedTypes.Identifier(field.Name, isCapital: false, names), Key: Quoted.Dart(field.Name), Field: field)).ToArray();

            text.Append($"class {name} {{\n");

            if (fields.Length == 0)
            {
                text.Append($"  const {name}();\n\n  factory {name}.fromJson(Map<String, dynamic> json) => const {name}();\n\n  Map<String, dynamic> toJson() => {{}};\n}}\n\n");
                continue;
            }

            text.Append($"  const {name}({{\n");

            foreach (var (own, _, field) in fields)
            {
                text.Append($"    {(IsNullable(field.Shape, field.IsOptional) ? "" : "required ")}this.{own},\n");
            }

            text.Append($"  }});\n\n  factory {name}.fromJson(Map<String, dynamic> json) => {name}(\n");

            foreach (var (own, key, field) in fields)
            {
                text.Append($"        {own}: {Read(field.Shape, $"json[{key}]", types, field.IsOptional)},\n");
            }

            text.Append("      );\n\n");

            foreach (var (own, _, field) in fields)
            {
                text.Append($"  final {TypeOf(field.Shape, types, field.IsOptional)} {own};\n");
            }

            text.Append("\n  Map<String, dynamic> toJson() => {\n");

            foreach (var (own, key, field) in fields)
            {
                text.Append($"        {(field.IsOptional ? $"if ({own} != null) " : "")}{key}: {own},\n");
            }

            text.Append("      };\n}\n\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private static bool IsNullable(Shape shape, bool isOptional) => shape.CanBeNull || isOptional || shape.Kind is ShapeKind.Unknown or ShapeKind.Mixed;

    private static string TypeOf(Shape shape, NamedTypes types, bool isOptional = false)
    {
        var type = shape.Kind switch
        {
            ShapeKind.Flag => "bool",
            ShapeKind.Whole or ShapeKind.LargeWhole => "int",
            ShapeKind.Number => "double",
            ShapeKind.Time or ShapeKind.Text => "String",
            ShapeKind.Object => types[shape],
            ShapeKind.List => $"List<{TypeOf(shape.Inside!, types)}>",
            _ => "Object",
        };

        return IsNullable(shape, isOptional) ? type + "?" : type;
    }

    private static string Read(Shape shape, string value, NamedTypes types, bool isOptional = false)
    {
        var mark = IsNullable(shape, isOptional) ? "?" : "";

        return shape.Kind switch
        {
            // A whole number can stand where others have a point, and Dart takes the two apart.
            ShapeKind.Number => $"({value} as num{mark}){mark}.toDouble()",
            ShapeKind.Object => $"{(mark.Length > 0 ? $"{value} == null ? null : " : "")}{types[shape]}.fromJson({value} as Map<String, dynamic>)",
            ShapeKind.List when shape.Inside!.Kind is ShapeKind.Unknown or ShapeKind.Mixed => $"{value} as List<dynamic>{mark}",
            ShapeKind.List => $"({value} as List<dynamic>{mark}){mark}.map((item) => {Read(shape.Inside!, "item", types)}).toList()",
            ShapeKind.Unknown or ShapeKind.Mixed => value,
            _ => $"{value} as {TypeOf(shape, types, isOptional)}",
        };
    }
}
