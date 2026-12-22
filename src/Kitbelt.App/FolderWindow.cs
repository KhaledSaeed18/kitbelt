using System.ComponentModel;
using System.Diagnostics;

namespace Kitbelt;

/// <summary>Shows a folder in the file explorer.</summary>
internal static class FolderWindow
{
    /// <returns>Why it didn't open, or null.</returns>
    public static string? Open(string folder)
    {
        // Never anything else that has the same name, such as a program.
        if (!Directory.Exists(folder))
        {
            return $"There is no folder {folder} anymore.";
        }

        try
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
            return null;
        }
        catch (Win32Exception problem)
        {
            return $"{folder} can't be opened. {problem.Message}";
        }
    }
}
