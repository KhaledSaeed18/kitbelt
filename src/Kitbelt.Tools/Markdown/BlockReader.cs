using System.Text.RegularExpressions;
using Kitbelt.Core;

namespace Kitbelt.Tools.Markdown;

/// <summary>Reads Markdown, by the rules of CommonMark and with the tables and tasks of GitHub.</summary>
internal sealed partial class BlockReader
{
    // Quotes in quotes in quotes. Below this, > is only a letter.
    private const int Deepest = 30;
    private const int TabWidth = 4;

    private readonly Dictionary<string, (string Address, string? Title)> _addresses = [];

    // The text of paragraphs waits until the whole page is read, because an address can come at its end.
    private readonly InlineReader _inlines;

    private BlockReader()
    {
        _inlines = new(_addresses);
    }

    public static IReadOnlyList<RichBlock> Read(string text)
    {
        var lines = text.ReplaceLineEndings("\n").Replace('\0', '\uFFFD').Split('\n');
        var reader = new BlockReader();
        var blocks = reader.Read(WithoutProperties(lines), 0);
        return [.. blocks.Select(block => block())];
    }

    /// <summary>Many files begin with settings between two lines of ---, and GitHub doesn't show them as text.</summary>
    private static List<string> WithoutProperties(string[] lines)
    {
        if (lines[0].TrimEnd() == "---")
        {
            var end = Array.FindIndex(lines, 1, line => line.TrimEnd() is "---" or "...");

            if (end > 1 && lines[1..end].All(line => line.Length == 0 || char.IsWhiteSpace(line[0]) || line[0] is '#' or '-' || line.Contains(':')))
            {
                return [.. lines[(end + 1)..]];
            }
        }

        return [.. lines];
    }

