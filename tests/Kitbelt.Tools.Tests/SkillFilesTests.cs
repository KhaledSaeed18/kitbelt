using System.Runtime.Versioning;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class SkillFilesTests : IDisposable
{
    private const string Release = "---\nname: release\ndescription: Prepares a release\n---\nText";

    private readonly AgentFolder _pc = new();
    private readonly SettingsFiles _files = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Finds_the_skills_of_a_project()
    {
        _pc.Write("me/shop/.claude/skills/release/SKILL.md", Release);
        _pc.Write("me/shop/.claude/skills/empty/README.md");
        _pc.Write("me/shop/.claude/skills/synced/SKILL.md");
        _pc.Write("me/shop/.claude/commands/web/deploy.md", "---\ndescription: Deploys it\nname: other\n---");
        _pc.Write("me/shop/.agents/skills/check/SKILL.md", "No start");
        _pc.Write("me/shop/.opencode/skills/review.md", "---\ndescription: Reviews\n---");
        _pc.Write("me/shop/.opencode/skills/team/deep/SKILL.md", "---\nname: Deep one\n---");
        _pc.Write("me/shop/.opencode/skills/team/deep/more/SKILL.md");

        Assert.Equal(
            [
                "release: Claude Code, OpenCode, Prepares a release",
                "web:deploy: Claude Code, Deploys it",
                "check: Codex, OpenCode",
                "review: OpenCode, Reviews",
                "Deep one: OpenCode",
            ],
            In("me/shop"));
        Assert.Equal(["release: OpenCode, Prepares a release", "check: OpenCode", "review: OpenCode, Reviews", "Deep one: OpenCode"], In("me/shop", isStart: false));
    }

    [Fact]
    public void Finds_the_skills_for_all_projects()
    {
        _pc.Write("me/.claude/skills/a/SKILL.md");
        _pc.Write("me/.claude/skills/synced/b/SKILL.md");
        _pc.Write("me/.claude/commands/c.md");
        _pc.Write("me/.agents/skills/d/SKILL.md");
        _pc.Write("me/.codex/skills/e/SKILL.md");
        _pc.Write("me/.codex/skills/.system/f/SKILL.md");
        _pc.Write("me/.config/opencode/skills/g/SKILL.md");

        Assert.Equal(
            ["a: Claude Code, OpenCode", "c: Claude Code", "d: Codex, OpenCode", "e: Codex", "g: OpenCode"],
            SkillFiles.ForAll(_pc.Homes, _files).Select(Text));

        _pc.Write("work/skills/h/SKILL.md");
        Assert.Equal(
            ["h: Claude Code", "a: OpenCode", "d: Codex, OpenCode", "e: Codex", "g: OpenCode"],
            SkillFiles.ForAll(_pc.Homes with { Claude = _pc.PathOf("work") }, _files).Select(Text));
    }

    [Theory]
    [InlineData("me/.claude/skills")]
    [InlineData("me/.config/opencode/skills")]
    [SupportedOSPlatform("windows")]
    public void A_folder_that_cant_be_opened_hides_only_itself(string locked)
    {
        _pc.Write("me/.claude/skills/a/SKILL.md");
        _pc.Write("me/.config/opencode/skills/b/SKILL.md");
        _pc.Write("me/.agents/skills/c/SKILL.md");

        using (_pc.Lock(locked))
        {
            var found = SkillFiles.ForAll(_pc.Homes, _files).Select(item => item.Name).ToArray();

            Assert.Contains("c", found);
            Assert.Equal(2, found.Length);
        }
    }

    [Fact]
    public async Task A_start_that_is_nested_without_end_doesnt_hold_up_the_list()
    {
        var text = $"---\nmetadata: {new string('[', 100_000)}\nname: \"release\"\ndescription: 'Prepares a release'\n---";

        var start = await Task.Run(() => SkillStart.From(text)).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(new SkillStart("release", "Prepares a release"), start);
    }

    [Theory]
    [InlineData("---\ndescription: >\n  Two\n  lines\nother: [1, 2]\n---", null, "Two lines")]
    [InlineData("---\nother:\n  description: wrong\ndescription: \"right: one\"\n---", null, "right: one")]
    [InlineData("---\nname: a\ndescription: Use it when: always\n---", "a", "Use it when: always")]
    [InlineData("---\r\nname: a\r\ndescription: b\r\n---\r\n", "a", "b")]
    [InlineData("---\nname: a", "a", null)]
    [InlineData("---\nname: [a]\ndescription:\n---", "[a]", null)]
    [InlineData("---\n- a\n---", null, null)]
    [InlineData("---\n---", null, null)]
    [InlineData("name: a", null, null)]
    [InlineData("", null, null)]
    [InlineData("---\n!<%> \"\\ud83d\": {{{\nname: a\n---", "a", null)]
    public void Reads_the_start(string text, string? name, string? description) =>
        Assert.Equal(new SkillStart(name, description), SkillStart.From(text));

    [Fact]
    public void Follows_a_folder_that_is_a_link()
    {
        _pc.Write("me/shop/.agents/skills/release/SKILL.md", Release);
        Directory.CreateDirectory(_pc.PathOf("me/shop/.claude/skills"));

        // A junction, because a symbolic link needs Developer Mode or an administrator.
        var link = _pc.PathOf("me/shop/.claude/skills/release");
        using var made = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe")
        {
            Arguments = $"/c mklink /J \"{link}\" \"{_pc.PathOf("me/shop/.agents/skills/release")}\"",
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        made.WaitForExit();

        try
        {
            Assert.Equal(["release: Claude Code, OpenCode, Prepares a release", "release: Codex, OpenCode, Prepares a release"], In("me/shop"));
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    private string[] In(string folder, bool isStart = true) => [.. SkillFiles.In(_pc.Place(folder, isStart), _files).Select(Text)];

    private static string Text(AgentItem item) => $"{item.Name}: {string.Join(", ", item.About is null ? item.Agents : [.. item.Agents, item.About])}";
}
