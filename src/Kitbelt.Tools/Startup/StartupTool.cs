using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Tools.Admin;
using Microsoft.Win32;

namespace Kitbelt.Tools.Startup;

/// <summary>Something that Windows starts when the user signs in.</summary>
/// <param name="Name">What Windows calls it, which can be cryptic.</param>
/// <param name="Command">What it starts.</param>
/// <param name="Kind">Which of the switches of Windows is for it.</param>
internal sealed record StartupEntry(string Name, string Command, string Kind, bool IsForAll, bool IsOn);

/// <summary>Shows what starts with Windows, and switches it on and off.</summary>
public static class StartupTool
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static ListTool Tool { get; } = new()
    {
        Id = "startup",
        Name = "Startup programs",
        Description = "What starts with Windows, with an off switch",
        Group = ToolGroups.System,
        Icon = "\uE7E8",
        OtherWords = ["autostart", "boot", "login items", "autorun"],
        SearchHint = "Search by name or command",
        Read = _ => List(Read(), DescriptionOf),
        NothingFound = typed => $"Nothing found for \"{typed}\".",
    };

    private static List<StartupEntry> Read() =>
    [
        .. InRegistry(Registry.CurrentUser, Run, "Run", isForAll: false),
        .. InFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Registry.CurrentUser, isForAll: false),
        .. InRegistry(Registry.LocalMachine, Run, "Run", isForAll: true),
        .. InRegistry(Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32", isForAll: true),
        .. InFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), Registry.LocalMachine, isForAll: true),
    ];

    private static IEnumerable<StartupEntry> InRegistry(RegistryKey root, string path, string kind, bool isForAll)
    {
        using var key = root.OpenSubKey(path);

        foreach (var name in key?.GetValueNames() ?? [])
        {
            if (name.Length > 0 && key!.GetValue(name) is string { Length: > 0 } command)
            {
                yield return new(name, command, kind, isForAll, StartupSwitch.IsOn(root, kind, name));
            }
        }
    }

    private static IEnumerable<StartupEntry> InFolder(string folder, RegistryKey root, bool isForAll)
    {
        const string kind = "StartupFolder";

        return Directory.Exists(folder)
            ? new DirectoryInfo(folder).EnumerateFiles()
                .Where(file => !file.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                .Select(file => new StartupEntry(file.Name, file.FullName, kind, isForAll, StartupSwitch.IsOn(root, kind, file.Name)))
            : [];
    }

    /// <param name="describe">Returns the name that a program gives itself, or null.</param>
    internal static IReadOnlyList<ListSection> List(IReadOnlyList<StartupEntry> entries, Func<string, string?> describe)
    {
        var rows = entries
            .Select(entry => (Entry: entry, Name: NameOf(entry, describe)))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToLookup(row => row.Entry.IsOn, row => Row(row.Entry, row.Name));

        ListSection[] sections =
        [
            new("on", "Starts with Windows", [.. rows[true]]),
            new("off", "Turned off", [.. rows[false]]),
            new("store", "Apps from the Microsoft Store",
            [
                new("settings", "Startup apps in Settings")
                {
                    Detail = "Windows lets only its own settings change these",
                    Main = new OpenAction("Open", "ms-settings:startupapps"),
                },
            ]),
        ];

        return [.. sections.Where(section => section.Rows.Count > 0)];
    }

    private static ListRow Row(StartupEntry entry, string name) => new($"{entry.Kind} {entry.IsForAll} {entry.Name}", name)
    {
        Mark = entry.IsForAll ? "for all users" : null,
        Detail = entry.Command,
        FoundBy = entry.Name,
        Main = new DoAction(entry.IsOn ? "Turn off" : "Turn on", () => AdminChange.Result(
            StartupSwitch.Set(entry.IsForAll, entry.Kind, entry.Name, !entry.IsOn),
            entry.IsOn ? $"{name} no longer starts with Windows. If it runs now, it goes on." : $"{name} starts with Windows again.")),
        More =
        [
            .. ProgramIn(entry.Command) is { } program && Path.GetDirectoryName(program) is { } folder
                ? [OpenAction.ForFolder("Open its folder", folder)]
                : Array.Empty<RowAction>(),
            new CopyAction("Copy its command", entry.Command),
        ],
    };

    private static string NameOf(StartupEntry entry, Func<string, string?> describe) =>
        entry.Kind == "StartupFolder" ? Path.GetFileNameWithoutExtension(entry.Name)
        : ProgramIn(entry.Command) is { } program && describe(program) is { Length: > 0 } name ? name
        : entry.Name;

    /// <summary>The program in a command, with or without quotes around it. Null when it isn't a full path.</summary>
    internal static string? ProgramIn(string command)
    {
        var text = Environment.ExpandEnvironmentVariables(command.Trim());

        if (text.StartsWith('"'))
        {
            text = text[1..].Split('"')[0];
        }
        else if (text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) is var end and > 0)
        {
            // Without quotes, a path with spaces in it goes on to its ending.
            text = text[..(end + 4)];
        }

        return Path.IsPathFullyQualified(text) ? text : null;
    }

    private static string? DescriptionOf(string program)
    {
        try
        {
            return FileVersionInfo.GetVersionInfo(program).FileDescription?.Trim();
        }
        catch (IOException)
        {
            return null;
        }
    }
}