    private List<Func<RichBlock>> Read(List<string> lines, int depth)
    {
        var blocks = new List<Func<RichBlock>>();
        var paragraph = new List<string>();
        var at = 0;

        while (at < lines.Count)
        {
            var line = lines[at];
            var indent = IndentOf(line);

            if (string.IsNullOrWhiteSpace(line))
            {
                EndParagraph();
                at++;
            }
            else if (indent >= TabWidth && paragraph.Count == 0)
            {
                at = ReadIndentedCode(at);
            }
            else if (indent >= TabWidth)
            {
                paragraph.Add(line.TrimStart());
                at++;
            }
            else if (Fence().Match(line) is { Success: true } fence)
            {
                EndParagraph();
                at = ReadFence(at, fence, indent);
            }
            else if (Heading().Match(line) is { Success: true } heading)
            {
                EndParagraph();
                var (level, title) = (heading.Groups["level"].Length, heading.Groups["text"].Value.Trim());
                blocks.Add(() => new RichHeading(level, _inlines.Read(title)));
                at++;
            }
            else if (paragraph.Count > 0 && Underline().IsMatch(line) && WithoutAddresses(paragraph) is { Count: > 0 } titleLines)
            {
                var (level, title) = (line.Contains('=') ? 1 : 2, Join(titleLines));
                blocks.Add(() => new RichHeading(level, _inlines.Read(title)));
                paragraph.Clear();
                at++;
            }
            else if (Line().IsMatch(line))
            {
                EndParagraph();
                blocks.Add(() => new RichLine());
                at++;
            }
            else if (line[Start(line)] == '>' && depth < Deepest)
            {
                EndParagraph();
                at = ReadQuote(at);
            }
            else if (depth < Deepest && MarkerOf(line) is { } marker && (paragraph.Count == 0 || marker.CanBreakIn))
            {
                EndParagraph();
                at = ReadList(at, marker);
            }
            else if (HtmlEnd(line, paragraph.Count > 0) is { } isEnd)
            {
                EndParagraph();
                at = ReadHtml(at, isEnd);
            }
            else if (paragraph.Count > 0 && Sides(line) is { } sides && Cells(paragraph[^1]).Count == sides.Count)
            {
                var head = paragraph[^1];
                paragraph.RemoveAt(paragraph.Count - 1);
                EndParagraph();
                at = ReadTable(at + 1, head, sides);
            }
            else
            {
                paragraph.Add(line.TrimStart());
                at++;
            }
        }

        EndParagraph();
        return blocks;

        void EndParagraph()
        {
            if (paragraph.Count > 0 && WithoutAddresses(paragraph) is { Count: > 0 } rest)
            {
                var text = Join(rest);
                blocks.Add(() => new RichParagraph(_inlines.Read(text)));
            }

            paragraph.Clear();
        }

        int ReadIndentedCode(int start)
        {
            var end = start;
            var last = start;

            for (; end < lines.Count && (string.IsNullOrWhiteSpace(lines[end]) || IndentOf(lines[end]) >= TabWidth); end++)
            {
                last = string.IsNullOrWhiteSpace(lines[end]) ? last : end;
            }

            var code = string.Join('\n', lines[start..(last + 1)].Select(line => Without(line, TabWidth)));
            blocks.Add(() => new RichCode(code, ""));
            return last + 1;
        }

        int ReadFence(int start, Match fence, int inset)
        {
            var mark = fence.Groups["mark"].Value;
            var end = start + 1;

            while (end < lines.Count && !IsFenceEnd(lines[end]))
            {
                end++;
            }

            var code = string.Join('\n', lines[(start + 1)..end].Select(line => Without(line, Math.Min(inset, IndentOf(line)))));
            var language = InlineReader.Plain(fence.Groups["about"].Value.Trim()).Split(' ')[0];
            blocks.Add(() => new RichCode(code, language));
            return end + 1;

            bool IsFenceEnd(string line)
            {
                var written = line.Trim();
                return IndentOf(line) < TabWidth && written.Length >= mark.Length && written.All(letter => letter == mark[0]);
            }
        }

        int ReadQuote(int start)
        {
            var inside = new List<string>();
            var end = start;

            for (; end < lines.Count; end++)
            {
                var line = lines[end];

                if (IndentOf(line) < TabWidth && line.Length > 0 && line.TrimStart().StartsWith('>'))
                {
                    var rest = line.TrimStart()[1..];
                    inside.Add(rest.StartsWith(' ') ? rest[1..] : rest.StartsWith('\t') ? "  " + rest[1..] : rest);
                }
                else if (!IsLazy(line, inside))
                {
                    break;
                }
                else
                {
                    inside.Add(line);
                }
            }

            var content = Read(inside, depth + 1);
            blocks.Add(() => new RichQuote([.. content.Select(block => block())]));
            return end;
        }

        int ReadList(int start, Marker first)
        {
            var items = new List<(bool? IsDone, List<Func<RichBlock>> Blocks)>();
            var isTight = true;
            var next = start;

            while (next < lines.Count && MarkerOf(lines[next]) is { } marker && marker.Kind == first.Kind && !Line().IsMatch(lines[next]))
            {
                var inside = new List<string> { Without(lines[next], marker.Width) };
                var end = next + 1;

                // An item that begins with an empty line ends with a second one.
                var isEmpty = string.IsNullOrWhiteSpace(inside[0]);

                for (; end < lines.Count; end++)
                {
                    var line = lines[end];

                    if (string.IsNullOrWhiteSpace(line))
                    {
                        if (isEmpty && end == next + 1)
                        {
                            break;
                        }

                        inside.Add("");
                    }
                    else if (IndentOf(line) >= marker.Width)
                    {
                        inside.Add(Without(line, marker.Width));
                    }
                    else if (IsLazy(line, inside))
                    {
                        inside.Add(line.TrimStart());
                    }
                    else
                    {
                        break;
                    }
                }

                var empty = inside.Count;

                while (inside.Count > 1 && inside[^1].Length == 0)
                {
                    inside.RemoveAt(inside.Count - 1);
                }

                empty -= inside.Count;
                bool? isDone = null;

                if (Task().Match(inside[0]) is { Success: true } task)
                {
                    isDone = task.Groups["mark"].Value != " ";
                    inside[0] = inside[0][task.Length..];
                }

                items.Add((isDone, Read(inside, depth + 1)));
                next = end;

                // Skips the empty lines between two items.
                while (next < lines.Count && string.IsNullOrWhiteSpace(lines[next]))
                {
                    next++;
                    empty++;
                }

                var goesOn = next < lines.Count && MarkerOf(lines[next])?.Kind == first.Kind && !Line().IsMatch(lines[next]);
                isTight &= !(goesOn && empty > 0) && !HasGap(inside);
            }

            blocks.Add(() => new RichList(first.Number, isTight, [.. items.Select(item => new RichItem(item.IsDone, [.. item.Blocks.Select(block => block())]))]));
            return next;
        }

        int ReadHtml(int start, Func<string, bool> isEnd)
        {
            var end = start;

            while (end < lines.Count && !isEnd(lines[end]))
            {
                end++;
            }

            // An empty line isn't a part of it, and a line with the end is.
            end = Math.Min(lines.Count, end < lines.Count && string.IsNullOrWhiteSpace(lines[end]) ? end : end + 1);
            var html = string.Join('\n', lines[start..end]);
            blocks.Add(() => new RichHtml(html, _inlines.Read(html.Trim())));
            return end;
        }

        int ReadTable(int start, string head, IReadOnlyList<RichSide> sides)
        {
            var rows = new List<IReadOnlyList<string>> { Cells(head) };
            var end = start;

            for (; end < lines.Count && !string.IsNullOrWhiteSpace(lines[end]) && !StartsBlock(lines[end]); end++)
            {
                var cells = Cells(lines[end]);
                rows.Add([.. cells.Take(sides.Count), .. Enumerable.Repeat("", Math.Max(0, sides.Count - cells.Count))]);
            }

            blocks.Add(() => new RichTable([.. sides], [.. rows.Select(row => (RichParts<RichParts<RichInline>>)[.. row.Select(_inlines.Read)])]));
            return end;
        }
    }

