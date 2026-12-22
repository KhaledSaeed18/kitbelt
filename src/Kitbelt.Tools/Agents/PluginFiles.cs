using static Kitbelt.Tools.Agents.AgentNames;

namespace Kitbelt.Tools.Agents;

/// <param name="Id">Its name and where it is from, such as "tidy@market".</param>
/// <param name="Project">The folder it was installed for, or null when it is for all projects.</param>
/// <param name="Folder">Where its files are.</param>
internal sealed record InstalledPlugin(string Id, string? Project, string Folder);

/// <summary>The list that Claude Code keeps. A plugin is in it once for each place it was installed for.</summary>
internal sealed record InstalledPlugins(IReadOnlyList<InstalledPlugin> All)
{
    public static InstalledPlugins From(string text) => new(
    [
        .. from plugin in SettingsFiles.Json(text).ValueOf("plugins").Entries()
           from one in plugin.Value.Items()
           let folder = AgentFiles.Folder(one.TextOf("installPath"))
           where folder is not null
           select new InstalledPlugin(plugin.Name, AgentFiles.Folder(one.TextOf("projectPath")), folder),
    ]);
}

/// <summary>
/// Finds what others wrote and Claude Code installed: plugins, and the skills synced from claude.ai. Nobody edits
/// their skills here, so each is one row with their number.
/// </summary>
internal static class PluginFiles
{
    public static IEnumerable<AgentItem> ForAll(AgentHomes homes, SettingsFiles files)
    {
        var installed = Installed(homes, files);
        var settings = ClaudeSettings.ForAll(homes, files);
        var path = ListOf(homes);

        return
        [
            .. installed?.Problem is { } problem
                ? [new AgentItem(AgentItemKind.Plugin, Path.GetFileName(path), path) { Agents = [Claude], About = problem }]
                : Items(installed?.Value?.All.Where(plugin => plugin.Project is null), [settings]),
            .. Synced(Path.Combine(homes.Claude, "skills", "synced")),
        ];
    }

    public static IEnumerable<AgentItem> In(AgentPlace place, AgentHomes homes, SettingsFiles files) =>
        Items(
            Installed(homes, files)?.Value?.All.Where(plugin => place.Folder.Equals(plugin.Project, StringComparison.OrdinalIgnoreCase)),
            [.. ClaudeSettings.For(place, homes, files)]);

    /// <summary>The folders that plugins were installed for.</summary>
    public static IEnumerable<string> Projects(AgentHomes homes, SettingsFiles files) =>
        Installed(homes, files)?.Value?.All.Select(plugin => plugin.Project).OfType<string>() ?? [];

    private static SettingsFile<InstalledPlugins>? Installed(AgentHomes homes, SettingsFiles files) =>
        files.Read(ListOf(homes), InstalledPlugins.From);

    private static string ListOf(AgentHomes homes) => Path.Combine(homes.Claude, "plugins", "installed_plugins.json");

    private static IEnumerable<AgentItem> Items(IEnumerable<InstalledPlugin>? plugins, ClaudeSettingsFile[] settings) =>
        from plugin in plugins ?? []
        where AgentPlaces.IsOnThisPc(plugin.Folder) && Directory.Exists(plugin.Folder)
        let count = SkillFiles.CountIn(Path.Combine(plugin.Folder, "skills")) + InstructionFiles.MarkdownIn(plugin.Folder, "commands").Count()
        select new AgentItem(AgentItemKind.Plugin, AgentFiles.Short(plugin.Id.Split('@')[0]), plugin.Folder)
        {
            Agents = [Claude],
            About = Skills(count),
            // One that no settings mention stays off.
            IsOff = settings.Select(file => file.Value?.Plugins.TryGetValue(plugin.Id, out var isOn) == true ? isOn : (bool?)null)
                .FirstOrDefault(isOn => isOn is not null) != true,
            IsFolder = true,
        };

    /// <summary>Each account has a folder of its own in there.</summary>
    private static IEnumerable<AgentItem> Synced(string folder)
    {
        var count = Directory.Exists(folder)
            ? Directory.EnumerateDirectories(folder).Where(account => Path.GetFileName(account)[0] != '.').Sum(SkillFiles.CountIn)
            : 0;

        return count == 0
            ? []
            : [new AgentItem(AgentItemKind.Skill, "Synced from claude.ai", folder) { Agents = [Claude], About = Skills(count), IsFolder = true }];
    }

    private static string? Skills(int count) => count switch
    {
        0 => null,
        1 => "1 skill",
        _ => $"{count} skills",
    };
}
