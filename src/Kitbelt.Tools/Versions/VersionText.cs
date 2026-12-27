using System.Text.RegularExpressions;

namespace Kitbelt.Tools.Versions;

/// <summary>Finds the version in what a program says about itself.</summary>
internal static partial class VersionText
{
    /// <summary>Such as 24.1.0 in v24.1.0, or null when there is none.</summary>
    public static string? In(string text) => Number().Match(text) is { Success: true } found ? found.Value : null;

    // With its preview, but without the names that some makers add, such as in 7.1-full_build.
    [GeneratedRegex(@"(?<![\d.])\d+(\.\d+)+(_\d+)?(-(alpha|beta|canary|dev|nightly|pre|preview|rc)[\w.]*)?", RegexOptions.IgnoreCase)]
    private static partial Regex Number();
}
