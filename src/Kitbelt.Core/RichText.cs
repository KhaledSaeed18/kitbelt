using System.Collections;
using System.Runtime.CompilerServices;

namespace Kitbelt.Core;

/// <summary>A part of a text with headings, lists and the like.</summary>
public abstract record RichBlock;

/// <param name="Level">1 for the largest, up to 6.</param>
public sealed record RichHeading(int Level, RichParts<RichInline> Text) : RichBlock;

public sealed record RichParagraph(RichParts<RichInline> Text) : RichBlock;

/// <param name="Language">What comes behind the fence, or nothing.</param>
public sealed record RichCode(string Text, string Language) : RichBlock;

public sealed record RichQuote(RichParts<RichBlock> Blocks) : RichBlock;

/// <param name="Start">The first number, or null for a list with points.</param>
/// <param name="IsTight">Whether there is no empty line between its items.</param>
public sealed record RichList(int? Start, bool IsTight, RichParts<RichItem> Items) : RichBlock;

/// <param name="IsDone">For a list of tasks, whether this one is ticked. Null for any other list.</param>
public sealed record RichItem(bool? IsDone, RichParts<RichBlock> Blocks);

/// <param name="Rows">The first one holds the headings. All have the same number of cells.</param>
public sealed record RichTable(RichParts<RichSide> Sides, RichParts<RichParts<RichParts<RichInline>>> Rows) : RichBlock;

public sealed record RichLine : RichBlock;

/// <summary>HTML in between, as it was written.</summary>
/// <param name="Text">What can be read of it, without the tags.</param>
public sealed record RichHtml(string Html, RichParts<RichInline> Text) : RichBlock;

public enum RichSide
{
    None,
    Left,
    Center,
    Right,
}

/// <summary>A part of a line.</summary>
public abstract record RichInline;

public sealed record RichWords(string Text) : RichInline;

public sealed record RichInlineCode(string Text) : RichInline;

/// <param name="IsHard">Whether a new line begins, and not only a space.</param>
public sealed record RichBreak(bool IsHard) : RichInline;

public sealed record RichStyled(RichStyle Style, RichParts<RichInline> Text) : RichInline;

public sealed record RichLink(string Address, string? Title, RichParts<RichInline> Text) : RichInline;

/// <param name="Words">What to say in its place.</param>
public sealed record RichImage(string Address, string? Title, string Words) : RichInline;

public sealed record RichTag(string Html) : RichInline;

public enum RichStyle
{
    Italic,
    Bold,
    Struck,
}

/// <summary>A list that is the same as another one with the same content, so a page can keep what hasn't changed.</summary>
[CollectionBuilder(typeof(RichParts), nameof(RichParts.Of))]
public sealed class RichParts<T>(T[] parts) : IReadOnlyList<T>, IEquatable<RichParts<T>>
{
    private readonly T[] _parts = parts;

    public int Count => _parts.Length;

    public T this[int index] => _parts[index];

    public bool Equals(RichParts<T>? other) => other is not null && _parts.AsSpan().SequenceEqual(other._parts);

    public override bool Equals(object? other) => Equals(other as RichParts<T>);

    public override int GetHashCode() => _parts.Length;

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_parts).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public static class RichParts
{
    public static RichParts<T> Of<T>(ReadOnlySpan<T> parts) => new(parts.ToArray());
}
