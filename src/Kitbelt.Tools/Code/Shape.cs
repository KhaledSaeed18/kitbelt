using System.Globalization;
using System.Text.RegularExpressions;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Code;

internal enum ShapeKind
{
    /// <summary>Only null, or an empty list. It becomes whatever else shows up in the same place.</summary>
    Unknown,
    Flag,
    Whole,
    LargeWhole,
    Number,

    /// <summary>A text that is a date with a time, such as 2026-12-27T10:00:00Z.</summary>
    Time,
    Text,
    List,
    Object,

    /// <summary>Values that have nothing in common.</summary>
    Mixed,
}

/// <summary>What the values in one place of a JSON have in common.</summary>
internal sealed partial class Shape
{
    private readonly Dictionary<string, ShapeField> _fields = [];

    public ShapeKind Kind { get; private set; }

    public bool CanBeNull { get; private set; }

    /// <summary>What a list holds.</summary>
    public Shape? Inside { get; private set; }

    /// <summary>What an object has, in the order of the first one.</summary>
    public IReadOnlyCollection<ShapeField> Fields => _fields.Values;

    public static Shape Of(JsonItem item)
    {
        var shape = new Shape();

        switch (item.Kind)
        {
            case JsonKind.Null:
                shape.CanBeNull = true;
                break;

            case JsonKind.True or JsonKind.False:
                shape.Kind = ShapeKind.Flag;
                break;

            case JsonKind.Number:
                shape.Kind = item.Written.AsSpan().ContainsAny('.', 'e', 'E') || !long.TryParse(item.Written, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    ? ShapeKind.Number
                    : number is >= int.MinValue and <= int.MaxValue ? ShapeKind.Whole : ShapeKind.LargeWhole;
                break;

            case JsonKind.Text:
                shape.Kind = Time().IsMatch(item.Text) ? ShapeKind.Time : ShapeKind.Text;
                break;

            case JsonKind.Array:
                shape.Kind = ShapeKind.List;
                shape.Inside = new();

                foreach (var entry in item.Entries)
                {
                    shape.Inside.Add(Of(entry.Value));
                }

                break;

            default:
                shape.Kind = ShapeKind.Object;

                foreach (var entry in item.Entries)
                {
                    shape._fields[entry.Name!] = new(entry.Name!, Of(entry.Value));
                }

                break;
        }

        return shape;
    }

    /// <summary>Widens it, so that it also fits the other one.</summary>
    private void Add(Shape other)
    {
        CanBeNull |= other.CanBeNull;

        if (other.Kind == ShapeKind.Unknown)
        {
            return;
        }

        if (Kind == ShapeKind.Unknown)
        {
            Kind = other.Kind;
            Inside = other.Inside;

            foreach (var field in other.Fields)
            {
                _fields[field.Name] = field;
            }

            return;
        }

        if (Kind == ShapeKind.List && other.Kind == ShapeKind.List)
        {
            Inside!.Add(other.Inside!);
        }
        else if (Kind == ShapeKind.Object && other.Kind == ShapeKind.Object)
        {
            foreach (var field in _fields.Values)
            {
                field.IsOptional |= !other._fields.ContainsKey(field.Name);
            }

            foreach (var field in other.Fields)
            {
                if (_fields.TryGetValue(field.Name, out var known))
                {
                    known.Shape.Add(field.Shape);
                    known.IsOptional |= field.IsOptional;
                }
                else
                {
                    field.IsOptional = true;
                    _fields[field.Name] = field;
                }
            }
        }
        else if (Kind != other.Kind)
        {
            Kind = (Kind, other.Kind) switch
            {
                ( >= ShapeKind.Whole and <= ShapeKind.Number, >= ShapeKind.Whole and <= ShapeKind.Number) => (ShapeKind)Math.Max((int)Kind, (int)other.Kind),
                (ShapeKind.Time or ShapeKind.Text, ShapeKind.Time or ShapeKind.Text) => ShapeKind.Text,
                _ => ShapeKind.Mixed,
            };

            Inside = null;
            _fields.Clear();
        }
    }

    [GeneratedRegex(@"\A\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d{1,7})?(Z|[+-]\d\d:\d\d)\z")]
    private static partial Regex Time();
}

/// <summary>A name in an object, and what stands behind it.</summary>
internal sealed class ShapeField(string name, Shape shape)
{
    public string Name => name;

    public Shape Shape => shape;

    /// <summary>Whether some of the objects don't have it.</summary>
    public bool IsOptional { get; set; }
}
