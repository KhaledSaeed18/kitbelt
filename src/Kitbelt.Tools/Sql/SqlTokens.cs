using System.Buffers;

namespace Kitbelt.Tools.Sql;

internal enum SqlKind
{
    Word,
    Text,
    Operator,
    Comma,
    Dot,
    Semicolon,
    Open,
    Close,

    /// <summary>Goes on to the end of its line, so nothing can stand behind it.</summary>
    LineComment,
    Comment,
}

/// <param name="HasSpace">Whether there was a space or a line break in front.</param>
/// <param name="HasBreak">Whether there was a line break in front.</param>
internal sealed record SqlToken(SqlKind Kind, string Text, bool HasSpace, bool HasBreak, int Position);

/// <summary>What stops a query from being read.</summary>
internal sealed class SqlMistake(string message, int position) : Exception(message)
{
    public int Position { get; } = position;
}

/// <summary>Splits SQL into words, texts and signs, for all the common databases at once.</summary>
internal static class SqlTokens
{
    private static readonly SearchValues<char> Signs = SearchValues.Create("+-*/%<>=!~^&|#:@?");

    /// <exception cref="SqlMistake">A quote, a bracket or a comment is never closed.</exception>
    public static List<SqlToken> Of(string sql)
    {
        try
        {
            return Of(sql, hasEscapes: false);
        }
        catch (SqlMistake)
        {
            try
            {
                // MySQL and BigQuery also write 'it\'s'. In other databases 'C:\' is a whole text.
                return Of(sql, hasEscapes: true);
            }
            catch (SqlMistake)
            {
            }

            throw;
        }
    }

    private static List<SqlToken> Of(string sql, bool hasEscapes)
    {
        var tokens = new List<SqlToken>();
        var end = 0;

        for (var at = 0; at < sql.Length;)
        {
            if (char.IsWhiteSpace(sql[at]))
            {
                at++;
                continue;
            }

            var (kind, next) = Next(sql, at, hasEscapes);
            tokens.Add(new(kind, sql[at..next].TrimEnd('\r'), at > end, sql.AsSpan(end, at - end).Contains('\n'), at));
            at = end = next;
        }

        return tokens;
    }

    private static (SqlKind Kind, int End) Next(string sql, int at, bool hasEscapes)
    {
        var letter = sql[at];
        var next = at + 1 < sql.Length ? sql[at + 1] : '\0';

        // -- is a comment everywhere. MySQL also has #, which is a sign elsewhere, as in #>> or #temp.
        if ((letter == '-' && next == '-') || (letter == '#' && (next is ' ' or '\t' or '!' or '\0')))
        {
            var end = sql.IndexOf('\n', at);
            return (SqlKind.LineComment, end < 0 ? sql.Length : end);
        }

        if (letter == '/' && next == '*')
        {
            var end = sql.IndexOf("*/", at + 2, StringComparison.Ordinal);
            return end < 0 ? throw new SqlMistake("This comment is never closed with */.", at) : (SqlKind.Comment, end + 2);
        }

        switch (letter)
        {
            case ',': return (SqlKind.Comma, at + 1);
            case ';': return (SqlKind.Semicolon, at + 1);
            case '(': return (SqlKind.Open, at + 1);
            case ')': return (SqlKind.Close, at + 1);
            case '.' when !char.IsAsciiDigit(next): return (SqlKind.Dot, at + 1);
            case '\'' or '"' or '`': return (SqlKind.Text, Quoted(sql, at, hasEscapes));

            // A name in SQL Server, or a place in a list, as in tags[1]. Both stay as they are.
            case '[':
                var (depth, close) = (1, at + 1);

                for (; close < sql.Length && depth > 0; close++)
                {
                    depth += sql[close] switch { '[' => 1, ']' => -1, _ => 0 };
                }

                return depth > 0 ? throw new SqlMistake("This [ is never closed.", at) : (SqlKind.Text, close);

            // A template such as {{ ref('orders') }}.
            case '{':
                var curly = next is '{' or '%' ? sql.IndexOf(next == '{' ? "}}" : "%}", at, StringComparison.Ordinal) + 1 : sql.IndexOf('}', at);
                return curly <= 0 ? throw new SqlMistake("This { is never closed.", at) : (SqlKind.Text, curly + 1);

            // A whole function in PostgreSQL stands between two $$ or $name$.
            case '$' when !char.IsAsciiDigit(next):
                var tag = sql.IndexOf('$', at + 1);

                if (tag > 0 && sql.AsSpan(at + 1, tag - at - 1).ToArray().All(IsPart))
                {
                    var name = sql[at..(tag + 1)];
                    var last = sql.IndexOf(name, tag + 1, StringComparison.Ordinal);
                    return last < 0 ? throw new SqlMistake($"This {name} is never closed with another one.", at) : (SqlKind.Text, last + name.Length);
                }

                break;
        }

        // N'text', E'text\n' and the like.
        if (char.IsAsciiLetter(letter) && next == '\'')
        {
            return (SqlKind.Text, Quoted(sql, at + 1, hasEscapes || letter is 'e' or 'E'));
        }

        // The name of a value that is put in later: :id, @id, @@id and $1. In a::text and data @> x they are signs.
        var isValue = letter is ':' or '@' or '$' or '#' && (IsPart(next) || (letter == next && at + 2 < sql.Length && IsPart(sql[at + 2]) && letter != ':'));

        if (IsPart(letter) || letter == '.' || isValue)
        {
            var end = at + 1;

            while (end < sql.Length && (IsPart(sql[end])
                || (sql[end] == letter && isValue && end == at + 1)
                || (sql[end] == '.' && (char.IsAsciiDigit(letter) || letter == '.') && end + 1 < sql.Length && char.IsAsciiDigit(sql[end + 1]))
                || (sql[end] is '+' or '-' && char.IsAsciiDigit(letter) && sql[end - 1] is 'e' or 'E' && end + 1 < sql.Length && char.IsAsciiDigit(sql[end + 1]))))
            {
                end++;
            }

            return (SqlKind.Word, end);
        }

        if (!Signs.Contains(letter))
        {
            return (SqlKind.Operator, at + 1);
        }

        // One sign, but -- and /* after it are a comment, and the minus of -1 is its own.
        var stop = at + 1;

        while (stop < sql.Length && Signs.Contains(sql[stop])
            && !sql.AsSpan(stop).StartsWith("--") && !sql.AsSpan(stop).StartsWith("/*")
            && !(sql[stop] is '-' or '+' or '@' or ':' or '?' && !(sql[stop] == ':' && letter == ':') && !(sql[stop] == '@' && letter is '@' or '<')))
        {
            stop++;
        }

        // The arrows of JSON.
        if (letter == '-' && next == '>')
        {
            stop = Math.Max(stop, at + 2);
        }

        return (SqlKind.Operator, stop);
    }

    private static int Quoted(string sql, int at, bool hasEscapes)
    {
        var quote = sql[at];

        for (var end = at + 1; end < sql.Length; end++)
        {
            if (sql[end] == '\\' && hasEscapes)
            {
                end++;
            }
            else if (sql[end] == quote)
            {
                // Two of them stand for one.
                if (end + 1 == sql.Length || sql[end + 1] != quote)
                {
                    return end + 1;
                }

                end++;
            }
        }

        throw new SqlMistake($"This {quote} is never closed.", at);
    }

    private static bool IsPart(char letter) => char.IsLetterOrDigit(letter) || letter is '_' or '$' || char.IsSurrogate(letter);
}
