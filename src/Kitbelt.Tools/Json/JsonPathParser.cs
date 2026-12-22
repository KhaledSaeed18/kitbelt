using System.Buffers;
using System.Globalization;
using System.Text;

namespace Kitbelt.Tools.Json;

/// <param name="offset">What to add to a position in the path, so it fits what the user typed.</param>
internal sealed class JsonPathParser(string path, int offset)
{
    private const long MaxInteger = (1L << 53) - 1;
    private const int MaxDepth = 100;

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");

    private int _at = 1;
    private int _depth;

    private char Current => _at < path.Length ? path[_at] : '\0';

    /// <param name="path">A path that starts with $.</param>
    public static JsonPath Parse(string path, int offset)
    {
        var parser = new JsonPathParser(path, offset);
        var steps = parser.ReadSteps();

        return parser._at == path.Length ? new JsonPath(steps) : throw parser.Mistake("This doesn't belong here.");
    }

    private List<JsonPathStep> ReadSteps()
    {
        var steps = new List<JsonPathStep>();

        while (true)
        {
            var before = _at;
            SkipSpace();

            if (Skip(".."))
            {
                steps.Add(new(true, Current == '[' ? ReadBrackets() : [ReadNameOrAll()]));
            }
            else if (Skip("."))
            {
                steps.Add(new(false, [ReadNameOrAll()]));
            }
            else if (Current == '[')
            {
                steps.Add(new(false, ReadBrackets()));
            }
            else
            {
                _at = before;
                return steps;
            }
        }
    }

    private JsonPathSelector ReadNameOrAll()
    {
        if (Skip("*"))
        {
            return new AllSelector();
        }

        var start = _at;

        while (Current is '_' or >= '\u0080'
            || char.IsAsciiLetter(Current)
            || (_at > start && char.IsAsciiDigit(Current)))
        {
            _at++;
        }

        return _at > start
            ? new NameSelector(path[start.._at])
            : throw Mistake("A name is missing here. Names with spaces or signs go in brackets, such as ['my name'].");
    }

    private List<JsonPathSelector> ReadBrackets()
    {
        var selectors = new List<JsonPathSelector>();
        Expect("[");

        do
        {
            SkipSpace();
            selectors.Add(ReadSelector());
            SkipSpace();
        }
        while (Skip(","));

        Expect("]");
        return selectors;
    }

    private JsonPathSelector ReadSelector()
    {
        if (Skip("*"))
        {
            return new AllSelector();
        }

        if (Skip("?"))
        {
            SkipSpace();
            return new FilterSelector(ReadOr());
        }

        if (Current is '"' or '\'')
        {
            return new NameSelector(ReadText());
        }

        var start = ReadInteger();

        if (!SkipAfterSpace(":"))
        {
            return start is { } index
                ? new IndexSelector(index)
                : throw Mistake("Brackets need a number, a name in quotes, * or a filter such as ?@.price < 10.");
        }

        SkipSpace();
        var end = ReadInteger();

        if (!SkipAfterSpace(":"))
        {
            return new SliceSelector(start, end, 1);
        }

        SkipSpace();
        return new SliceSelector(start, end, ReadInteger() ?? 1);
    }

    private long? ReadInteger()
    {
        var start = _at;
        Skip("-");
        var digits = _at;

        while (char.IsAsciiDigit(Current))
        {
            _at++;
        }

        if (_at == start)
        {
            return null;
        }

        var text = path[start.._at];
        var isWritten = _at > digits && (path[digits] != '0' || text == "0");

        return isWritten
            && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            && number is >= -MaxInteger and <= MaxInteger
            ? number
            : throw Mistake("This number can't be used here.", start);
    }

    private string ReadText()
    {
        var start = _at;
        var quote = path[_at++];
        var text = new StringBuilder();

        while (Current != quote)
        {
            if (_at >= path.Length)
            {
                throw Mistake($"This text is never closed with a {quote}.", start);
            }

            if (Current < ' ')
            {
                throw Mistake("Tabs and line breaks inside a text have to be escaped, such as \\t.");
            }

            if (Skip("\\"))
            {
                text.Append(ReadEscape(quote));
            }
            else
            {
                text.Append(path[_at++]);
            }
        }

        _at++;
        return text.ToString();
    }

