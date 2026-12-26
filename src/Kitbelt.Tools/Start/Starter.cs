using System.ComponentModel;
using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Core.Processes;

namespace Kitbelt.Tools.Start;

/// <summary>Opens everything that belongs to a project.</summary>
internal static class Starter
{
    private static readonly TimeSpan EditorLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ServerLimit = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(300);

    public static ActionResult Start(Project project, IReadOnlyList<StartLine> lines)
    {
        var folder = project.Folder;

        if (!Directory.Exists(folder))
        {
            return new($"There is no folder {folder} anymore.", Worked: false);
        }

        // Editors first, so the terminal ends up in front.
        var problems = lines.Where(line => line.Kind == StartKind.Editor).Select(line => OpenEditor(line.Text, folder)).ToList();
        problems.AddRange(lines.Where(line => line.Kind == StartKind.Folder).Select(line => Open(OpenAction.ForFolder("", line.Text).Target)));

        if (lines.Where(line => line.Kind == StartKind.Command).Select(line => line.Text).ToArray() is { Length: > 0 } commands)
        {
            problems.Add(TerminalWindow.Run(folder, commands));
        }

        foreach (var address in lines.Where(line => line.Kind == StartKind.Address).Select(line => new Uri(line.Text)))
        {
            if (IsHere(address) && !Answers(address))
            {
                // The server needs a moment, and nobody wants to wait for the message.
                OwnThread.Run(() => OpenWhenReady(address));
            }
            else
            {
                problems.Add(Open(address.AbsoluteUri));
            }
        }

        return problems.FirstOrDefault(problem => problem is not null) is { } first
            ? new(first, Worked: false)
            : new($"{project.Name} is starting.", Worked: true);
    }

    internal static bool IsHere(Uri address) => address.IsLoopback || address.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);

    /// <summary>Runs it without a window of its own, because it opens the one of the editor.</summary>
    internal static string? OpenEditor(string command, string folder)
    {
        // With its folder, because cmd would first take a file of the project that has the name of an editor.
        if (StartLine.Installed(command) is not { } installed)
        {
            return $"\"{command}\" isn't installed, or not on the PATH.";
        }

        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            Arguments = $"/d /s /c \"{installed}\"",
            WorkingDirectory = folder,
            CreateNoWindow = true,
        };

        try
        {
            using var process = Process.Start(start)!;

            // Some stay until their window is closed. Those work.
            return !process.WaitForExit(EditorLimit) || process.ExitCode == 0
                ? null
                : $"\"{command}\" doesn't work. Try it in a terminal to see why.";
        }
        catch (Win32Exception problem)
        {
            return $"\"{command}\" can't be started. {problem.Message}";
        }
    }

    private static void OpenWhenReady(Uri address)
    {
        var watch = Stopwatch.StartNew();

        while (!Answers(address) && watch.Elapsed < ServerLimit)
        {
            Thread.Sleep(LookEvery);
        }

        // Also when it never answered. The browser then says so, and trying again is one key.
        Open(address.AbsoluteUri);
    }

    private static bool Answers(Uri address)
    {
        try
        {
            return PortTable.Read().Any(port => port.Protocol == PortProtocol.Tcp && port.Number == address.Port);
        }
        catch (Win32Exception)
        {
            return true;
        }
    }

    private static string? Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
            return null;
        }
        catch (Win32Exception problem)
        {
            return $"{target} can't be opened. {problem.Message}";
        }
    }
}
