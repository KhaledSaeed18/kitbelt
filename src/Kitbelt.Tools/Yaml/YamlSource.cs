using Kitbelt.Tools.Json;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using Comment = YamlDotNet.Core.Tokens.Comment;

namespace Kitbelt.Tools.Yaml;

/// <summary>YAML that was read from a text, as JSON values.</summary>
/// <param name="Documents">A YAML text can hold several, with --- between them.</param>
/// <param name="HasTags">Whether there are tags of some program, such as !Ref. JSON has nothing like them.</param>
internal sealed record YamlSource(IReadOnlyList<JsonItem> Documents, bool HasComments, bool HasTags)
{
    /// <exception cref="YamlMistake">The text isn't YAML, or JSON has nothing like it.</exception>
    public static YamlSource Read(string text)
    {
        var reader = new Reader(text);

        try
        {
            var documents = reader.ReadAll();

            return new YamlSource(documents, FindComments(text), reader.HasTags);
        }
        catch (YamlException problem)
        {
            throw YamlMistake.From(text, problem);
        }
        catch (Exception problem) when (problem is ArgumentException or InvalidOperationException or FormatException)
        {
            // The library doesn't expect every mistake, such as a tag that isn't a web address.
            throw new YamlMistake("Something here isn't YAML. Check the signs such as !, and the dots.", reader.Position);
        }
    }