    private string ReadEscape(char quote)
    {
        var escape = Current;
        _at++;

        switch (escape)
        {
            case 'b': return "\b";
            case 'f': return "\f";
            case 'n': return "\n";
            case 'r': return "\r";
            case 't': return "\t";
            case '/' or '\\': return escape.ToString();
            case 'u':
                var first = ReadCode();
                if (!char.IsSurrogate(first))
                {
                    return first.ToString();
                }

                // An emoji is written as two codes that only count together.
                return char.IsHighSurrogate(first)
                    && Skip("\\u")
                    && ReadCode() is var second
                    && char.IsLowSurrogate(second)
                    ? $"{first}{second}"
                    : throw Mistake("This is only half of a character.");
            default:
                return escape == quote ? escape.ToString() : throw Mistake("This escape isn't known.", _at - 1);
        }
    }

    private char ReadCode()
    {
        if (_at + 4 > path.Length || path.AsSpan(_at, 4).ContainsAnyExcept(HexDigits))
        {
            throw Mistake("\\u needs four digits, such as \\u00e9.");
        }

        var code = path.AsSpan(_at, 4);
        _at += 4;
        return (char)ushort.Parse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }

    private JsonPathTest ReadOr()
    {
        GoDeeper();
        var tests = ReadJoined("||", ReadAnd);
        _depth--;

        return (current, search) => tests.Any(test => test(current, search));
    }

    private JsonPathTest ReadAnd()
    {
        var tests = ReadJoined("&&", ReadTest);
        return (current, search) => tests.All(test => test(current, search));
    }

    private List<JsonPathTest> ReadJoined(string sign, Func<JsonPathTest> read)
    {
        List<JsonPathTest> tests = [read()];

        while (SkipAfterSpace(sign))
        {
            SkipSpace();
            tests.Add(read());
        }

        return tests;
    }

    private JsonPathTest ReadTest()
    {
        if (Skip("!"))
        {
            SkipSpace();
            var test = Current == '(' ? ReadGroup() : AsTest(ReadOperand());
            return (current, search) => !test(current, search);
        }

        if (Current == '(')
        {
            return ReadGroup();
        }

        var left = ReadOperand();

        if (ReadComparison() is not { } comparison)
        {
            return AsTest(left);
        }

        SkipSpace();
        var (leftValue, rightValue) = (AsValue(left), AsValue(ReadOperand()));

        return (current, search) =>
            JsonPathFilter.Compare(leftValue(current, search), comparison, rightValue(current, search));
    }

    private JsonPathTest ReadGroup()
    {
        Expect("(");
        SkipSpace();
        var test = ReadOr();
        SkipSpace();
        Expect(")");
        return test;
    }

    private string? ReadComparison()
    {
        string[] comparisons = ["==", "!=", "<=", ">=", "<", ">"];
        return comparisons.FirstOrDefault(SkipAfterSpace);
    }

    /// <summary>One side of a comparison, or something to test by itself.</summary>
    private Operand ReadOperand()
    {
        var start = _at;

        if (Current is '@' or '$')
        {
            var isCurrent = path[_at++] == '@';
            var inner = new JsonPath(ReadSteps());
            return new Operand(start)
            {
                IsSingular = inner.IsSingular,
                Find = (current, search) => inner.Select(isCurrent ? current : search.Root, search),
            };
        }

        if (Current is '"' or '\'')
        {
            return Fixed(start, new JsonItem(JsonKind.Text, ReadText()));
        }

        if (Current == '-' || char.IsAsciiDigit(Current))
        {
            return Fixed(start, ReadNumber());
        }

        while (char.IsAsciiLetterLower(Current) || (_at > start && (Current == '_' || char.IsAsciiDigit(Current))))
        {
            _at++;
        }

        return path[start.._at] switch
        {
            "true" => Fixed(start, new JsonItem(JsonKind.True)),
            "false" => Fixed(start, new JsonItem(JsonKind.False)),
            "null" => Fixed(start, new JsonItem(JsonKind.Null)),
            { Length: > 0 } name when Current == '(' => ReadFunction(name, start),
            _ => throw Mistake("A filter compares things such as @.price, 10 or 'text' here.", start),
        };
    }

    private static Operand Fixed(int start, JsonItem item) => new(start) { Value = (_, _) => item };

