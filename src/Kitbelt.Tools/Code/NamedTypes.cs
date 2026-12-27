using System.Text;
using Kitbelt.Tools.Lines;

namespace Kitbelt.Tools.Code;

/// <summary>Gives each object of a JSON a type with a name. Two that look the same share one.</summary>
internal sealed class NamedTypes
{
    // They mean something else in at least one of the languages.
    private static readonly HashSet<string> Taken =
    [
        "Array", "Boolean", "Date", "DateTime", "DateTimeOffset", "Double", "Enum", "Error", "Exception", "Function", "Future", "Int32", "Int64",
        "Iterable", "JsonElement", "List", "Map", "Null", "Number", "Object", "Promise", "Record", "Set", "String", "Symbol", "Type",
    ];

    private readonly Dictionary<Shape, string> _names = [];
    private readonly Dictionary<string, string> _known = [];
    private readonly HashSet<string> _used = [];
    private readonly List<(string Name, Shape Shape)> _all = [];

    public NamedTypes(Shape root, string name)
    {
        // Row by row, so that the ones closest to the start get the short names.
        var next = new Queue<(Shape Shape, string Name)>();
        next.Enqueue((root, name));

        while (next.TryDequeue(out var one))
        {
            var (shape, wanted) = one;

            while (shape.Kind == ShapeKind.List)
            {
                shape = shape.Inside!;
            }

            if (shape.Kind != ShapeKind.Object || _names.ContainsKey(shape))
            {
                continue;
            }

            var look = new StringBuilder();
            Describe(shape, look);

            if (_known.TryGetValue(look.ToString(), out var same))
            {
                _names[shape] = same;
            }
            else
            {
                var given = Free(wanted);
                _names[shape] = _known[look.ToString()] = given;
                _all.Add((given, shape));
            }

            foreach (var field in shape.Fields)
            {
                next.Enqueue((field.Shape, field.Shape.Kind == ShapeKind.List ? Single(field.Name) : field.Name));
            }
        }
    }

    public IReadOnlyList<(string Name, Shape Shape)> All => _all;

    public string this[Shape shape] => _names[shape];

    /// <summary>A name that code can have, such as "orderItem" for "order-item".</summary>
    /// <param name="ownNames">Names that are taken already. It is added to them.</param>
    public static string Identifier(string name, bool isCapital, ISet<string> ownNames)
    {
        var plain = Plain(name, isCapital);
        var free = plain;

        for (var number = 2; !ownNames.Add(free); number++)
        {
            free = $"{plain}{number}";
        }

        return free;
    }

    private static string Plain(string name, bool isCapital)
    {
        var letters = string.Concat((isCapital ? LetterCase.Pascal(name) : LetterCase.Camel(name)).Where(char.IsLetterOrDigit));

        return letters.Length == 0 ? isCapital ? "Value" : "value"
            : char.IsDigit(letters[0]) ? (isCapital ? "N" : "n") + letters
            : letters;
    }

    private string Free(string wanted)
    {
        var plain = Plain(wanted, isCapital: true);
        return Identifier(Taken.Contains(plain) ? plain + "Data" : plain, isCapital: true, _used);
    }

    /// <summary>One of several, such as "category" for "categories".</summary>
    internal static string Single(string name) =>
        name.EndsWith("children", StringComparison.OrdinalIgnoreCase) ? name[..^3]
        : name.EndsWith("people", StringComparison.OrdinalIgnoreCase) ? name[..^6] + (name[^6] == 'P' ? "Person" : "person")
        : name.Length > 4 && name.EndsWith("ies", StringComparison.Ordinal) ? name[..^3] + "y"
        : name.Length > 4 && Sibilants.Any(ending => name.EndsWith(ending, StringComparison.Ordinal)) ? name[..^2]
        : name.Length > 3 && name[^1] == 's' && name[^2] is not ('s' or 'u' or 'i') ? name[..^1]
        : name;

    private static readonly string[] Sibilants = ["sses", "xes", "ches", "shes", "zzes"];

    private static void Describe(Shape shape, StringBuilder look)
    {
        look.Append((int)shape.Kind).Append(shape.CanBeNull ? '?' : ' ');

        if (shape.Inside is { } inside)
        {
            look.Append('[');
            Describe(inside, look);
            look.Append(']');
        }

        if (shape.Kind == ShapeKind.Object)
        {
            look.Append('{');

            foreach (var field in shape.Fields)
            {
                look.Append(field.Name.Length).Append(field.Name).Append(field.IsOptional ? '?' : ' ');
                Describe(field.Shape, look);
            }

            look.Append('}');
        }
    }
}
