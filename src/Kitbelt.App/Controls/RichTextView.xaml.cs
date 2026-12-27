using System.Globalization;
using Kitbelt.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Text;

namespace Kitbelt.Controls;

/// <summary>Shows a text with headings, lists and tables. It loads nothing from the web, so an image is its words.</summary>
public sealed partial class RichTextView : UserControl
{
    // A long book would take many seconds. This is more than anybody reads here.
    private const int MostParts = 1500;
    private const int MostLetters = 200_000;

    // The rest of a quote in a quote in a quote has no room.
    private const int Deepest = 12;

    private static readonly double[] HeadingSizes = [26, 21, 18, 16, 14, 14];

    // One for each child of the panel.
    private readonly List<Shown> _shown = [];

    private int _parts;
    private int _letters;

    public RichTextView()
    {
        InitializeComponent();
    }

    private bool IsFull => _parts >= MostParts || _letters >= MostLetters;

    /// <summary>
    /// Makes only what is new. Somebody who types changes one paragraph, and the others stay as they are, also when the
    /// text is long.
    /// </summary>
    /// <returns>Whether all of it is shown.</returns>
    public bool Show(IReadOnlyList<RichBlock> page)
    {
        var most = Math.Min(_shown.Count, page.Count);
        var before = 0;

        while (before < most && _shown[before].Block.Equals(page[before]))
        {
            before++;
        }

        var after = 0;

        // The first one has no room above, so it isn't moved.
        while (after < most - before && after < Math.Min(_shown.Count, page.Count) - 1 && _shown[^(after + 1)].Block.Equals(page[^(after + 1)]))
        {
            after++;
        }

        Remove(before, _shown.Count - after - before);
        (_parts, _letters) = (_shown.Sum(shown => shown.Parts), _shown.Sum(shown => shown.Letters));

        for (var at = before; at < page.Count - after && !IsFull; at++)
        {
            var (parts, letters) = (_parts, _letters);
            var made = Make(page[at], 0) ?? new Border { Visibility = Visibility.Collapsed };

            if (at == 0 && made is TextBlock)
            {
                made.Margin = default;
            }

            Blocks.Children.Insert(at, made);
            _shown.Insert(at, new(page[at], _parts - parts, _letters - letters));
        }

        while (_shown.Count > 1 && IsFull)
        {
            var last = _shown[^1];

            // Without the last one there is room again, so it is the one that was cut.
            if (_parts - last.Parts < MostParts && _letters - last.Letters < MostLetters)
            {
                break;
            }

            (_parts, _letters) = (_parts - last.Parts, _letters - last.Letters);
            Remove(_shown.Count - 1, 1);
        }

        return _shown.Count == page.Count && !IsFull;
    }

    public void Clear() => Remove(0, _shown.Count);

    private void Remove(int start, int count)
    {
        _shown.RemoveRange(start, count);

        for (; count > 0; count--)
        {
            Blocks.Children.RemoveAt(start);
        }
    }

    private bool Fill(StackPanel panel, IReadOnlyList<RichBlock> blocks, int depth)
    {
        foreach (var block in blocks)
        {
            if (IsFull)
            {
                return false;
            }

            if (Make(block, depth) is { } made)
            {
                panel.Children.Add(made);
            }
        }

        return !IsFull;
    }

    private FrameworkElement? Make(RichBlock block, int depth)
    {
        _parts++;

        return block switch
        {
            RichHeading heading => Heading(heading),
            RichParagraph paragraph => Words(paragraph.Text, "WordsStyle"),
            RichCode code => Code(code),
            RichQuote quote => Quote(quote, depth),
            RichList list => List(list, depth),
            RichTable table => Table(table),
            RichLine => new Border { Style = Look("LineStyle") },
            RichHtml html when HasWords(html.Text) => Words(html.Text, "WordsStyle"),
            _ => null,
        };
    }

    private Style Look(string name) => (Style)Resources[name];

    private TextBlock Words(IReadOnlyList<RichInline> text, string style)
    {
        var words = new TextBlock { Style = Look(style) };
        Add(words.Inlines, text);
        return words;
    }

    private TextBlock Heading(RichHeading heading)
    {
        var words = Words(heading.Text, "HeadingStyle");
        words.FontSize = HeadingSizes[heading.Level - 1];
        AutomationProperties.SetHeadingLevel(words, (AutomationHeadingLevel)heading.Level);

        if (_parts > 1)
        {
            words.Margin = new Thickness(0, 8, 0, 0);
        }

        return words;
    }

    private Border Code(RichCode code)
    {
        _letters += code.Text.Length;
        return new Border
        {
            Style = Look("CodeBoxStyle"),
            Child = new ScrollViewer
            {
                Padding = new Thickness(12, 10, 12, 10),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollMode = ScrollMode.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollMode = ScrollMode.Disabled,
                Content = new TextBlock { Style = Look("CodeStyle"), Text = TextStart.Of(code.Text).Text },
            },
        };
    }

    private Border Quote(RichQuote quote, int depth)
    {
        var inside = new StackPanel { Spacing = 8 };
        var made = new Border { Style = Look("QuoteStyle"), Child = inside };

        if (depth < Deepest)
        {
            Fill(inside, quote.Blocks, depth + 1);
        }

        return made;
    }

