using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Kitbelt.Tools.Json;

/// <summary>JSON that was read from a text, together with what strict JSON wouldn't allow in it.</summary>
/// <param name="Document">
/// An array with the JSON as its only entry, so comments around it have a place. JSON Lines, as logs and
/// data exports use it, has one entry for each value.
/// </param>
internal sealed record JsonSource(JsonItem Document, bool HasComments, bool HasExtraComma)
{
    public const int MaxDepth = 1000;

    public bool IsLines => Document.Entries.Count > 1;

    /// <summary>The JSON itself. For JSON Lines, a list of all the values.</summary>
    public JsonItem Root => IsLines ? Document : Document.Entries[0].Value;

    /// <summary>Reads JSON, or JSON Lines: several objects or lists, each one starting on a line of its own.</summary>
    /// <exception cref="JsonMistake">The text is neither.</exception>
    public static JsonSource ReadLines(string text)
    {
        try
        {
            return Read(text);
        }
        catch (JsonMistake mistake)
        {
            try
            {
                return Read(text, Options with { AllowMultipleValues = true });
            }
            catch (JsonMistake later) when (later.Position <= mistake.Position)
            {
                throw mistake;
            }
        }
    }

    /// <exception cref="JsonMistake">The text isn't JSON.</exception>
    public static JsonSource Read(string text) => Read(text, Options);

    private static JsonSource Read(string text, JsonReaderOptions options)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, options);

        // The containers that are open, and where each one starts.
        var open = new Stack<(JsonItem Item, int Start)>();
        open.Push((new JsonItem(JsonKind.Array), 0));

        var comments = new List<string>();
        var (writtenName, name) = ((string?)null, (string?)null);
        JsonEntry? last = null;
        var end = 0;
        var (hasComments, hasExtraComma) = (false, false);

        try
        {
            while (reader.Read())
            {
                var start = (int)reader.TokenStartIndex;

                switch (reader.TokenType)
                {
                    case JsonTokenType.Comment:
                        var comment = Encoding.UTF8.GetString(bytes.AsSpan(start, (int)reader.BytesConsumed - start));
                        var behind = last is not null && !bytes.AsSpan(end, start - end).Contains((byte)'\n');
                        (behind ? last!.After : comments).Add(comment.TrimEnd());
                        hasComments = true;
                        continue;

                    case JsonTokenType.PropertyName:
                        writtenName = Encoding.UTF8.GetString(reader.ValueSpan);
                        name = Unescape(reader, writtenName);
                        last = null;
                        break;

                    case JsonTokenType.EndObject or JsonTokenType.EndArray:
                        var (closed, _) = open.Pop();
                        closed.EndComments.AddRange(comments);
                        comments.Clear();
                        hasExtraComma |= closed.Entries.Count > 0
                            && !hasComments
                            && bytes.AsSpan(end, start - end).Contains((byte)',');
                        last = open.Peek().Item.Entries[^1];
                        break;

                    default:
                        var item = ToItem(reader);
                        var isNext = open.Count == 1 && open.Peek().Item.Entries.Count > 0;

                        if (isNext && !(item.IsContainer
                            && open.Peek().Item.Entries[0].Value.IsContainer
                            && bytes.AsSpan(end, start - end).Contains((byte)'\n')))
                        {
                            // Reported by the reader that allows only one value.
                            throw new JsonMistake("", 0);
                        }

                        last = new JsonEntry(writtenName, name, item) { Before = [.. comments] };
                        open.Peek().Item.Entries.Add(last);
                        comments.Clear();
                        (writtenName, name) = (null, null);

                        if (item.IsContainer)
                        {
                            open.Push((item, start));
                            last = null;
                        }

                        break;
                }

                end = (int)reader.BytesConsumed;
            }
        }
        catch (JsonException problem)
        {
            throw JsonMistake.From(text, bytes, problem, end, open);
        }

        var document = open.Pop().Item;

        if (document.Entries.Count == 0)
        {
            throw new JsonMistake("There is only a comment here, and no JSON.", text.Length);
        }

        document.EndComments.AddRange(comments);

        return new JsonSource(document, hasComments, hasExtraComma);
    }

    /// <summary>Whether the text is fine as far as it goes, but stops too early.</summary>
    public static bool IsCutOff(byte[] bytes)
    {
        var reader = new Utf8JsonReader(bytes, isFinalBlock: false, new JsonReaderState(Options));

        try
        {
            while (reader.Read())
            {
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static JsonReaderOptions Options { get; } = new()
    {
        CommentHandling = JsonCommentHandling.Allow,
        AllowTrailingCommas = true,
        MaxDepth = MaxDepth,
    };

    private static JsonItem ToItem(in Utf8JsonReader reader)
    {
        var kind = reader.TokenType switch
        {
            JsonTokenType.StartObject => JsonKind.Object,
            JsonTokenType.StartArray => JsonKind.Array,
            JsonTokenType.String => JsonKind.Text,
            JsonTokenType.Number => JsonKind.Number,
            JsonTokenType.True => JsonKind.True,
            JsonTokenType.False => JsonKind.False,
            _ => JsonKind.Null,
        };

        if (kind is not (JsonKind.Text or JsonKind.Number))
        {
            return new JsonItem(kind);
        }

        var written = Encoding.UTF8.GetString(reader.ValueSpan);

        return new JsonItem(kind, written) { Text = Unescape(reader, written) };
    }

    private static string Unescape(in Utf8JsonReader reader, string written)
    {
        if (!reader.ValueIsEscaped)
        {
            return written;
        }

        try
        {
            return reader.GetString()!;
        }
        catch (InvalidOperationException)
        {
            return UnescapeAllButHalves(written);
        }
    }

    /// <summary>
    /// JSON allows half an emoji, such as \ud83d alone, but it stands for no character. So it stays as it is
    /// written, and everything around it is read as usual.
    /// </summary>
    private static string UnescapeAllButHalves(string written)
    {
        var text = new StringBuilder(written.Length);

        for (var at = 0; at < written.Length; at++)
        {
            if (written[at] != '\\')
            {
                text.Append(written[at]);
                continue;
            }

            at++;

            if (written[at] != 'u')
            {
                text.Append(written[at] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'b' => '\b',
                    'f' => '\f',
                    var other => other,
                });
                continue;
            }

            var letter = LetterAt(at + 1);
            at += 4;

            if (!char.IsSurrogate(letter))
            {
                text.Append(letter);
            }
            else if (char.IsHighSurrogate(letter)
                && written.AsSpan(at + 1).StartsWith("\\u")
                && LetterAt(at + 3) is var second
                && char.IsLowSurrogate(second))
            {
                text.Append(letter).Append(second);
                at += 6;
            }
            else
            {
                text.Append(written, at - 5, 6);
            }
        }

        return text.ToString();

        char LetterAt(int start) =>
            (char)ushort.Parse(written.AsSpan(start, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }
}
