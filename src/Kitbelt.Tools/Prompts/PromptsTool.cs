using Kitbelt.Core;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Prompts;

/// <summary>Keeps the prompts the user writes, and copies one with a few keys.</summary>
public static class PromptsTool
{
    private const string NameHint = "The first words, if you leave it empty";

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
        New = new EditAction("New prompt", () => new("New prompt", "", NameHint, "", Files().Add)),
        NothingFound = typed => typed.Length == 0
            ? "No prompts yet. \"New prompt\" in Kitbelt saves one."
            : $"No prompt found for \"{typed}\".",
    };

    internal static IReadOnlyList<ListSection> List(PromptFiles files) =>
    [
        .. files.Read().Select(group => new ListSection(
            // A folder can have any name, also the one of the first section.
            group.Name is null ? "own" : $"in {group.Name}",
            group.Name ?? "Your prompts",
            [.. group.Prompts.Select(prompt => ToRow(prompt, files))])),
    ];

    private static ListRow ToRow(Prompt prompt, PromptFiles files)
    {
        var openFolder = OpenAction.ForFolder("Open folder", Path.GetDirectoryName(prompt.Path)!);
        var delete = new DoAction("Delete", () => Delete(prompt, files));

        return prompt.Text is { } text
            ? new(prompt.Path, prompt.Name)
            {
                Detail = AgentFiles.Short(text),
                Main = new CopyAction("Copy", ToPaste(text)),
                More =
                [
                    new EditAction("Edit", () => new($"Edit {prompt.Name}", prompt.Name, NameHint, text, (name, changed) => files.Change(prompt, name, changed))),
                    openFolder,
                    delete,
                ],
            }
            : new(prompt.Path, prompt.Name) { Detail = prompt.Problem, Main = openFolder, More = [delete] };
    }

    private static ActionResult Delete(Prompt prompt, PromptFiles files) =>
        files.Recycle(prompt)
            ? new($"\"{prompt.Name}\" is in the Recycle Bin.", Worked: true)
            : new($"\"{prompt.Name}\" is still there, because it can't go to the Recycle Bin.", Worked: false)
            {
                Next = new("Delete for good", () =>
                {
                    PromptFiles.DeleteForGood(prompt);
                    return new($"\"{prompt.Name}\" is deleted.", Worked: true);
                }),
            };

    /// <summary>
    /// Without line breaks at the end, because a terminal could take one for Enter and send the prompt before
    /// anybody read it.
    /// </summary>
    private static string ToPaste(string text) => text.TrimEnd().Replace("\n", "\r\n");

    private static PromptFiles Files() => new(Path.Combine(SettingsFolder.Current, "prompts"));
}
