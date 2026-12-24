namespace Kitbelt.Core;

/// <summary>A tool that takes an image and makes a folder with many files of it.</summary>
public sealed record PictureSetTool : Tool
{
    /// <summary>What it takes, shown while there is no image.</summary>
    public required string Hint { get; init; }

    /// <summary>
    /// Makes the files out of the image and the choice for every option. Never called on the thread of the window.
    /// </summary>
    public required Func<Picture, IReadOnlyDictionary<string, string>, PictureSet> Make { get; init; }
}

/// <param name="Name">For the new folder.</param>
/// <param name="Shown">A few of the pictures, to see what they look like at their real size.</param>
public sealed record PictureSet(string Name, IReadOnlyList<PictureSetFile> Files, IReadOnlyList<Picture> Shown)
{
    /// <summary>What is in the folder and where it goes, one line for each part.</summary>
    public required IReadOnlyList<string> About { get; init; }

    /// <summary>What the user should know about it.</summary>
    public string? Note { get; init; }
}

/// <param name="Path">Inside of the folder.</param>
/// <param name="Pictures">One for a PNG, and all sizes for an ICO.</param>
public sealed record PictureSetFile(string Path, params IReadOnlyList<Picture> Pictures)
{
    /// <summary>What to write when it isn't a picture.</summary>
    public string? Text { get; init; }

    public bool IsIcon => Path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase);
}
