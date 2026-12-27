using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Markdown;

/// <summary>Reads what is inside of a paragraph, by the rules of CommonMark and those of GitHub on top.</summary>
/// <param name="addresses">What [name] stands for, by its key.</param>
internal sealed partial class InlineReader(IReadOnlyDictionary<string, (string Address, string? Title)> addresses)
{
    private const string Punctuation = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

    // Images in images in images.
    private const int Deepest = 20;

    // Italic in bold in italic. Each layer takes room on the stack of whoever shows it.
    private const int MostLayers = 50;

    public RichParts<RichInline> Read(string text) => [.. Read(text, 0, isInLink: false)];

    /// <summary>Two names are the same when only their case and spaces differ.</summary>
    public static string KeyOf(string name) => Spaces().Replace(name.Trim(), " ").ToUpperInvariant();

    /// <summary>Takes the \ away in front of punctuation, and writes &amp;amp; as what it means.</summary>
    public static string Plain(string text)
    {
        var plain = new StringBuilder();

        for (var at = 0; at < text.Length; at++)
        {
            if (text[at] == '\\' && at + 1 < text.Length && Punctuation.Contains(text[at + 1]))
            {
                plain.Append(text[++at]);
            }
            else if (text[at] == '&' && Entity().Match(text, at) is { Success: true } entity)
            {
                plain.Append(WebUtility.HtmlDecode(entity.Value));
                at += entity.Length - 1;
            }
            else
            {
                plain.Append(text[at]);
            }
        }

        return plain.ToString();
    }

    private List<RichInline> Read(string text, int depth, bool isInLink)
    {
        var parts = new List<Part>();
        var words = new StringBuilder();
        // Where no code ends any more, so that a line of many ` isn't searched again for each of them.
        var noCodeEnd = new HashSet<int>();
        var links = FindLinks(text);
        var at = 0;

        while (at < text.Length)
        {
            var letter = text[at];

            if (letter == '\\' && at + 1 < text.Length && (Punctuation.Contains(text[at + 1]) || text[at + 1] == '\n'))
            {
                if (text[at + 1] == '\n')
                {
                    Add(new RichBreak(IsHard: true));
                }
                else
                {
                    words.Append(text[at + 1]);
                }

                at += 2;
            }
            else if (letter == '\n')
            {
                var isHard = words.Length >= 2 && words[^1] == ' ' && words[^2] == ' ';
                TrimEnd();
                Add(new RichBreak(isHard));
                at++;
            }
            else if (letter == '`')
            {
                at = ReadCode(at);
            }
            else if (letter == '&' && Entity().Match(text, at) is { Success: true } entity)
            {
                words.Append(WebUtility.HtmlDecode(entity.Value));
                at += entity.Length;
            }
            else if (letter == '<' && ReadAngle(at) is { } angle)
            {
                Add(angle.Part);
                at += angle.Length;
            }
            else if (letter is '[' or '!' && ReadLink(at) is { } link)
            {
                Add(link.Part);
                at = link.End;
            }
            else if (letter is '*' or '_' or '~')
            {
                at = ReadMarks(at);
            }
            else if (letter is 'h' or 'w' && !isInLink && IsStart(at) && BareAddress().Match(text, at) is { Success: true } bare)
            {
                var address = WithoutEnd(bare.Value);
                Add(new RichLink(address.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? $"http://{address}" : address, null, [new RichWords(address)]));
                at += address.Length;
            }
            else
            {
                words.Append(letter);
                at++;
            }
        }

        Flush();
        return Styled(parts);

        void Flush()
        {
            if (words.Length > 0)
            {
                parts.Add(new(new RichWords(words.ToString())));
                words.Clear();
            }
        }

        void TrimEnd()
        {
            while (words.Length > 0 && words[^1] == ' ')
            {
                words.Length--;
            }
        }

        void Add(RichInline part)
        {
            Flush();
            parts.Add(new(part));
        }

        bool IsStart(int place) => place == 0 || char.IsWhiteSpace(text[place - 1]) || text[place - 1] is '*' or '_' or '~' or '(';

        int ReadCode(int start)
        {
            var length = RunAt(text, start);
            var end = noCodeEnd.Contains(length) ? -1 : EndOfCode(text, start + length, length);

            if (end < 0)
            {
                noCodeEnd.Add(length);
                words.Append('`', length);
                return start + length;
            }

            var code = text[(start + length)..end].Replace('\n', ' ');

            // One space on both sides makes room for a ` at the edge.
            if (code.Length > 2 && code[0] == ' ' && code[^1] == ' ' && code.Trim().Length > 0)
            {
                code = code[1..^1];
            }

            Add(new RichInlineCode(code));
            return end + length;
        }

        (RichInline Part, int Length)? ReadAngle(int start)
        {
            if (Address().Match(text, start) is { Success: true } address)
            {
                var target = address.Groups["address"].Value;
                return (new RichLink(address.Groups["mail"].Success ? $"mailto:{target}" : target, null, [new RichWords(target)]), address.Length);
            }

            return Tag().Match(text, start) is { Success: true } tag ? (new RichTag(tag.Value), tag.Length) : null;
        }

        (RichInline Part, int End)? ReadLink(int start)
        {
            var isImage = text[start] == '!';

            if (depth >= Deepest || !links.TryGetValue(isImage ? start + 1 : start, out var link))
            {
                return null;
            }

            var content = Read(text[(link.Open + 1)..link.Close], depth + 1, isInLink: true);

            return (isImage ? new RichImage(link.Address, link.Title, WordsOf(content)) : new RichLink(link.Address, link.Title, [.. content]), link.End);
        }

        int ReadMarks(int start)
        {
            var mark = text[start];
            var end = start;

            while (end < text.Length && text[end] == mark)
            {
                end++;
            }

            var before = start == 0 ? ' ' : text[start - 1];
            var after = end == text.Length ? ' ' : text[end];
            var canStart = !char.IsWhiteSpace(after) && (!IsMark(after) || char.IsWhiteSpace(before) || IsMark(before));
            var canEnd = !char.IsWhiteSpace(before) && (!IsMark(before) || char.IsWhiteSpace(after) || IsMark(after));

            // An _ inside of a word is a part of it, such as in snake_case.
            var (opens, closes) = mark == '_'
                ? (canStart && (!canEnd || IsMark(before)), canEnd && (!canStart || IsMark(after)))
                : (canStart, canEnd);

            Flush();
            parts.Add(new(new RichWords(text[start..end])) { Mark = mark == '~' && end - start > 2 ? '\0' : mark, Count = end - start, All = end - start, Opens = opens, Closes = closes });
            return end;
        }
    }

