using System.Runtime.InteropServices;
using Kitbelt.Tools.Base64;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt;

/// <summary>Takes the text out of a file that was dropped, or copied in Explorer.</summary>
internal static class TextFromFile
{
    // As much as the command reads.
    private const int MostBytes = 100 * 1024 * 1024;

    public static bool IsIn(DataPackageView data) => data.Contains(StandardDataFormats.StorageItems);

    /// <returns>Null when another app is using the clipboard right now.</returns>
    public static DataPackageView? Copied()
    {
        try
        {
            return Clipboard.GetContent();
        }
        catch (COMException)
        {
            return null;
        }
    }

    /// <summary>Reads the first file. The others would need a box of their own.</summary>
    /// <param name="wantsPath">Whether its path is enough.</param>
    /// <returns>The text, or in a few words why there is none.</returns>
    public static async Task<(string? Text, string? Problem)> Read(DataPackageView data, bool wantsPath)
    {
        try
        {
            var path = (await data.GetStorageItemsAsync()).Select(item => item.Path).FirstOrDefault(item => item.Length > 0);

            return path is null ? (null, "This isn't a file on this PC")
                : Directory.Exists(path) ? (null, "This is a folder")
                : wantsPath ? (path, null)
                : await Task.Run(() => Read(path));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or COMException)
        {
            return (null, "The file can't be read");
        }
    }

    private static (string? Text, string? Problem) Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        if (file.Length > MostBytes)
        {
            return (null, "The file is too large");
        }

        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);

        return TextBytes.Read(bytes) is { } text ? (text.Text, null)
            : (null, TextBytes.KindOf(bytes) is { } kind ? $"This is {kind}" : "This isn't a text file");
    }
}
