using Kitbelt.Core;

namespace Kitbelt.Tools.Tests;

/// <summary>
/// The limits that keep Kitbelt easy to find your way around, however many tools it holds.
/// They check the built-in tools, and a local tool list when there is one.
/// </summary>
public class SimplicityTests
{
    private const int MaxMenuEntries = 10;
    private const int MaxToolsInSection = 7;

    public static TheoryData<string> Lists
    {
        get
        {
            var lists = new TheoryData<string> { "built-in" };

            if (LocalList() is { } path)
            {
                lists.Add(path);
            }

            return lists;
        }
    }

    [Fact]
    public void The_menu_stays_short()
    {
        const int home = 1;

        Assert.InRange(home + ToolGroups.All.Count, 1, MaxMenuEntries);
    }

    [Theory, MemberData(nameof(Lists))]
    public void Sections_stay_short(string list)
    {
        var catalog = Catalog(list);

        Assert.All(
            catalog.Groups.SelectMany(catalog.SectionsIn),
            section => Assert.True(
                section.Tools.Count <= MaxToolsInSection,
                $"\"{section.Name}\" has {section.Tools.Count} tools."));
    }

    [Theory, MemberData(nameof(Lists))]
    public void A_group_with_several_sections_names_them_all(string list)
    {
        var catalog = Catalog(list);

        Assert.All(
            catalog.Groups.Select(catalog.SectionsIn).Where(sections => sections.Count > 1),
            sections => Assert.DoesNotContain(sections, section => section.Name is null));
    }

    [Theory, MemberData(nameof(Lists))]
    public void Every_tool_is_two_clicks_away(string list)
    {
        var catalog = Catalog(list);
        var onGroupPages = catalog.Groups.SelectMany(catalog.SectionsIn).SelectMany(section => section.Tools);

        Assert.Equal(catalog.Tools.OrderBy(tool => tool.Id), onGroupPages.OrderBy(tool => tool.Id));
    }

    [Theory, MemberData(nameof(Lists))]
    public void Search_puts_a_tool_first_for_its_name_and_other_words(string list)
    {
        var tools = Tools(list);
        var search = new ToolSearch(tools);

        Assert.All(
            tools.SelectMany(tool => tool.OtherWords.Prepend(tool.Name), (tool, words) => (tool, words)),
            expected =>
            {
                var first = search.Find(expected.words).FirstOrDefault();
                Assert.True(
                    first == expected.tool,
                    $"\"{expected.words}\" finds {first?.Name ?? "nothing"} instead of {expected.tool.Name}.");
            });
    }

    [Theory, MemberData(nameof(Lists))]
    public void Four_letters_are_enough_to_see_a_tool(string list)
    {
        var tools = Tools(list);
        var search = new ToolSearch(tools);

        Assert.All(tools, tool =>
        {
            var typed = tool.Name[..Math.Min(4, tool.Name.Length)];
            Assert.True(search.Find(typed).Contains(tool), $"\"{typed}\" doesn't show {tool.Name}.");
        });
    }

    [Theory, MemberData(nameof(Lists))]
    public void Every_tool_has_a_command_of_its_own(string list)
    {
        var commands = Tools(list).Select(tool => tool.Command).ToArray();

        Assert.All(commands, command => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", command));
        Assert.Equal(commands.Distinct(), commands);
        Assert.DoesNotContain("help", commands);
    }

    [Fact]
    public void Options_of_a_tool_have_different_names() =>
        Assert.All(ToolList.All, tool =>
        {
            var names = tool.Options.Select(option => option.Id).Append((tool as TextTool)?.Field?.Id ?? "none").Append("help").ToArray();

            Assert.All(names, name => Assert.Matches("^[a-z]+(-[a-z]+)*$", name));
            Assert.Equal(names.Distinct(), names);
        });

    private static ToolCatalog Catalog(string list) => new(ToolGroups.All, Tools(list));

    private static IReadOnlyList<Tool> Tools(string list) =>
        list == "built-in" ? ToolList.All : ToolFile.Read(list);

    private static string? LocalList()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Kitbelt.slnx")))
            {
                var path = Path.Combine(folder.FullName, "docs", "navigation-draft.json");
                return File.Exists(path) ? path : null;
            }
        }

        return null;
    }
}
