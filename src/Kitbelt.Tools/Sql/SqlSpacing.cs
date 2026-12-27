namespace Kitbelt.Tools.Sql;

/// <summary>A word or a sign the way it is written in the result.</summary>
/// <param name="Token">With its keyword in capitals, when that was asked for.</param>
/// <param name="Word">The keyword in capitals. Null for everything else.</param>
internal sealed record SqlPart(SqlToken Token, string? Word, bool NeedsSpace)
{
    public bool IsComment => Token.Kind is SqlKind.Comment or SqlKind.LineComment;

    /// <summary>Written behind something, and not on a line of its own.</summary>
    public bool IsCommentBehind => IsComment && !Token.HasBreak;
}

/// <summary>
/// Knows the keywords, and where a space belongs. What it isn't sure about keeps the space that it had, so a
/// query never changes its meaning.
/// </summary>
internal static class SqlSpacing
{
    private static readonly HashSet<string> Keywords =
    [
        .. ("ADD ALL ALTER AND ANY AS ASC BEGIN BETWEEN BY CASE CHECK COLLATE COMMIT CONSTRAINT CREATE CROSS DECLARE DEFAULT DELETE DESC "
            + "DISTINCT DROP ELSE END ESCAPE EXCEPT EXISTS EXPLAIN FALSE FETCH FOREIGN FROM GRANT GROUP HAVING ILIKE IN INNER INSERT INTERSECT "
            + "INTERVAL INTO IS JOIN LATERAL LIKE LIMIT MERGE NATURAL NOT NULL NULLS OFFSET ON OR ORDER OUTER OVER PARTITION PRIMARY QUALIFY "
            + "RECURSIVE REFERENCES RETURNING REVOKE ROLLBACK SELECT SET TABLE THEN TOP TRUE TRUNCATE UNION UNIQUE UPDATE USING VALUES WHEN "
            + "WHERE WINDOW WITH").Split(' '),
    ];

    // These can also be the name of a column or a function, so what stands in front decides.
    private static readonly Dictionary<string, string[]> After = new()
    {
        ["KEY"] = ["PRIMARY", "FOREIGN", "DUPLICATE"],
        ["DUPLICATE"] = ["ON"],
        ["CONFLICT"] = ["ON"],
        ["DO"] = [")", "CONFLICT"],
        ["NOTHING"] = ["DO"],
        ["FIRST"] = ["NULLS", "FETCH"],
        ["LAST"] = ["NULLS"],
        ["NEXT"] = ["FETCH"],
        ["VIEW"] = ["CREATE", "DROP", "ALTER", "REPLACE", "MATERIALIZED"],
        ["INDEX"] = ["CREATE", "DROP", "ALTER", "UNIQUE"],
        ["REPLACE"] = ["OR"],
        ["IF"] = ["TABLE", "INDEX", "VIEW"],
        ["COLUMN"] = ["ADD", "DROP", "ALTER"],
        ["MATERIALIZED"] = ["CREATE", "DROP", "AS", "NOT"],
    };

    private static readonly HashSet<string> BeforeJoin = ["LEFT", "RIGHT", "FULL"];

    // With a space on both sides, unless a minus or a star stands for something else.
    private static readonly HashSet<string> Calculating = ["=", "<", ">", "<=", ">=", "<>", "!=", "+", "-", "*", "/", "%", "||", "+=", "-=", "=>", ":="];

    public static List<SqlPart> Of(List<SqlToken> tokens, bool withCapitals)
    {
        var parts = new List<SqlPart>(tokens.Count);
        var isBinary = false;

        for (var i = 0; i < tokens.Count; i++)
        {
            var (token, before) = (tokens[i], i > 0 ? parts[^1] : null);
            var word = token.Kind == SqlKind.Word ? KeywordAt(tokens, i, before) : null;
            var wasBinary = isBinary;
            isBinary = token.Kind == SqlKind.Operator && Calculating.Contains(token.Text) && (token.Text is not ("+" or "-" or "*") || IsValue(before));
            var needsSpace = before is not null && NeedsSpace(before, wasBinary, token, isBinary);

            parts.Add(new(word is not null && withCapitals ? token with { Text = word } : token, word, needsSpace));
        }

        return parts;
    }

    private static string? KeywordAt(List<SqlToken> tokens, int at, SqlPart? before)
    {
        var next = at + 1 < tokens.Count ? tokens[at + 1] : null;

        var word = tokens[at].Text.ToUpperInvariant();

        // A name with its table, or a type such as timestamp with time zone.
        if (before?.Token.Kind == SqlKind.Dot || next?.Kind == SqlKind.Dot || (word == "WITH" && next?.Text.ToUpperInvariant() is "TIME" or "LOCAL"))
        {
            return null;
        }

        var isKeyword = Keywords.Contains(word)
            || (After.TryGetValue(word, out var fitting) && before is not null && fitting.Contains(before.Word ?? before.Token.Text))
            || (BeforeJoin.Contains(word) && next?.Text.ToUpperInvariant() is "JOIN" or "OUTER");

        return isKeyword ? word : null;
    }

    /// <summary>Whether something ends here that can be calculated with.</summary>
    private static bool IsValue(SqlPart? part) =>
        part is not null && (part.Token.Kind is SqlKind.Text or SqlKind.Close || (part.Token.Kind == SqlKind.Word && part.Word is null or "NULL" or "END" or "TRUE" or "FALSE"));

    private static bool NeedsSpace(SqlPart before, bool isBeforeBinary, SqlToken token, bool isBinary)
    {
        var last = before.Token;

        return (last.Kind, token.Kind) switch
        {
            (_, SqlKind.Comma or SqlKind.Semicolon) => false,
            (SqlKind.Comment or SqlKind.LineComment, _) or (_, SqlKind.Comment or SqlKind.LineComment) => true,
            (SqlKind.Open, _) or (_, SqlKind.Close) => false,

            // Closer together, these would be read as one sign or one number.
            (SqlKind.Operator, SqlKind.Operator) when token.HasSpace => true,
            (SqlKind.Dot, SqlKind.Word) when token.HasSpace && char.IsAsciiDigit(token.Text[0]) => true,
            (SqlKind.Dot, _) or (_, SqlKind.Dot) => false,
            (SqlKind.Comma or SqlKind.Semicolon, _) => true,
            _ when token.Text == "::" => false,
            _ when last.Text == "::" => token.HasSpace && !char.IsLetter(token.Text[0]),
            _ when isBinary || isBeforeBinary => true,

            // What stands between SELECT and FROM, and not a sign to calculate with.
            (SqlKind.Operator, _) when last.Text == "*" => true,
            (SqlKind.Operator, _) => token.HasSpace,
            (_, SqlKind.Operator) => token.HasSpace || before.Word is not null,
            (_, SqlKind.Open) => token.HasSpace || before.Word is not null || last.Kind == SqlKind.Close,
            (SqlKind.Close, _) => token.HasSpace || token.Kind == SqlKind.Word,
            _ => token.HasSpace,
        };
    }
}