    private StackPanel List(RichList list, int depth)
    {
        var rows = new StackPanel { Spacing = list.IsTight ? 4 : 10 };
        var number = list.Start ?? 0;

        foreach (var item in list.Items)
        {
            if (IsFull || depth >= Deepest)
            {
                break;
            }

            _parts++;
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 18 });
            row.ColumnDefinitions.Add(new ColumnDefinition());

            var mark = Mark(item, list.Start is null ? null : number++);
            row.Children.Add(mark);

            var inside = new StackPanel { Spacing = list.IsTight ? 4 : 10 };
            Grid.SetColumn(inside, 1);
            Fill(inside, item.Blocks, depth + 1);
            row.Children.Add(inside);
            rows.Children.Add(row);
        }

        return rows;
    }

    private FrameworkElement Mark(RichItem item, int? number)
    {
        if (item.IsDone is { } isDone)
        {
            var box = new FontIcon
            {
                FontSize = 14,
                Glyph = isDone ? "\uE73A" : "\uE739",
                Margin = new Thickness(0, 3, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
            };
            AutomationProperties.SetName(box, isDone ? "Done" : "Not done");
            return box;
        }

        return new TextBlock
        {
            Style = Look("QuietStyle"),
            HorizontalAlignment = HorizontalAlignment.Right,
            IsTextSelectionEnabled = false,
            Text = number is { } count ? string.Create(CultureInfo.InvariantCulture, $"{count}.") : "•",
        };
    }

    private ScrollViewer Table(RichTable table)
    {
        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left };

        foreach (var _ in table.Sides)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        for (var row = 0; row < table.Rows.Count && !IsFull; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            for (var column = 0; column < table.Sides.Count; column++)
            {
                _parts++;
                var words = Words(table.Rows[row][column], "WordsStyle");
                // A long text wraps, and a short one takes only its own room.
                words.MaxWidth = 220;
                words.FontWeight = row == 0 ? FontWeights.SemiBold : FontWeights.Normal;
                words.TextAlignment = table.Sides[column] switch
                {
                    RichSide.Center => TextAlignment.Center,
                    RichSide.Right => TextAlignment.Right,
                    _ => TextAlignment.Left,
                };

                var cell = new Border { Style = Look("CellStyle"), Child = words };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }
        }

        return new ScrollViewer
        {
            Content = grid,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled,
        };
    }

    private void Add(InlineCollection inlines, IReadOnlyList<RichInline> text)
    {
        foreach (var part in text)
        {
            if (IsFull)
            {
                return;
            }

            switch (part)
            {
                case RichWords words:
                    // A new line in HTML is only a space, and here as well.
                    AddWords(inlines, words.Text.Replace('\n', ' '));
                    break;
                case RichInlineCode code:
                    _letters += code.Text.Length;
                    inlines.Add(new Run { Text = code.Text, FontFamily = (FontFamily)Application.Current.Resources["CodeFontFamily"], FontSize = 13 });
                    break;
                case RichBreak line:
                    if (line.IsHard)
                    {
                        inlines.Add(new LineBreak());
                    }
                    else
                    {
                        AddWords(inlines, " ");
                    }

                    break;
                case RichStyled styled:
                    var span = Styled(styled.Style);
                    Add(span.Inlines, styled.Text);
                    inlines.Add(span);
                    break;
                case RichLink link:
                    AddLink(inlines, link);
                    break;
                case RichImage image:
                    AddWords(inlines, image.Words.Length > 0 ? $"[Image: {image.Words}]" : "[Image]");
                    break;
                case RichTag tag when tag.Html.StartsWith("<br", StringComparison.OrdinalIgnoreCase):
                    inlines.Add(new LineBreak());
                    break;
            }
        }
    }

    private void AddWords(InlineCollection inlines, string text)
    {
        // A new line in HTML that comes after <br> isn't seen.
        text = inlines.LastOrDefault() is LineBreak ? text.TrimStart() : text;
        _letters += text.Length;
        inlines.Add(new Run { Text = TextStart.Of(text).Text });
    }

    private static Span Styled(RichStyle style) => style switch
    {
        RichStyle.Bold => new Bold(),
        RichStyle.Italic => new Italic(),
        _ => new Span { TextDecorations = TextDecorations.Strikethrough },
    };

    /// <summary>Only addresses of the web and of mail open. Others could start a program, or lead nowhere from here.</summary>
    private void AddLink(InlineCollection inlines, RichLink link)
    {
        var opens = Uri.TryCreate(link.Address, UriKind.Absolute, out var address) && address.Scheme is "http" or "https" or "mailto";
        Span shown = opens ? new Hyperlink { NavigateUri = address } : new Underline();
        Add(shown.Inlines, link.Text);
        ToolTipService.SetToolTip(shown, link.Address);
        inlines.Add(shown);
    }

    private static bool HasWords(IReadOnlyList<RichInline> text) =>
        text.Any(part => part is not (RichTag or RichBreak) && (part is not RichWords words || !string.IsNullOrWhiteSpace(words.Text)));

    private sealed record Shown(RichBlock Block, int Parts, int Letters);
}
