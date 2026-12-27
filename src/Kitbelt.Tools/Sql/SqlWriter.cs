using System.Text;

namespace Kitbelt.Tools.Sql;

/// <summary>
/// Puts every part of a query on a line of its own, and its values below when they don't fit on that line.
/// </summary>
internal sealed class SqlWriter(string indent)
{
    private const int Width = 80;

    // The longest first, because LEFT JOIN isn't a JOIN after a LEFT.
    private static readonly string[][] Clauses =
    [
        .. ((string[])[
            "LEFT OUTER JOIN", "RIGHT OUTER JOIN", "FULL OUTER JOIN", "NATURAL JOIN", "LEFT JOIN", "RIGHT JOIN", "FULL JOIN", "INNER JOIN",
            "CROSS JOIN", "JOIN", "SELECT DISTINCT", "SELECT", "FROM", "WHERE", "GROUP BY", "ORDER BY", "PARTITION BY", "HAVING", "QUALIFY",
            "LIMIT", "OFFSET", "FETCH", "UNION ALL", "UNION", "INTERSECT", "EXCEPT", "INSERT INTO", "VALUES", "UPDATE", "SET", "DELETE FROM",
            "RETURNING", "WINDOW", "WITH RECURSIVE", "WITH", "ON CONFLICT", "ON DUPLICATE KEY",
        ]).Select(clause => clause.Split(' ')),
    ];

    private static readonly HashSet<string> OnlyFirst = ["WITH", "UPDATE", "SET"];
    private static readonly HashSet<string> Starts = ["SELECT", "WITH", "INSERT", "UPDATE", "DELETE", "VALUES"];

    private readonly StringBuilder _text = new();
    private int _lineStart;
    private bool _mustBreak;

    public string Write(IReadOnlyList<SqlNode> nodes)
    {
        var statement = new List<SqlNode>();
        var isFirst = true;

        for (var i = 0; i < nodes.Count; i++)
        {
            statement.Add(nodes[i]);

            if (nodes[i].Start.Token.Kind == SqlKind.Semicolon || i == nodes.Count - 1)
            {
                // A comment behind the end still belongs to it.
                while (i + 1 < nodes.Count && nodes[i + 1].Start.IsCommentBehind)
                {
                    statement.Add(nodes[++i]);
                }

                if (!isFirst)
                {
                    Break(0);
                    _text.Append('\n');
                    _lineStart = _text.Length;
                }

                WriteQuery(statement, 0);
                statement = [];
                isFirst = false;
            }
        }

        return _text.ToString();
    }

    private void WriteQuery(IReadOnlyList<SqlNode> nodes, int level)
    {
        var isFirst = true;

        foreach (var (words, isClause, content) in Split(nodes))
        {
            var rest = content;

            // The comments above it.
            while (rest.Count > 0 && rest[0].Start.IsComment)
            {
                Next();
                WriteNodes([rest[0]], level);
                rest = rest[1..];
            }

            if (rest.Count == 0)
            {
                continue;
            }

            Next();

            if (!isClause || Flat(rest, Width - (level * indent.Length)) is not null)
            {
                WriteNodes(rest, level);
                continue;
            }

            var name = rest[words - 1].Word!;
            WriteNodes(rest[..words], level);
            rest = rest[words..];

            if (name is "WHERE" or "HAVING" or "QUALIFY" or "JOIN")
            {
                WriteEach(SplitBefore(rest, name == "JOIN"), level + 1, isBelow: false);
            }
            else if (content.First(node => !node.Start.IsComment).Word == "WITH")
            {
                WriteEach(SplitAfterCommas(rest), level, isBelow: false);
            }
            else if (SplitAfterCommas(rest) is var items && (items.Count > 1 || name is "SELECT" or "DISTINCT"))
            {
                WriteEach(items, level + 1, isBelow: true);
            }
            else
            {
                WriteNodes(rest, level);
            }
        }

        void Next()
        {
            if (!isFirst)
            {
                Break(level);
            }

            isFirst = false;
        }
    }

