namespace Kitbelt.Tools.Disk;

/// <summary>A folder that can be deleted, because its content comes back when it is needed.</summary>
/// <param name="Name">What people call it.</param>
/// <param name="Return">How the content comes back, in one sentence.</param>
internal sealed record DiskPlace(string Name, string Folder, string Return)
{
    /// <summary>A file next to the folder that says how to make the content again. It has to be there still when it is deleted.</summary>
    public string? MadeFrom { get; init; }

    /// <summary>The project it belongs to, or null for a cache of all projects.</summary>
    public string? Project { get; init; }
}
