using Kitbelt.Core;
using Kitbelt.Tools.Agents;
using Kitbelt.Tools.Texts;

namespace Kitbelt.Tools.Prompts;

/// <summary>Keeps the prompts the user writes, and copies one with a few keys.</summary>
public static class PromptsTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "prompts",
        Name = "Prompts",
        Description = "Your saved prompts, ready to paste",
        Group = ToolGroups.Agents,
        Icon = "\uE8F2",
        OtherWords = ["saved prompts", "prompt library", "prompt template", "new prompt", "snippets"],
        SearchHint = "Search by name, folder or first words",
        Read = _ => List(Files()),
        New = new EditAction("New prompt", () => TextRows.New("New prompt", Files())),
        NothingFound = typed => typed.Length == 0
            ? "No prompts yet. \"New prompt\" in Kitbelt saves one."
            : $"No prompt found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(TextFiles files) =>
    [
        .. files.Read().Select(group => new ListSection(
            // A folder can have any name, also the one of the first section.
            group.Name is null ? "own" : $"in {group.Name}",
            group.Name ?? "Your prompts",
            [.. group.Texts.Select(prompt => ToRow(prompt, files))])),
    ];

    private static ListRow ToRow(SavedText prompt, TextFiles files) =>
        prompt.Text is { } text
            ? new(prompt.Path, prompt.Name)
            {
                Detail = AgentFiles.Short(text),
                Main = TextRows.Copy(text),
                More =
                [
                    new EditAction("Edit", () => TextRows.Edit($"Edit {prompt.Name}", prompt, files)),
                    TextRows.OpenFolder(prompt),
                    TextRows.Delete(prompt, files),
                ],
            }
            : new(prompt.Path, prompt.Name) { Detail = prompt.Problem, Main = TextRows.OpenFolder(prompt), More = [TextRows.Delete(prompt, files)] };

    private static TextFiles Files() => new(Path.Combine(SettingsFolder.Current, "prompts"), "prompt");
}
