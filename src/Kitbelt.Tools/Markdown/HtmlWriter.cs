using System.Text;
using Kitbelt.Core;

namespace Kitbelt.Tools.Markdown;

/// <summary>Writes a page as HTML, the way CommonMark does it.</summary>
internal static class HtmlWriter
{
    public static string Write(IReadOnlyList<RichBlock> blocks)
    {
        var html = new StringBuilder();
        Write(html, blocks, isTight: false);
        return html.ToString().TrimEnd('\n');
    }

    private static void Write(StringBuilder html, IReadOnlyList<RichBlock> blocks, bool isTight)
    {
        foreach (var block in blocks)
        {
            Write(html, block, isTight);
        }
    }

    private static void Write(StringBuilder html, RichBlock block, bool isTight)
    {
        switch (block)
        {
            case RichHeading heading:
                html.Append($"<h{heading.Level}>");
                Write(html, heading.Text);
                html.Append($"</h{heading.Level}>\n");
                break;
            case RichParagraph paragraph when isTight:
                Write(html, paragraph.Text);
                html.Append('\n');
                break;
            case RichParagraph paragraph:
                html.Append("<p>");
                Write(html, paragraph.Text);
                html.Append("</p>\n");
                break;
            case RichCode code:
                html.Append(code.Language.Length > 0 ? $"<pre><code class=\"language-{Escape(code.Language)}\">" : "<pre><code>")
                    .Append(Escape(code.Text)).Append(code.Text.Length > 0 ? "\n" : "").Append("</code></pre>\n");
                break;
            case RichQuote quote:
                html.Append("<blockquote>\n");
                Write(html, quote.Blocks, isTight: false);
                html.Append("</blockquote>\n");
                break;
            case RichList list:
                WriteList(html, list);
                break;
            case RichTable table:
                WriteTable(html, table);
                break;
            case RichLine:
                html.Append("<hr />\n");
                break;
            case RichHtml own:
                html.Append(own.Html).Append('\n');
                break;
        }
    }

    private static void WriteList(StringBuilder html, RichList list)
    {
        html.Append(list.Start switch { null => "<ul>\n", 1 => "<ol>\n", var start => $"<ol start=\"{start}\">\n" });

        foreach (var item in list.Items)
        {
            html.Append("<li>");
            html.Append(item.IsDone switch
            {
                true => "<input type=\"checkbox\" checked disabled /> ",
                false => "<input type=\"checkbox\" disabled /> ",
                _ => "",
            });

            // A single line of text stays on the line of its item.
            html.Append(item.Blocks.Count > 0 && (!list.IsTight || item.Blocks[0] is not RichParagraph) ? "\n" : "");
            Write(html, item.Blocks, list.IsTight);

            if (list.IsTight && item.Blocks is [.., RichParagraph])
            {
                html.Length--;
            }

            html.Append("</li>\n");
        }

        html.Append(list.Start is null ? "</ul>\n" : "</ol>\n");
    }

    private static void WriteTable(StringBuilder html, RichTable table)
    {
        html.Append("<table>\n<thead>\n");

        for (var row = 0; row < table.Rows.Count; row++)
        {
            var name = row == 0 ? "th" : "td";
            html.Append("<tr>\n");

            for (var cell = 0; cell < table.Sides.Count; cell++)
            {
                html.Append(table.Sides[cell] is var side and not RichSide.None ? $"<{name} style=\"text-align: {side.ToString().ToLowerInvariant()}\">" : $"<{name}>");
                Write(html, table.Rows[row][cell]);
                html.Append($"</{name}>\n");
            }

            html.Append("</tr>\n");
            html.Append(row == 0 ? "</thead>\n" : "");
            html.Append(row == 0 && table.Rows.Count > 1 ? "<tbody>\n" : "");
        }

        html.Append(table.Rows.Count > 1 ? "</tbody>\n" : "").Append("</table>\n");
    }

    private static void Write(StringBuilder html, IReadOnlyList<RichInline> parts)
    {
        foreach (var part in parts)
        {
            switch (part)
            {
                case RichWords words:
                    html.Append(Escape(words.Text));
                    break;
                case RichInlineCode code:
                    html.Append("<code>").Append(Escape(code.Text)).Append("</code>");
                    break;
                case RichBreak line:
                    html.Append(line.IsHard ? "<br />\n" : "\n");
                    break;
                case RichStyled styled:
                    var name = styled.Style switch { RichStyle.Bold => "strong", RichStyle.Italic => "em", _ => "del" };
                    html.Append($"<{name}>");
                    Write(html, styled.Text);
                    html.Append($"</{name}>");
                    break;
                case RichLink link:
                    html.Append($"<a href=\"{Address(link.Address)}\"{Title(link.Title)}>");
                    Write(html, link.Text);
                    html.Append("</a>");
                    break;
                case RichImage image:
                    html.Append($"<img src=\"{Address(image.Address)}\" alt=\"{Escape(image.Words)}\"{Title(image.Title)} />");
                    break;
                case RichTag tag:
                    html.Append(tag.Html);
                    break;
            }
        }
    }

    private static string Title(string? title) => title is null ? "" : $" title=\"{Escape(title)}\"";

    /// <summary>What is written as %20 already stays that way.</summary>
    private static string Address(string address)
    {
        const string kept = ";/?:@&=+$,-_.!~*'()#%";
        var written = new StringBuilder();

        foreach (var rune in address.EnumerateRunes())
        {
            if (rune.IsAscii && (Rune.IsLetterOrDigit(rune) || kept.Contains((char)rune.Value)))
            {
                written.Append((char)rune.Value);
            }
            else
            {
                written.Append(Uri.EscapeDataString(rune.ToString()));
            }
        }

        return Escape(written.ToString());
    }

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
