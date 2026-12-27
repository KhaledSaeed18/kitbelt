namespace Kitbelt.Tools.Sql;

/// <summary>A word, or everything in a pair of brackets or between CASE and END.</summary>
/// <param name="Start">The word, or the one that opens.</param>
/// <param name="End">The one that closes. Null for a word.</param>
internal sealed record SqlNode(SqlPart Start, IReadOnlyList<SqlNode> Inside, SqlPart? End)
{
    // More than anybody writes, and few enough that nothing runs out of memory.
    private const int MaxDepth = 300;

    public string? Word => End is null ? Start.Word : null;

    public bool IsCase => End is not null && Start.Word == "CASE";

    /// <exception cref="SqlMistake">A bracket has no other one.</exception>
    public static IReadOnlyList<SqlNode> Of(IReadOnlyList<SqlPart> parts)
    {
        var open = new Stack<(SqlPart? Start, List<SqlNode> Inside)>();
        open.Push((null, []));

        foreach (var part in parts)
        {
            if (part.Token.Kind == SqlKind.Open || part.Word == "CASE")
            {
                open.Push((part, []));

                if (open.Count > MaxDepth)
                {
                    throw new SqlMistake($"There are more than {MaxDepth} brackets inside each other here, which is too much for Kitbelt.", part.Token.Position);
                }
            }
            else if (part.Token.Kind == SqlKind.Close)
            {
                Loosen(open);

                if (open.Count == 1)
                {
                    throw new SqlMistake("This ) closes a bracket that was never opened.", part.Token.Position);
                }

                Close(open, part);
            }
            else if (part.Word == "END" && open.Peek().Start?.Word == "CASE")
            {
                Close(open, part);
            }
            else
            {
                open.Peek().Inside.Add(new(part, [], null));
            }
        }

        Loosen(open);

        return open.Count == 1 ? open.Pop().Inside
            : throw new SqlMistake("This ( is never closed.", open.Peek().Start!.Token.Position);
    }

    private static void Close(Stack<(SqlPart? Start, List<SqlNode> Inside)> open, SqlPart end)
    {
        var (start, inside) = open.Pop();
        open.Peek().Inside.Add(new(start!, inside, end));
    }

    /// <summary>A CASE without an END is a word like any other.</summary>
    private static void Loosen(Stack<(SqlPart? Start, List<SqlNode> Inside)> open)
    {
        while (open.Peek().Start?.Word == "CASE")
        {
            var (start, inside) = open.Pop();
            open.Peek().Inside.Add(new(start!, [], null));
            open.Peek().Inside.AddRange(inside);
        }
    }
}
