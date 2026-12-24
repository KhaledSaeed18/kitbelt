namespace Kitbelt.Core;

/// <summary>
/// A tool that takes an image and makes a file of it. The page has the image, its size and all options, and shows
/// the result at once.
/// </summary>
public sealed record PictureTool : Tool
{
    /// <summary>What it takes, shown while there is no image.</summary>
    public required string Hint { get; init; }

    /// <summary>
    /// Makes the result out of the image, the wanted size and the choice for every option. Never called on the
    /// thread of the window.
    /// </summary>
    public required Func<Picture, PictureSize, IReadOnlyDictionary<string, string>, PicturePlan> Make { get; init; }
}

public enum PictureFormat
{
    Png,
    Jpeg,
}

/// <summary>What to write into a file.</summary>
/// <param name="Name">For the file, with its ending.</param>
/// <param name="Quality">From 0 to 1, only for JPEG.</param>
public sealed record PicturePlan(Picture Picture, PictureFormat Format, double Quality, string Name)
{
    /// <summary>What the user should know about it.</summary>
    public string? Note { get; init; }
}