    private static bool IsMark(char letter) => char.IsPunctuation(letter) || char.IsSymbol(letter);

    /// <summary>Turns pairs of * and _ into italic and bold, from the inside out.</summary>
    private static List<RichInline> Styled(List<Part> parts)
    {
        // For each kind of end, where nothing before can be its start. Without it, many ends take forever.
        var bottoms = new Dictionary<(char, bool, int), Part?>();
        var list = new LinkedList<Part>(parts);

        for (var end = list.First; end is not null;)
        {
            var closing = end.Value;

            if (closing.Mark == '\0' || !closing.Closes)
            {
                end = end.Next;
                continue;
            }

            var kind = (closing.Mark, closing.Opens, closing.Mark == '~' ? closing.Count : closing.All % 3);
            var bottom = bottoms.GetValueOrDefault(kind);
            var start = end.Previous;

            while (start is not null && start.Value != bottom && !Fit(start.Value, closing))
            {
                start = start.Previous;
            }

            if (start is null || start.Value == bottom)
            {
                bottoms[kind] = end.Previous?.Value;

                if (!closing.Opens)
                {
                    closing.Mark = '\0';
                }

                end = end.Next;
                continue;
            }

            var opening = start.Value;
            var count = closing.Mark == '~' ? closing.Count : opening.Count >= 2 && closing.Count >= 2 ? 2 : 1;
            var inside = new List<RichInline>();
            var layers = 0;

            for (var part = start.Next; part != end; part = part.Next)
            {
                layers = Math.Max(layers, part!.Value.Layers + 1);
            }

            if (layers > MostLayers)
            {
                closing.Mark = '\0';
                continue;
            }

            for (var part = start.Next; part != end;)
            {
                var next = part!.Next;
                AddTo(inside, part.Value);
                list.Remove(part);
                part = next;
            }

            var style = closing.Mark == '~' ? RichStyle.Struck : count == 2 ? RichStyle.Bold : RichStyle.Italic;
            list.AddAfter(start, new Part(new RichStyled(style, [.. inside])) { Layers = layers });
            opening.Count -= count;
            closing.Count -= count;

            if (opening.Count == 0)
            {
                list.Remove(start);
            }

            if (closing.Count == 0)
            {
                var next = end.Next;
                list.Remove(end);
                end = next;
            }
        }

        var all = new List<RichInline>();

        foreach (var part in list)
        {
            AddTo(all, part);
        }

        return all;

        static bool Fit(Part opening, Part closing) =>
            opening.Mark == closing.Mark && opening.Mark != '\0' && opening.Opens && opening.Count > 0
            && (closing.Mark == '~'
                ? opening.Count == closing.Count
                : !((opening.Closes || closing.Opens) && (opening.All + closing.All) % 3 == 0 && (opening.All % 3 != 0 || closing.All % 3 != 0)));
    }