    private static bool FindComments(string text)
    {
        if (!text.Contains('#'))
        {
            return false;
        }

        var scanner = new Scanner(new StringReader(text), skipComments: false);

        while (scanner.MoveNext())
        {
            if (scanner.Current is Comment)
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Reader(string text)
    {
        private const int MaxDepth = 500;

        // A few lines of YAML can stand for billions of values, when names for values are nested.
        private const long MaxRepeated = 1_000_000;

        private const string CoreTag = "tag:yaml.org,2002:";

        private readonly Parser _parser = new(new Scanner(new StringReader(text)));
        private readonly Dictionary<string, JsonItem> _named = [];
        private readonly Dictionary<JsonItem, (long Count, int Depth)> _sizes = [];
        private long _repeated;

        public bool HasTags { get; private set; }

        /// <summary>Where the last part that could be read starts.</summary>
        public int Position => (int)Math.Clamp(_parser.Current?.Start.Index ?? 0, 0, text.Length);

        public List<JsonItem> ReadAll()
        {
            var documents = new List<JsonItem>();

            while (_parser.MoveNext())
            {
                if (_parser.Current is DocumentStart)
                {
                    _named.Clear();
                    _parser.MoveNext();
                    documents.Add(ReadItem(0));
                }
            }

            return documents;
        }

        /// <summary>Reads the value that starts here, and stays on its last part.</summary>
        private JsonItem ReadItem(int depth)
        {
            var start = _parser.Current!;

            if (depth > MaxDepth)
            {
                throw Mistake("This is nested too deeply.", start);
            }

            if (start is AnchorAlias alias)
            {
                return Repeat(alias, depth);
            }

            var item = start switch
            {
                Scalar scalar => ReadScalar(scalar),
                SequenceStart => ReadSequence(depth),
                MappingStart => ReadMapping(depth),
                _ => throw Mistake("This can't be read.", start),
            };

            _sizes[item] = (
                1 + item.Entries.Sum(entry => _sizes[entry.Value].Count),
                1 + item.Entries.Select(entry => _sizes[entry.Value].Depth).DefaultIfEmpty().Max());

            if (start is NodeEvent { Anchor.IsEmpty: false } named)
            {
                _named[named.Anchor.Value] = item;
            }

            return item;
        }

        /// <summary>The value that was named above, for example *base for &amp;base.</summary>
        private JsonItem Repeat(AnchorAlias alias, int depth)
        {
            var name = alias.Value.Value;

            if (!_named.TryGetValue(name, out var item))
            {
                throw Mistake($"Nothing above is named &{name}, or it isn't finished yet.", alias);
            }

            var (count, itemDepth) = _sizes[item];
            _repeated += count;

            return _repeated > MaxRepeated || depth + itemDepth > MaxDepth
                ? throw Mistake("This repeats so much that the JSON would be far too large.", alias)
                : item;
        }

        private JsonItem ReadScalar(Scalar scalar)
        {
            NoteTag(scalar);

            // Quotes make it a text, and so does the tag !!str. The other tags only say what it is anyway.
            var isText = scalar.Tag.IsEmpty
                ? scalar.Style != ScalarStyle.Plain
                : scalar.Tag.Value is "!" or CoreTag + "str"
                    || (scalar.Style != ScalarStyle.Plain && !IsCore(scalar));

            return isText ? YamlScalar.Text(scalar.Value) : YamlScalar.Read(scalar.Value);
        }

        private JsonItem ReadSequence(int depth)
        {
            NoteTag((NodeEvent)_parser.Current!);
            var entries = new List<JsonEntry>();

            while (_parser.MoveNext() && _parser.Current is not SequenceEnd)
            {
                entries.Add(new JsonEntry(null, null, ReadItem(depth + 1)));
            }

            return new JsonItem(JsonKind.Array) { Entries = entries };
        }

        private JsonItem ReadMapping(int depth)
        {
            NoteTag((NodeEvent)_parser.Current!);
            var entries = new List<JsonEntry>();
            var names = new HashSet<string>();
            var merged = new List<(int At, JsonItem From)>();

            while (_parser.MoveNext() && _parser.Current is not MappingEnd)
            {
                var start = _parser.Current!;
                var name = ReadItem(depth + 1);

                if (name.IsContainer)
                {
                    throw Mistake("Names in JSON can only be a text, not a list or an object.", start);
                }

                _parser.MoveNext();

                if (start is Scalar { Value: "<<", Style: ScalarStyle.Plain })
                {
                    merged.Add((entries.Count, ReadMerged(depth)));
                    continue;
                }

                var text = start is Scalar scalar ? scalar.Value : name.Text;

                if (!names.Add(text))
                {
                    throw Mistake($"The name \"{text}\" is already there in the same object.", start);
                }

                entries.Add(new JsonEntry(YamlScalar.Escape(text), text, ReadItem(depth + 1)));
            }

            return new JsonItem(JsonKind.Object) { Entries = Merge(entries, names, merged) };
        }

        /// <summary>What &lt;&lt; takes over from other objects: one, or a list of them.</summary>
        private JsonItem ReadMerged(int depth)
        {
            var start = _parser.Current!;
            var from = ReadItem(depth + 1);
            var isRight = from.Kind == JsonKind.Object
                || (from.Kind == JsonKind.Array && from.Entries.All(entry => entry.Value.Kind == JsonKind.Object));

            return isRight ? from : throw Mistake("<< can only take over an object, or a list of objects.", start);
        }

        /// <summary>The names of the object itself count more, and then those that were taken over first.</summary>
        private static List<JsonEntry> Merge(
            List<JsonEntry> entries, HashSet<string> names, List<(int At, JsonItem From)> merged)
        {
            var added = 0;

            foreach (var (at, from) in merged)
            {
                var sources = from.Kind == JsonKind.Object ? [from] : from.Entries.Select(entry => entry.Value);
                JsonEntry[] missing =
                    [.. sources.SelectMany(source => source.Entries).Where(entry => names.Add(entry.Name!))];
                entries.InsertRange(at + added, missing);
                added += missing.Length;
            }

            return entries;
        }

        private void NoteTag(NodeEvent start) =>
            HasTags |= !start.Tag.IsEmpty && start.Tag.Value != "!" && !IsCore(start);

        private static bool IsCore(NodeEvent start) => start.Tag.Value.StartsWith(CoreTag, StringComparison.Ordinal);

        private static YamlMistake Mistake(string message, ParsingEvent at) => new(message, (int)at.Start.Index);
    }
}
