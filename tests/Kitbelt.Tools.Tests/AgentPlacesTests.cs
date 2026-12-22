using Kitbelt.Core.Processes;
using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public sealed class AgentPlacesTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private readonly string _root = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Knows_the_usual_folders_and_the_chosen_ones()
    {
        Assert.Equal(
            new AgentHomes(@"C:\me", @"C:\me\.claude", @"C:\me\.claude.json", @"C:\me\.codex", @"C:\me\.config\opencode"),
            AgentHomes.Find(@"C:\me", _ => ""));

        Assert.Equal(
            new AgentHomes(@"C:\me", @"D:\claude", @"D:\claude\.claude.json", @"D:\codex", @"D:\config\opencode"),
            AgentHomes.Find(@"C:\me", name => name switch
            {
                "CLAUDE_CONFIG_DIR" => "D:/claude/",
                "CODEX_HOME" => @"D:\codex",
                _ => @"D:\config",
            }));
    }

    [Fact]
    public void Puts_the_last_used_first_and_adds_the_folders_above()
    {
        var home = Folder("me");
        var old = Folder("me", "code", "old");
        var shop = Folder("me", "code", "shop");
        var notes = Folder("me", "notes");

        var places = AgentPlaces.Find(home, [Found(old, Now.AddDays(-9)), Found(shop, Now)], [notes.ToUpperInvariant().Replace('\\', '/'), Folder("me", "gone") + "x"]);

        Assert.Equal(
            [("shop", true), ("old", true), ("code", false), ("me", false), ("NOTES", true)],
            places.Select(place => (Path.GetFileName(place.Folder), place.IsStart)));
    }

    [Fact]
    public void Goes_up_to_the_drive_outside_of_the_home_folder()
    {
        var shop = Folder("code", "shop");

        var folders = AgentPlaces.Find(Folder("me"), [Found(shop, Now)], [@"C:\", @"\\server\share\x", "", "?"]).Select(place => place.Folder).ToArray();

        Assert.Equal(shop, folders[0]);
        Assert.Contains(_root, folders);
        Assert.DoesNotContain(folders, folder => Path.GetDirectoryName(folder) is null || folder.StartsWith(@"\\", StringComparison.Ordinal));
    }

    [Fact]
    public void Takes_a_folder_inside_a_repository_as_a_place_to_start()
    {
        var home = Folder("me");
        Folder("me", "shop", ".git");
        var web = Folder("me", "shop", "packages", "web");

        var places = AgentPlaces.Find(home, [], [web]).ToDictionary(place => Path.GetFileName(place.Folder), place => place.IsStart);

        Assert.Equal((true, true, true, false), (places["web"], places["packages"], places["shop"], places["me"]));
    }

    [Fact]
    public void Leaves_out_the_copies_that_claude_makes()
    {
        var copy = Folder("me", "shop", ".claude", "worktrees", "fix");

        Assert.Empty(AgentPlaces.Find(Folder("me"), [], [copy]));
    }

    [Fact]
    public void Stops_at_the_home_folder_when_an_agent_was_used_there()
    {
        var home = Folder("me");

        Assert.Equal([new AgentPlace(home, null, IsStart: true)], AgentPlaces.Find(home, [], [home]));
    }

    private string Folder(params string[] names) => Directory.CreateDirectory(Path.Combine([_root, .. names])).FullName;

    private static FoundProject Found(string folder, DateTime time) => new(new Project(folder), time);
}