    private JsonItem ReadNumber()
    {
        var start = _at;
        Skip("-");
        var whole = _at;
        SkipDigits();

        if (path[whole] == '0' && _at > whole + 1)
        {
            throw Mistake("A number can't start with 0.", start);
        }

        if (Skip("."))
        {
            SkipDigits();
        }

        if (Skip("e") || Skip("E"))
        {
            _ = Skip("+") || Skip("-");
            SkipDigits();
        }

        return new JsonItem(JsonKind.Number, path[start.._at]);
    }

    private void SkipDigits()
    {
        if (!char.IsAsciiDigit(Current))
        {
            throw Mistake("A digit is missing here.");
        }

        while (char.IsAsciiDigit(Current))
        {
            _at++;
        }
    }

    private Operand ReadFunction(string name, int start)
    {
        var count = name switch
        {
            "length" or "count" or "value" => 1,
            "match" or "search" => 2,
            _ => throw Mistake(
                $"There is no function {name}. There are length, count, value, match and search.", start),
        };
        GoDeeper();
        var arguments = ReadArguments();
        _depth--;

        if (arguments.Count != count)
        {
            throw Mistake($"{name} needs {(count == 1 ? "one value" : "two values")} in its brackets.", start);
        }

        if (name is "count" or "value")
        {
            var find = arguments[0].Find
                ?? throw Mistake($"{name} needs a path, such as @.items[*].", arguments[0].Start);

            return new Operand(start)
            {
                Value = name == "count"
                    ? (current, search) => JsonPathFilter.Number(find(current, search).Count)
                    : (current, search) => find(current, search) is [var only] ? only : null,
            };
        }

        var first = AsValue(arguments[0]);

        if (name == "length")
        {
            return new Operand(start) { Value = (current, search) => JsonPathFilter.Length(first(current, search)) };
        }

        var pattern = AsValue(arguments[1]);

        return new Operand(start)
        {
            Test = (current, search) =>
                JsonPathFilter.Matches(first(current, search), pattern(current, search), search, whole: name == "match"),
        };
    }

    /// <summary>Thousands of levels would fill the stack, and that ends the whole program.</summary>
    private void GoDeeper()
    {
        if (++_depth > MaxDepth)
        {
            throw Mistake("This filter has too many levels.");
        }
    }

    private List<Operand> ReadArguments()
    {
        var arguments = new List<Operand>();
        Expect("(");

        do
        {
            SkipSpace();
            arguments.Add(ReadOperand());
            SkipSpace();
        }
        while (Skip(","));

        Expect(")");
        return arguments;
    }

    private JsonPathTest AsTest(Operand operand) => operand switch
    {
        { Test: { } test } => test,
        { Find: { } find } => (current, search) => find(current, search).Count > 0,
        _ => throw Mistake("This has to be compared with something, such as == 10.", operand.Start),
    };

    private JsonPathValue AsValue(Operand operand) => operand switch
    {
        { Value: { } value } => value,
        { Find: { } find, IsSingular: true } => (current, search) => find(current, search).FirstOrDefault(),
        _ => throw Mistake("Only a path to a single value can be compared.", operand.Start),
    };

    private void SkipSpace()
    {
        while (Current is ' ' or '\t' or '\n' or '\r')
        {
            _at++;
        }
    }

    private bool Skip(string text)
    {
        if (!path.AsSpan(Math.Min(_at, path.Length)).StartsWith(text, StringComparison.Ordinal))
        {
            return false;
        }

        _at += text.Length;
        return true;
    }

    /// <summary>Stays in front of the space when the text doesn't follow.</summary>
    private bool SkipAfterSpace(string text)
    {
        var before = _at;
        SkipSpace();

        if (Skip(text))
        {
            return true;
        }

        _at = before;
        return false;
    }

    private void Expect(string text)
    {
        if (!Skip(text))
        {
            throw Mistake($"A {text} is missing here.");
        }
    }

    private JsonPathMistake Mistake(string message, int? at = null) =>
        new(message, Math.Max(0, (at ?? _at) + offset));

    /// <summary>A value, a test, or a path that can be used as either. One of them is set.</summary>
    private sealed record Operand(int Start)
    {
        public JsonPathValue? Value { get; init; }

        public JsonPathTest? Test { get; init; }

        public Func<JsonItem, JsonPathSearch, List<JsonItem>>? Find { get; init; }

        public bool IsSingular { get; init; }
    }
}
