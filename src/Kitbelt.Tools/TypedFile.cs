namespace Kitbelt.Tools;

/// <summary>A file that was named in an input by its full path, as Explorer's "Copy as path" gives it.</summary>
internal static class TypedFile
{
    /// <returns>Null when the text isn't the path of a file.</returns>
    public static FileInfo? In(string text)
    {
        var path = text.Trim().Trim('"');

        // A comment such as //example isn't a path, but Windows would look for a PC with that name. The same
        // goes for \\server without a file.
        if (path.Contains('\n')
            || path.StartsWith("//", StringComparison.Ordinal)
            || path.StartsWith(@"\\.\", StringComparison.Ordinal)
            || !Path.IsPathFullyQualified(path)
            || Path.GetPathRoot(path)!.Length >= path.Length - 1)
        {
            return null;
        }

        try
        {
            var file = new FileInfo(path);
            return file.Exists ? file : null;
        }
        catch (Exception problem) when (problem is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Also opens a file that another program is writing to right now, such as a log.</summary>
    public static FileStream OpenShared(FileInfo file) =>
        file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
}
