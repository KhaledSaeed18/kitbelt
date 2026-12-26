using System.ComponentModel;
using System.Diagnostics;

namespace Kitbelt.Core.Processes;

/// <summary>Opens a terminal in a folder.</summary>
public static class TerminalWindow
{
    private static string CommandPrompt => Path.Combine(Environment.SystemDirectory, "cmd.exe");

    /// <returns>Why it didn't open, or null.</returns>
    public static string? Open(string folder) =>
        Try(folder, () =>
        {
            // Not everybody has Windows Terminal, or has it switched on.
            if (!StartTerminal(folder, ["-d", ForTerminal(folder)]))
            {
                var powerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
                Start(new(powerShell, ["-NoLogo"]) { WorkingDirectory = folder });
            }
        });

    /// <summary>Runs each command in a tab of its own, which stays open when the command ends.</summary>
    /// <param name="commands">As they are typed in a terminal.</param>
    /// <returns>Why it didn't work, or null.</returns>
    public static string? Run(string folder, IReadOnlyList<string> commands) =>
        Try(folder, () =>
        {
            if (!StartTerminal(folder, Tabs(folder, commands)))
            {
                foreach (var command in commands)
                {
                    Start(new(CommandPrompt) { Arguments = $"/s /k \"{command}\"", WorkingDirectory = folder });
                }
            }
        });

    /// <summary>
    /// What Windows Terminal is started with. It puts quotes around a command with spaces and changes nothing in it,
    /// and /s takes exactly those two away again.
    /// </summary>
    internal static IReadOnlyList<string> Tabs(string folder, IReadOnlyList<string> commands) =>
        [.. commands.SelectMany((command, number) => (string[])
            [.. number == 0 ? Array.Empty<string>() : [";"], "new-tab", "-d", ForTerminal(folder), CommandPrompt, "/s", "/k", ForTerminal(command)])];

    /// <summary>In Windows Terminal, a ; starts the next tab.</summary>
    private static string ForTerminal(string argument) => argument.Replace(";", "\\;");

    private static bool StartTerminal(string folder, IReadOnlyList<string> arguments)
    {
        if (ProgramFile.Find("wt.exe") is not { } terminal)
        {
            return false;
        }

        try
        {
            Start(new(terminal, arguments) { WorkingDirectory = folder });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    private static void Start(ProcessStartInfo start) => Process.Start(start)?.Dispose();

    private static string? Try(string folder, Action open)
    {
        if (!Directory.Exists(folder))
        {
            return $"There is no folder {folder} anymore.";
        }

        try
        {
            open();
            return null;
        }
        catch (Win32Exception problem)
        {
            return $"The terminal can't be opened. {problem.Message}";
        }
    }
}
