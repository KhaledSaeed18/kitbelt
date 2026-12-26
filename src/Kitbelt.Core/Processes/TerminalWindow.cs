using System.ComponentModel;
using System.Diagnostics;

namespace Kitbelt.Core.Processes;

/// <summary>Opens a terminal in a folder.</summary>
public static class TerminalWindow
{
    /// <returns>Why it didn't open, or null.</returns>
    public static string? Open(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return $"There is no folder {folder} anymore.";
        }

        // Not everybody has Windows Terminal, or has it switched on.
        return Start("wt.exe", "-d", ForTerminal(folder)) is null ? null : Start("powershell.exe", "-NoLogo");

        string? Start(string program, params string[] arguments)
        {
            try
            {
                Process.Start(new ProcessStartInfo(Find(program), arguments) { WorkingDirectory = folder })?.Dispose();
                return null;
            }
            catch (Win32Exception problem)
            {
                return $"The terminal can't be opened. {problem.Message}";
            }
        }
    }

    /// <summary>In Windows Terminal, a ; starts the next command.</summary>
    internal static string ForTerminal(string argument) => argument.Replace(";", "\\;");

    private static string Find(string program) =>
        ProgramFile.Find(program)
        ?? Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", program);
}