    /// <summary>What is left of the marks is text again.</summary>
    private static void AddTo(List<RichInline> all, Part part)
    {
        var content = part.All > 0 ? new RichWords(((RichWords)part.Content).Text[..part.Count]) : part.Content;

        if (content is RichWords words)
        {
            if (words.Text.Length == 0)
            {
                return;
            }

            if (all.Count > 0 && all[^1] is RichWords last)
            {
                all[^1] = new RichWords(last.Text + words.Text);
                return;
            }
        }

        all.Add(content);
    }

    /// <summary>Only the words, such as for an image.</summary>
    public static string WordsOf(IEnumerable<RichInline> parts) => string.Concat(parts.Select(part => part switch
    {
        RichWords words => words.Text,
        RichInlineCode code => code.Text,
        RichBreak => " ",
        RichStyled styled => WordsOf(styled.Text),
        RichLink link => WordsOf(link.Text),
        RichImage image => image.Words,
        _ => "",
    }));

    private static int RunAt(string text, int start)
    {
        var end = start;

        while (end < text.Length && text[end] == text[start])
        {
            end++;
        }

        return end - start;
    }

    private static int EndOfCode(string text, int from, int length)
    {
        for (var at = text.IndexOf('`', from); at >= 0; at = at < text.Length ? text.IndexOf('`', at) : -1)
        {
            var run = RunAt(text, at);

            if (run == length)
            {
                return at;
            }

            at += run;
        }

        return -1;
    }

    /// <summary>
    /// Every link and image, by the place of its [. The inner ones come first, because a link can't hold another
    /// one, and then the inner one counts.
    /// </summary>
    private Dictionary<int, Target> FindLinks(string text)
    {
        var links = new Dictionary<int, Target>();
        var pairs = Pairs(text);
        var nextLink = int.MaxValue;

        foreach (var open in pairs.Keys.OrderDescending())
        {
            var close = pairs[open];
            var isImage = open > 0 && text[open - 1] == '!' && (open < 2 || text[open - 2] != '\\');

            if ((!isImage && nextLink < close) || TargetOf(open, close) is not { } target)
            {
                continue;
            }

            links[open] = target;
            nextLink = isImage ? nextLink : open;
        }

        return links;

        Target? TargetOf(int open, int close)
        {
            if (Inline().Match(text, close + 1) is { Success: true } direct)
            {
                return new(open, close, close + 1 + direct.Length, Unwrap(direct.Groups["address"].Value), TitleOf(direct.Groups["title"]));
            }

            if (addresses.Count == 0)
            {
                return null;
            }

            var (name, end) = (text[(open + 1)..close], close + 1);

            if (pairs.TryGetValue(close + 1, out var second))
            {
                name = second > close + 2 ? text[(close + 2)..second] : name;
                end = second + 1;
            }

            return addresses.TryGetValue(KeyOf(name), out var known) ? new(open, close, end, known.Address, known.Title) : null;
        }
    }

