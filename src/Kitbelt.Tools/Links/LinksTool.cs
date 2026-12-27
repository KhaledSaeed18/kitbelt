using Kitbelt.Core;

namespace Kitbelt.Tools.Links;

/// <summary>Keeps web pages, folders and files under a name. Search finds them too, from any app.</summary>
public static class LinksTool
{
    public static ListTool Tool { get; } = new()
    {
        Id = "links",
        Name = "Links",
        Description = "Your web pages, folders and files by name",
        Group = ToolGroups.Everyday,
        Section = "At hand",
        Icon = "\uE71B",
        OtherWords = ["bookmarks", "favorites", "quick links", "new link", "web page", "url shortcut"],
        SearchHint = "Search by name or address",
        Read = _ => List(File()),
        New = new EditAction("New link", () => Draft("New link", File())),
        NothingFound = typed => typed.Length == 0
            ? "No links yet. \"New link\" in Kitbelt saves one, and search then finds it from any app."
            : $"No link found for \"{typed}\".",
    };

    /// <summary>The links that can be opened, for search.</summary>
    public static IReadOnlyList<SavedLink> Saved() => [.. File().Read().Where(link => link.IsUsable)];

    internal static IReadOnlyList<ListSection> List(LinkFile file)
    {
        var links = file.Read();

        if (file.Problem is { } problem)
        {
            return [new("problem", "Can't be read", [new("file", "links.json") { Detail = problem, Main = new OpenAction("Open file", file.Path) }])];
        }

        return links.Count == 0 ? [] : [new("links", "Your links", [.. links.Select(link => Row(link, file))])];
    }

    private static ListRow Row(SavedLink link, LinkFile file)
    {
        var edit = new EditAction("Edit", () => Draft($"Edit {link.Name}", file, link));

        return new(link.Name, link.Name)
        {
            Detail = link.IsUsable ? link.Target : $"This is no address and no full path: {link.Target}",
            Main = !link.IsUsable ? edit
                : Path.IsPathFullyQualified(link.Target) && Directory.Exists(link.Target) ? OpenAction.ForFolder("Open", link.Target)
                : new OpenAction("Open", link.Target),
            More =
            [
                .. link.IsUsable ? [new CopyAction("Copy", link.Target), edit] : Array.Empty<RowAction>(),
                new DoAction("Delete", () => file.Delete(link) is { } mistake
                    ? new(mistake, Worked: false)
                    : new($"{link.Name} is deleted.", Worked: true) { Next = new("Undo", () => Restore(link, file)) }),
            ],
        };
    }

    private static ActionResult Restore(SavedLink link, LinkFile file) =>
        file.Save(link) is { } mistake ? new(mistake, Worked: false) : new($"{link.Name} is back.", Worked: true);

    private static TextDraft Draft(string title, LinkFile file, SavedLink? before = null) =>
        new(title, before?.Name ?? "", "Such as Team board", before?.Target ?? "", (name, target) => Save(name, target, file, before))
        {
            LineName = "Address or path",
            TextHint = @"https://example.com, or C:\Work",
        };

    internal static string? Save(string name, string typed, LinkFile file, SavedLink? before)
    {
        if (LinkTarget.Read(typed) is not { } target)
        {
            return typed.Trim().Length == 0
                ? "Type a web address, or the full path of a folder or a file."
                : "This is no web address and no full path. A path starts with a drive, such as C:\\Work.";
        }

        var given = name.Trim();
        return file.Save(new(given.Length > 0 ? given : NameFrom(target), target), before);
    }

    /// <summary>For a link that the user gave no name.</summary>
    internal static string NameFrom(string target) =>
        Path.IsPathFullyQualified(target)
            ? Path.GetFileName(Path.TrimEndingDirectorySeparator(target)) is { Length: > 0 } last ? last : target
            : new Uri(target) is { Host.Length: > 0 } address ? address.Host.StartsWith("www.", StringComparison.Ordinal) ? address.Host[4..] : address.Host
            : target;

    private static LinkFile File() => new(SettingsFolder.Current);
}