    private void WriteEach(IReadOnlyList<List<SqlNode>> items, int level, bool isBelow)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0 || isBelow)
            {
                Break(level);
            }

            WriteNodes(items[i], level);
        }
    }

    /// <summary>One after the other. A bracket that has no room opens, and its content goes below.</summary>
    private void WriteNodes(IReadOnlyList<SqlNode> nodes, int level)
    {
        foreach (var node in nodes)
        {
            if (node.End is null || Flat([node], Width - Column) is not null)
            {
                WriteFlat(node, level);
                continue;
            }

            Put(node.Start, level);

            if (node.IsCase)
            {
                WriteEach(SplitCase(node.Inside), level + 1, isBelow: node.Inside is [{ Word: "WHEN" }, ..]);
            }
            else if (node.Inside.FirstOrDefault(inside => !inside.Start.IsComment)?.Word is { } word && (Starts.Contains(word) || word is "PARTITION" or "ORDER"))
            {
                Break(level + 1);
                WriteQuery(node.Inside, level + 1);
            }
            else if (SplitAfterCommas(node.Inside) is { Count: > 1 } items)
            {
                WriteEach(items, level + 1, isBelow: true);
            }
            else
            {
                WriteEach(SplitBefore(node.Inside, isJoin: false), level + 1, isBelow: true);
            }

            Break(level);
            Put(node.End, level);
        }
    }

    private void WriteFlat(SqlNode node, int level)
    {
        Put(node.Start, level);

        foreach (var inside in node.Inside)
        {
            WriteFlat(inside, level);
        }

        if (node.End is not null)
        {
            Put(node.End, level);
        }
    }

    private int Column => _text.Length - _lineStart;

    private void Put(SqlPart part, int level)
    {
        if (_mustBreak || (part.IsComment && part.Token.HasBreak && !string.IsNullOrWhiteSpace(Line)))
        {
            Break(level);
        }

        if (part.NeedsSpace && !string.IsNullOrWhiteSpace(Line))
        {
            _text.Append(' ');
        }

        _text.Append(part.Token.Text);
        _mustBreak = part.Token.Kind == SqlKind.LineComment;
    }

    private string Line => _text.ToString(_lineStart, Math.Min(Column, Width));

    private void Break(int level)
    {
        _mustBreak = false;

        // Already at the start of a line, after a comment for example.
        if (!string.IsNullOrWhiteSpace(Line))
        {
            _text.Append('\n');
            _lineStart = _text.Length;
        }

        _text.Length = _lineStart;

        for (; level > 0; level--)
        {
            _text.Append(indent);
        }
    }

    /// <summary>Everything on one line. Null when it is longer than that, or a comment needs the end of a line.</summary>
    private static string? Flat(IReadOnlyList<SqlNode> nodes, int width)
    {
        var text = new StringBuilder();
        return nodes.All(Add) ? text.ToString() : null;

        bool Add(SqlNode node) => Append(node.Start) && node.Inside.All(Add) && (node.End is null || Append(node.End));

        bool Append(SqlPart part)
        {
            text.Append(part.NeedsSpace && text.Length > 0 ? " " : "").Append(part.Token.Text);
            return text.Length <= width && part.Token.Kind != SqlKind.LineComment && !(part.IsComment && (part.Token.HasBreak || part.Token.Text.Contains('\n')));
        }
    }

    /// <returns>For each clause how many words its name has, comments in front included.</returns>
    private static List<(int Words, bool IsClause, List<SqlNode> Content)> Split(IReadOnlyList<SqlNode> nodes)
    {
        var clauses = new List<(int Words, bool IsClause, List<SqlNode> Content)> { (0, false, []) };
        var isQuery = false;
        var first = nodes.FirstOrDefault(node => !node.Start.IsComment)?.Word;

        for (var i = 0; i < nodes.Count; i++)
        {
            // In CREATE TABLE and the like nothing is a clause, up to a query inside.
            isQuery |= nodes[i].Word is { } word && Starts.Contains(word)
                && (word is "SELECT" || clauses is [(_, _, var before)] && before.All(node => node.Start.IsComment) || (word == "WITH" && i > 0 && nodes[i - 1].Word == "AS"))
                || (i == 0 && nodes[i].Word is "PARTITION" or "ORDER");

            if (isQuery && ClauseAt(nodes, i, first) is > 0 and var words)
            {
                var content = new List<SqlNode>();
                var last = clauses[^1].Content;

                // A comment on the line above is about what comes.
                while (last.Count > 0 && last[^1].Start.IsComment && !last[^1].Start.IsCommentBehind)
                {
                    content.Insert(0, last[^1]);
                    last.RemoveAt(last.Count - 1);
                }

                clauses.Add((words, true, content));
                content.AddRange(nodes.Skip(i).Take(words));
                i += words - 1;
                continue;
            }

            clauses[^1].Content.Add(nodes[i]);
        }

        return [.. clauses.Where(clause => clause.Content.Count > 0)];
    }

    private static int ClauseAt(IReadOnlyList<SqlNode> nodes, int at, string? first)
    {
        if (nodes[at].Word is not { } word)
        {
            return 0;
        }

        var before = at > 0 ? nodes[at - 1].Word : null;

        // FOR UPDATE, DO UPDATE SET, TIMESTAMP WITH TIME ZONE and IS DISTINCT FROM are something else.
        if ((OnlyFirst.Contains(word) && nodes.Take(at).Any(node => !node.Start.IsComment) && !(word == "SET" && first is "UPDATE" or "WITH") && !(word == "WITH" && before == "AS")
                && !(word == "UPDATE" && first == "WITH" && nodes[at - 1].End is not null))
            || (word == "FROM" && before == "DISTINCT" && at > 1 && nodes[at - 2].Word is "IS" or "NOT"))
        {
            return 0;
        }

        foreach (var clause in Clauses)
        {
            if (at + clause.Length <= nodes.Count && clause.Select((name, i) => nodes[at + i].Word == name).All(same => same))
            {
                return clause.Length;
            }
        }

        return 0;
    }

    /// <summary>Every value with the comma and the comment behind it.</summary>
    private static List<List<SqlNode>> SplitAfterCommas(IReadOnlyList<SqlNode> nodes)
    {
        var items = new List<List<SqlNode>> { new() };

        for (var i = 0; i < nodes.Count; i++)
        {
            items[^1].Add(nodes[i]);

            if (nodes[i].Start.Token.Kind == SqlKind.Comma)
            {
                while (i + 1 < nodes.Count && nodes[i + 1].Start.IsCommentBehind)
                {
                    items[^1].Add(nodes[++i]);
                }

                items.Add([]);
            }
        }

        items.RemoveAll(item => item.Count == 0);
        return items;
    }

    /// <summary>Conditions, each one with its AND or OR in front.</summary>
    private static List<List<SqlNode>> SplitBefore(IReadOnlyList<SqlNode> nodes, bool isJoin)
    {
        var isBetween = false;

        return SplitAt(nodes, word =>
        {
            // The AND of BETWEEN 1 AND 5 isn't a condition.
            var isCondition = word == "OR" || (word == "AND" && !isBetween) || (isJoin && word is "ON" or "USING");
            isBetween = word == "BETWEEN" || (isBetween && word != "AND");
            return isCondition;
        });
    }

    private static List<List<SqlNode>> SplitCase(IReadOnlyList<SqlNode> nodes) => SplitAt(nodes, word => word is "WHEN" or "ELSE");

    private static List<List<SqlNode>> SplitAt(IReadOnlyList<SqlNode> nodes, Func<string, bool> isStart)
    {
        var items = new List<List<SqlNode>> { new() };

        foreach (var node in nodes)
        {
            if (node.Word is { } word && isStart(word) && items[^1].Count > 0)
            {
                items.Add([]);

                while (items[^2] is { Count: > 0 } last && last[^1].Start.IsComment && !last[^1].Start.IsCommentBehind)
                {
                    items[^1].Insert(0, last[^1]);
                    last.RemoveAt(last.Count - 1);
                }
            }

            items[^1].Add(node);
        }

        items.RemoveAll(item => item.Count == 0);
        return items;
    }
}
