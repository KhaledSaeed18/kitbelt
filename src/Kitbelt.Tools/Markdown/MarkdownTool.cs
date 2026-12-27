using Kitbelt.Core;

namespace Kitbelt.Tools.Markdown;

/// <summary>Shows Markdown as it will look, and writes it as HTML.</summary>
public static class MarkdownTool
{
    private const string Show = "show";
    private const string AsHtml = "The HTML";

    public static TextTool Tool { get; } = new()
    {
        Id = "markdown-preview",
        Command = "markdown",
        Name = "Markdown preview",
        Description = "See Markdown as it will look, or as HTML",
        Group = ToolGroups.Text,
        Section = "Test and inspect",
        Icon = "\uE8A1",
        OtherWords = ["md", "readme", "render markdown", "markdown to html"],
        InputHint = "Type or paste Markdown, or drop a file",
        Options = [new(Show, "Show", "How it will look", AsHtml) { IsOnlyForApp = true }],
        Run = Run,
    };

    private static TextResult Run(TextInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Text))
        {
            return TextResult.Empty;
        }

        var page = BlockReader.Read(input.Text);
        return new(HtmlWriter.Write(page)) { Page = input.Options[Show] == AsHtml ? null : page, Note = "Copies as HTML" };
    }
}