    /// <summary>Whether a line without its &gt; or spaces still belongs to the paragraph before it.</summary>
    private static bool IsLazy(string line, List<string> inside)
    {
        if (string.IsNullOrWhiteSpace(line) || inside.Count == 0 || string.IsNullOrWhiteSpace(inside[^1])
            || StartsBlock(line) || MarkerOf(line) is not null)
        {
            return false;
        }

        // What is before has to be a paragraph, also one inside of another quote or list.
        var last = inside[^1];

        while (IndentOf(last) < TabWidth && last.Trim().Length > 0)
        {
            if (last.TrimStart().StartsWith('>'))
            {
                last = last.TrimStart()[1..];
                last = last.StartsWith(' ') ? last[1..] : last;
            }
            else if (MarkerOf(last) is { } marker && !Line().IsMatch(last))
            {
                last = Without(last, marker.Width);
            }
            else
            {
                break;
            }
        }

        return last.Trim().Length > 0 && !Heading().IsMatch(last) && !Line().IsMatch(last) && !IsInFence(inside)
            && (IndentOf(last) < TabWidth || (inside.Count > 1 && !string.IsNullOrWhiteSpace(inside[^2])));
    }

    private static bool IsInFence(List<string> lines)
    {
        string? open = null;

        foreach (var line in lines)
        {
            if (Fence().Match(line) is not { Success: true } fence)
            {
                continue;
            }

            var mark = fence.Groups["mark"].Value;
            open = open is null ? mark
                : mark[0] == open[0] && mark.Length >= open.Length && fence.Groups["about"].Value.Trim().Length == 0 ? null
                : open;
        }

        // The last line can also be the end of one.
        return open is not null || Fence().IsMatch(lines[^1]);
    }

    private static bool StartsBlock(string line) =>
        IndentOf(line) < TabWidth
        && (Fence().IsMatch(line) || Heading().IsMatch(line) || Line().IsMatch(line) || line.TrimStart().StartsWith('>')
            || MarkerOf(line)?.CanBreakIn == true || HtmlEnd(line, isInParagraph: true) is not null);

