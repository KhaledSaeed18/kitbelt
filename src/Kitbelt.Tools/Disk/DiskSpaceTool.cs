using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Projects;

namespace Kitbelt.Tools.Disk;

/// <summary>Shows what caches and old dependencies take, and deletes what comes back by itself.</summary>
public static class DiskSpaceTool
{
    // Less isn't worth a click.
    private const long Smallest = 1024 * 1024;

    public static ListTool Tool { get; } = new()
    {
        Id = "disk-space",
        Name = "Disk space",
        Description = "Find and clear caches and old dependencies",
        Group = ToolGroups.System,
        Icon = "\uEDA2",
        OtherWords = ["node_modules", "cache", "free space", "clean up", "storage", "big folders"],
        SearchHint = "Search by name, project or folder",
        // Measuring takes a while, and the page shows each size as soon as it is known.
        IsOnlyForApp = true,
        Read = _ =>
        [
            Drives(),
            .. List(Caches.All(), Leftovers.In(ProjectFolders.Known()), FolderSizes.Shared.Of, LastUsed(), DateTime.UtcNow),
        ],
        NothingFound = typed => $"Nothing found for \"{typed}\".",
    };

    private static Dictionary<string, DateTime?> LastUsed() =>
        ProjectFolders.Known().ToDictionary(project => project.Project.Folder, project => project.LastUsed, StringComparer.OrdinalIgnoreCase);

    private static ListSection Drives() => new("drives", "Drives",
    [
        .. DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady)
            .Select(drive => new ListRow(drive.Name, drive.Name.TrimEnd('\\'))
            {
                Mark = $"{ByteText.Of(drive.AvailableFreeSpace)} free",
                Value = $"of {ByteText.Of(drive.TotalSize)}",
                More =
                [
                    OpenAction.ForFolder("Open it", drive.Name),
                    new OpenAction("Clean up with Windows", "ms-settings:storagesense"),
                ],
            }),
    ]);

    /// <param name="sizeOf">Returns null while the size isn't known yet.</param>
    internal static IReadOnlyList<ListSection> List(
        IReadOnlyList<DiskPlace> caches, IReadOnlyList<DiskPlace> leftovers, Func<string, long?> sizeOf,
        IReadOnlyDictionary<string, DateTime?> lastUsed, DateTime now)
    {
        return [.. new[] { Section("caches", "Caches", caches), Section("projects", "Installed or built in projects", leftovers) }
            .Where(section => section.Rows.Count > 0)];

        ListSection Section(string id, string name, IReadOnlyList<DiskPlace> places)
        {
            var measured = places
                .Select(place => (Place: place, Size: sizeOf(place.Folder)))
                .Where(entry => entry.Size is null or >= Smallest)
                .OrderByDescending(entry => entry.Size ?? -1)
                .ThenBy(entry => entry.Place.Folder, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var open = measured.Count(entry => entry.Size is null);
            var all = ByteText.Of(measured.Sum(entry => entry.Size ?? 0));

            return new(id, name, [.. measured.Select(entry => Row(entry.Place, entry.Size))])
            {
                Note = open == 0 ? $"{all} in all" : $"{all} so far, {open:N0} still to measure",
            };
        }

        ListRow Row(DiskPlace place, long? size) => new(place.Folder, place.Name)
        {
            Mark = place.Project is { } project ? Path.GetFileName(project) : null,
            Detail = place.Project is not null && ProjectsTool.Ago(lastUsed.GetValueOrDefault(place.Project), now) is { } used
                ? $"{place.Folder}, last used {used}"
                : place.Folder,
            Value = size is { } bytes ? ByteText.Of(bytes) : "measuring",
            Main = size is null ? null : new DoAction("Delete", () => FolderEmptier.Delete(place))
            {
                Question = new($"Delete {ByteText.Of(size.Value)}?", $"This deletes what is in {place.Folder}. {place.Return}"),
            },
            More =
            [
                OpenAction.ForFolder("Open its folder", place.Folder),
                new CopyAction("Copy its path", place.Folder),
            ],
        };
    }
}
