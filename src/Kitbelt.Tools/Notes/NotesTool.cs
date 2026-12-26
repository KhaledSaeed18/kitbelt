using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;
using Kitbelt.Tools.Projects;
using Kitbelt.Tools.Texts;

namespace Kitbelt.Tools.Notes;

/// <summary>Keeps short notes as files, for everything or for one project.</summary>
public static class NotesTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "notes",
        Name = "Notes",
        Description = "Quick notes, general or per project",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE70B",
        OtherWords = ["memo", "todo", "scratchpad", "write down", "new note", "remember"],
        SearchHint = "Search in names, folders and the whole text",
        Read = _ => List(Files(), DateTime.UtcNow),
        New = new EditAction("New note", () => TextRows.New("New note", Files())),
        NothingFound = typed => typed.Length == 0
            ? "No notes yet. \"New note\" in Kitbelt saves one."
            : $"No note found for \"{typed}\".",
    };

    /// <summary>What another list offers for a project. The note goes into a folder with its name.</summary>
    internal static RowAction NewFor(Project project) =>
        new EditAction("New note", () => TextRows.New($"New note for {project.Name}", Files(), project.Name));

    /// <summary>The newest first, because it is the one people come back to.</summary>
    internal static IReadOnlyList<ListSection> List(TextFiles files, DateTime now) =>
    [
        .. files.Read()
            .OrderBy(group => group.Name is not null)
            .ThenByDescending(group => group.Texts.Max(note => note.Changed))
            .Select(group => new ListSection(
                // A folder can have any name, also the one of the first section.
                group.Name is null ? "own" : $"in {group.Name}",
                group.Name ?? "Your notes",
                [.. group.Texts.OrderByDescending(note => note.Changed).Select(note => Row(note, files, now))])),
    ];

    private static ListRow Row(SavedText note, TextFiles files, DateTime now) =>
        note.Text is { } text
            ? new(note.Path, note.Name)
            {
                Detail = AgentFiles.Short(WithoutName(text, note.Name)),
                Value = ProjectsTool.Ago(note.Changed, now),
                FoundBy = text,
                Main = new EditAction("Open", () => TextRows.Edit(note.Name, note, files)),
                More = [TextRows.Copy(text), TextRows.OpenFolder(note), TextRows.Delete(note, files)],
            }
            : new(note.Path, note.Name) { Detail = note.Problem, Main = TextRows.OpenFolder(note), More = [TextRows.Delete(note, files)] };

    /// <summary>Most notes start with their name, and reading it twice helps nobody.</summary>
    private static string WithoutName(string text, string name)
    {
        var start = text.AsSpan().TrimStart("#- \n");
        return start.StartsWith(name) && (start.Length == name.Length || !char.IsLetterOrDigit(start[name.Length]))
            ? start[name.Length..].TrimStart(".,:;?! \n").ToString()
            : text;
    }

    private static TextFiles Files() => new(Path.Combine(SettingsFolder.Current, "notes"), "note");
}