    /// <summary>Whether two blocks of an item have an empty line between them.</summary>
    private static bool HasGap(List<string> lines)
    {
        string? fence = null;

        for (var at = 0; at < lines.Count - 1; at++)
        {
            if (Fence().Match(lines[at]) is { Success: true } match)
            {
                fence = fence is null ? match.Groups["mark"].Value : null;
            }

            // Those inside of a list in this item only count there.
            if (lines[at].Length == 0 && fence is null && lines[at + 1].Length > 0 && IndentOf(lines[at + 1]) < 2)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes what [name]: address says out of the start of a paragraph.</summary>
    private List<string> WithoutAddresses(List<string> paragraph)
    {
        var rest = paragraph;

        while (rest.Count > 0 && rest[0].StartsWith('['))
        {
            // The title can be on a line of its own.
            var (match, count) = (rest.Count > 1 ? Definition().Match($"{rest[0]}\n{rest[1]}") : Match.Empty, 2);

            if (!match.Success || !match.Groups["title"].Success)
            {
                (match, count) = (Definition().Match(rest[0]), 1);
            }

            if (!match.Success || string.IsNullOrWhiteSpace(match.Groups["name"].Value))
            {
                break;
            }

            _addresses.TryAdd(
                InlineReader.KeyOf(match.Groups["name"].Value),
                (InlineReader.Unwrap(match.Groups["address"].Value), InlineReader.TitleOf(match.Groups["title"])));
            rest = rest[count..];
        }

        return rest;
    }

    private static string Join(List<string> lines) => string.Join('\n', lines).TrimEnd();

    private static int Start(string line)
    {
        var start = 0;

        while (start < line.Length && line[start] is ' ' or '\t')
        {
            start++;
        }

        return Math.Min(start, line.Length - 1);
    }

    private static int IndentOf(string line)
    {
        var indent = 0;

        foreach (var letter in line)
        {
            if (letter == ' ')
            {
                indent++;
            }
            else if (letter == '\t')
            {
                indent += TabWidth - (indent % TabWidth);
            }
            else
            {
                break;
            }
        }

        return indent;
    }

    /// <summary>Takes away the first columns. A tab that reaches further leaves spaces behind.</summary>
    private static string Without(string line, int columns)
    {
        var (at, column) = (0, 0);

        while (at < line.Length && column < columns)
        {
            column += line[at] == '\t' ? TabWidth - (column % TabWidth) : 1;
            at++;
        }

        return new string(' ', Math.Max(0, column - columns)) + line[at..];
    }

    private static Marker? MarkerOf(string line)
    {
        if (Item().Match(line) is not { Success: true } item)
        {
            return null;
        }

        var mark = item.Groups["mark"].Value;
        var space = item.Groups["space"].Value;
        var width = item.Groups["indent"].Length + mark.Length;
        var after = IndentOf(new string(' ', width % TabWidth) + space) - (width % TabWidth);
        var isEmpty = item.Length == line.Length;

        // More than four spaces are one, and code behind it.
        var number = int.TryParse(mark[..^1], out var start) ? start : (int?)null;
        return new(mark[^1], number, width + (isEmpty || after > TabWidth ? 1 : after), !isEmpty && number is null or 1);
    }

    /// <param name="Kind">The sign, or what is behind the number. Another one begins another list.</param>
    /// <param name="Width">Where the text of the item begins.</param>
    /// <param name="CanBreakIn">Whether it can come right after a paragraph. A year at the start of a line isn't a list.</param>
    private sealed record Marker(char Kind, int? Number, int Width, bool CanBreakIn);

    /// <returns>Null when it isn't the line below the headings of a table.</returns>
    private static IReadOnlyList<RichSide>? Sides(string line) =>
        !UnderHeadings().IsMatch(line) ? null :
        [
            .. Cells(line).Select(cell => (cell.StartsWith(':'), cell.EndsWith(':')) switch
            {
                (true, true) => RichSide.Center,
                (true, false) => RichSide.Left,
                (false, true) => RichSide.Right,
                _ => RichSide.None,
            }),
        ];

    /// <summary>A | with a \ in front is a part of the text, also in code.</summary>
    private static List<string> Cells(string line)
    {
        var written = line.Trim();
        written = written.StartsWith('|') ? written[1..] : written;
        written = written.EndsWith('|') && !written.EndsWith(@"\|", StringComparison.Ordinal) ? written[..^1] : written;
        return [.. BetweenCells().Split(written).Select(cell => cell.Replace(@"\|", "|").Trim())];
    }

    /// <returns>What ends this piece of HTML, or null when the line doesn't begin one.</returns>
    private static Func<string, bool>? HtmlEnd(string line, bool isInParagraph)
    {
        var written = line.TrimStart();

        if (!written.StartsWith('<') || IndentOf(line) >= TabWidth)
        {
            return null;
        }

        return written.StartsWith("<!--", StringComparison.Ordinal) ? Holds("-->")
            : written.StartsWith("<?", StringComparison.Ordinal) ? Holds("?>")
            : Verbatim().Match(written) is { Success: true } verbatim ? Holds($"</{verbatim.Groups["name"].Value}>")
            : HtmlBlock().IsMatch(written) || (!isInParagraph && OnlyTag().IsMatch(written)) ? string.IsNullOrWhiteSpace
            : null;

        static Func<string, bool> Holds(string end) => line => line.Contains(end, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\A {0,3}((?<mark>`{3,})(?<about>[^`]*)|(?<mark>~{3,})(?<about>.*))\z")]
    private static partial Regex Fence();

    [GeneratedRegex(@"\A {0,3}(?<level>#{1,6})([ \t]+(?<text>.*?))??([ \t]+#+)?[ \t]*\z")]
    private static partial Regex Heading();

    [GeneratedRegex(@"\A {0,3}(=+|-+)[ \t]*\z")]
    private static partial Regex Underline();

    [GeneratedRegex(@"\A {0,3}((\*[ \t]*){3,}|(-[ \t]*){3,}|(_[ \t]*){3,})\z")]
    private static partial Regex Line();

    [GeneratedRegex(@"\A(?<indent> {0,3})(?<mark>[-+*]|[0-9]{1,9}[.)])(?<space>[ \t]+|\z)")]
    private static partial Regex Item();

    [GeneratedRegex(@"\A\[(?<mark>[ xX])\][ \t]+(?=\S)")]
    private static partial Regex Task();

    [GeneratedRegex(@"\A {0,3}(\|[ \t]*:?-+:?[ \t]*(\|[ \t]*:?-+:?[ \t]*)*\|?|:?-+:?[ \t]*(\|[ \t]*:?-+:?[ \t]*)+\|?)[ \t]*\z")]
    private static partial Regex UnderHeadings();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex BetweenCells();

    [GeneratedRegex("""\A\[(?<name>(\\.|[^\[\]\\])+)\]:\s*(?<address><[^<>\n]*>|[^\s<]\S*)(\s+(?<title>"(\\.|[^"\\])*"|'(\\.|[^'\\])*'|\((\\.|[^()\\])*\)))?\s*\z""")]
    private static partial Regex Definition();

    [GeneratedRegex(@"\A<(?<name>script|pre|style|textarea)(\s|>|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex Verbatim();

    [GeneratedRegex(@"\A</?(address|article|aside|base|blockquote|body|caption|center|col|colgroup|dd|details|dialog|dir|div|dl|dt|fieldset|figcaption|figure|footer|form|h[1-6]|head|header|hr|html|iframe|legend|li|link|main|menu|nav|ol|optgroup|option|p|param|picture|section|source|summary|table|tbody|td|tfoot|th|thead|title|tr|track|ul|video)(\s|/?>|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlBlock();

    [GeneratedRegex("""\A<(/[A-Za-z][A-Za-z0-9\-]*|[A-Za-z][A-Za-z0-9\-]*(\s+[A-Za-z_:][A-Za-z0-9_.:\-]*(\s*=\s*([^\s"'=<>`]+|'[^']*'|"[^"]*"))?)*)\s*/?>\s*\z""")]
    private static partial Regex OnlyTag();
}