    /// <summary>Which ] belongs to which [. Those in code and in tags are only letters.</summary>
    private static Dictionary<int, int> Pairs(string text)
    {
        var pairs = new Dictionary<int, int>();
        var open = new Stack<int>();
        var noCodeEnd = new HashSet<int>();

        for (var at = 0; at < text.Length; at++)
        {
            switch (text[at])
            {
                case '\\':
                    at++;
                    break;
                case '`':
                    var length = RunAt(text, at);
                    var end = noCodeEnd.Contains(length) ? -1 : EndOfCode(text, at + length, length);

                    if (end < 0)
                    {
                        noCodeEnd.Add(length);
                    }

                    at = (end < 0 ? at : end) + length - 1;
                    break;
                case '<' when Address().Match(text, at) is { Success: true } address:
                    at += address.Length - 1;
                    break;
                case '<' when Tag().Match(text, at) is { Success: true } tag:
                    at += tag.Length - 1;
                    break;
                case '[':
                    open.Push(at);
                    break;
                case ']' when open.TryPop(out var start):
                    pairs[start] = at;
                    break;
            }
        }

        return pairs;
    }

    public static string Unwrap(string address) =>
        Plain(address.StartsWith('<') && address.EndsWith('>') ? address[1..^1] : address);

    public static string? TitleOf(Group title) => title.Success ? Plain(title.Value[1..^1]) : null;

    /// <summary>A dot at the end belongs to the sentence, and so does a ) without its (.</summary>
    private static string WithoutEnd(string address)
    {
        while (address.Length > 0
            && (address[^1] is '.' or ',' or ':' or ';' or '!' or '?' or '\'' or '"' or '*' or '_' or '~'
                || (address[^1] == ')' && address.Count(letter => letter == ')') > address.Count(letter => letter == '('))))
        {
            address = address[..^1];
        }

        return address;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\G&(#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|[A-Za-z][A-Za-z0-9]{1,31});")]
    private static partial Regex Entity();

    [GeneratedRegex(@"\G<((?<address>[A-Za-z][A-Za-z0-9+.\-]{1,31}:[^\s<>]*)|(?<address>(?<mail>[A-Za-z0-9.!#$%&'*+/=?^_`{|}~\-]+@[A-Za-z0-9\-]+(\.[A-Za-z0-9\-]+)*)))>")]
    private static partial Regex Address();

    [GeneratedRegex("""\G<([A-Za-z][A-Za-z0-9\-]*(\s+[A-Za-z_:][A-Za-z0-9_.:\-]*(\s*=\s*([^\s"'=<>`]+|'[^']*'|"[^"]*"))?)*\s*/?|/[A-Za-z][A-Za-z0-9\-]*\s*|!--(?s:.{0,5000}?)--)>""")]
    private static partial Regex Tag();

    // Up to two pairs of ( ) can be inside of the address, as in links to Wikipedia.
    [GeneratedRegex("""\G\(\s*(?<address><[^<>\n]*>|(?!<)(\\.|[^\s()\\]|\((\\.|[^\s()\\]|\([^\s()]*\))*\))*)(\s+(?<title>"(\\.|[^"\\])*"|'(\\.|[^'\\])*'|\((\\.|[^()\\])*\)))?\s*\)""")]
    private static partial Regex Inline();

    [GeneratedRegex(@"\G(https?://|www\.)[^\s<]+", RegexOptions.IgnoreCase)]
    private static partial Regex BareAddress();

    /// <param name="End">Behind the address.</param>
    private sealed record Target(int Open, int Close, int End, string Address, string? Title);

    /// <summary>A piece of a line, or a run of marks that may become italic or bold.</summary>
    private sealed class Part(RichInline content)
    {
        public RichInline Content { get; } = content;

        public char Mark { get; set; }

        /// <summary>How many marks are left.</summary>
        public int Count { get; set; }

        /// <summary>How many there were.</summary>
        public int All { get; init; }

        /// <summary>How deep it goes inside.</summary>
        public int Layers { get; init; }

        public bool Opens { get; init; }

        public bool Closes { get; init; }
    }
}
