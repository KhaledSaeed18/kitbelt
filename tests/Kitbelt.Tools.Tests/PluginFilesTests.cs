using System.Text.Json;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class PluginFilesTests : IDisposable
{
    private readonly AgentFolder _pc = new();
    private readonly SettingsFiles _files = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Shows_a_plugin_where_it_was_installed_for()
    {
        _pc.Write("me/plugins/tidy/2/skills/a/SKILL.md");
        _pc.Write("me/plugins/tidy/2/skills/b/SKILL.md");
        _pc.Write("me/plugins/tidy/2/commands/c.md");
        _pc.Write("me/plugins/tidy/1/skills/a/SKILL.md");
        _pc.Write("me/plugins/hooks/x.json");
        Installed(
            ("tidy@market", "me/plugins/tidy/1", "me/shop"),
            ("tidy@market", "me/plugins/tidy/2", null),
            ("only hooks@market", "me/plugins/hooks", null),
            ("gone@market", "me/plugins/gone", null));
        _pc.Write("me/.claude/settings.json", """{"enabledPlugins": {"tidy@market": true, "only hooks@market": false}}""");

        Assert.Equal(["tidy: Claude Code, 3 skills", "only hooks: Claude Code, off"], ForAll());
        Assert.Equal(["tidy: Claude Code, 1 skill"], In("me/shop"));
        Assert.Empty(In("me/other"));
        Assert.Equal([_pc.PathOf("me/shop")], PluginFiles.Projects(_pc.Homes, _files));
    }

    [Theory]
    [InlineData(null, null, "tidy: Claude Code, 1 skill, off")]
    [InlineData("true", null, "tidy: Claude Code, 1 skill")]
    [InlineData("true", "false", "tidy: Claude Code, 1 skill, off")]
    [InlineData("false", "true", "tidy: Claude Code, 1 skill")]
    [InlineData("5", "[]", "tidy: Claude Code, 1 skill, off")]
    public void The_settings_of_the_project_go_first(string? all, string? project, string expected)
    {
        _pc.Write("me/plugins/tidy/skills/a/SKILL.md");
        Installed(("tidy@market", "me/plugins/tidy", "me/shop"));

        foreach (var (file, isOn) in new[] { ("me/.claude/settings.json", all), ("me/shop/.claude/settings.json", project) })
        {
            if (isOn is not null)
            {
                _pc.Write(file, $$"""{"enabledPlugins": {"tidy@market": {{isOn}} } }""");
            }
        }

        Assert.Equal([expected], In("me/shop"));
    }

    [Fact]
    public void Counts_the_synced_skills()
    {
        Assert.Empty(ForAll());

        _pc.Write("me/.claude/skills/synced/account/a/SKILL.md");
        _pc.Write("me/.claude/skills/synced/account/b/SKILL.md");
        _pc.Write("me/.claude/skills/synced/.bucket/c/SKILL.md");

        Assert.Equal(["Synced from claude.ai: Claude Code, 2 skills"], ForAll());
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{"plugins": []}""")]
    [InlineData("""{"plugins": {"a": {}, "b": [5, {}, {"installPath": 5}, {"installPath": "\\\\server\\x"}, {"installPath": "\u0000"}]}}""")]
    public void Finds_nothing_in_other_values(string text)
    {
        _pc.Write("me/.claude/plugins/installed_plugins.json", text);

        Assert.Empty(ForAll());
    }

    private void Installed(params (string Id, string Folder, string? Project)[] plugins) =>
        _pc.Write("me/.claude/plugins/installed_plugins.json", JsonSerializer.Serialize(new
        {
            version = 2,
            plugins = plugins.GroupBy(plugin => plugin.Id).ToDictionary(same => same.Key, same => same.Select(plugin => new
            {
                scope = plugin.Project is null ? "user" : "project",
                projectPath = plugin.Project is null ? null : _pc.PathOf(plugin.Project),
                installPath = _pc.PathOf(plugin.Folder),
            })),
        }));

    private string[] ForAll() => [.. PluginFiles.ForAll(_pc.Homes, _files).Select(Text)];

    private string[] In(string folder) => [.. PluginFiles.In(_pc.Place(folder), _pc.Homes, _files).Select(Text)];

    private static string Text(AgentItem item) =>
        $"{item.Name}: {string.Join(", ", [.. item.Agents, .. new[] { item.About, item.IsOff ? "off" : null }.OfType<string>()])}";
}
