using Kitbelt.Core;
using Kitbelt.Tools.Links;

namespace Kitbelt.Tools.Tests;

public sealed class LinksToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    private LinkFile File => new(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("https://example.com/a?b=1&c", "https://example.com/a?b=1&c")]
    [InlineData(" example.com/board ", "https://example.com/board")]
    [InlineData("localhost:3000/admin", "http://localhost:3000/admin")]
    [InlineData("localhost", "http://localhost")]
    [InlineData("192.168.1.1", "http://192.168.1.1")]
    [InlineData("example.com:8080", "https://example.com:8080")]
    [InlineData("ms-settings:display", "ms-settings:display")]
    [InlineData("mailto:ada@example.com", "mailto:ada@example.com")]
    [InlineData(@"""C:\My work\plan.xlsx""", @"C:\My work\plan.xlsx")]
    [InlineData(@"\\server\share", @"\\server\share")]
    [InlineData("board", null)]
    [InlineData("two words.com", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("https://", null)]
    [InlineData(@"work\plan", null)]
    [InlineData("", null)]
    public void Reads_what_people_type(string typed, string? target) => Assert.Equal(target, LinkTarget.Read(typed));

    [Theory]
    [InlineData("https://www.example.com/board", "example.com")]
    [InlineData(@"C:\Work\", "Work")]
    [InlineData(@"C:\", @"C:\")]
    [InlineData("ms-settings:display", "ms-settings:display")]
    public void A_link_without_a_name_gets_one(string target, string name) => Assert.Equal(name, LinksTool.NameFrom(target));

    [Fact]
    public void Saves_changes_and_deletes_a_link()
    {
        Assert.Null(LinksTool.Save("Board", "example.com/board", File, null));
        Assert.Contains("already", LinksTool.Save("board", "example.org", File, null));

        var row = Row();
        Assert.Equal(("Board", new OpenAction("Open", "https://example.com/board")), (row.Name, row.Main));

        var draft = row.More.OfType<EditAction>().Single().Start();
        Assert.Null(draft.Save("Team board", draft.Text));
        Assert.Equal("Team board", Row().Name);

        var result = Row().More.OfType<DoAction>().Single().Run();
        Assert.Empty(LinksTool.List(File));
        Assert.True(result.Next!.Run().Worked);
        Assert.Equal("Team board", Row().Name);
    }

    [Fact]
    public void A_folder_opens_as_a_folder()
    {
        Assert.Null(LinksTool.Save("", _folder, File, null));

        Assert.Equal(_folder + @"\", Assert.IsType<OpenAction>(Row().Main).Target);
    }

    [Fact]
    public void A_target_written_by_hand_that_means_nothing_can_only_be_changed()
    {
        Write("""{ "Board": "somewhere", "Nothing": null }""");

        Assert.All(LinksTool.List(File).Single().Rows, row => Assert.Equal("Edit", row.Main!.Name));
        Assert.All(File.Read(), link => Assert.False(link.IsUsable));
    }

    [Fact]
    public void A_file_with_a_mistake_is_never_overwritten()
    {
        Write("{ not json");

        Assert.Contains("mistake on line 1", LinksTool.Save("Board", "example.com", File, null));
        Assert.Equal("Open file", Row().Main!.Name);
        Assert.Equal("{ not json", System.IO.File.ReadAllText(Path.Combine(_folder, "links.json")));
    }

    [Fact]
    public void The_file_is_easy_to_read()
    {
        LinksTool.Save("Käse & Co", "https://example.com/?a=1&b=2", File, null);

        Assert.Contains("\"Käse & Co\": \"https://example.com/?a=1&b=2\"", System.IO.File.ReadAllText(Path.Combine(_folder, "links.json")));
    }

    private ListRow Row() => LinksTool.List(File).Single().Rows.Single();

    private void Write(string text) => System.IO.File.WriteAllText(Path.Combine(_folder, "links.json"), text);
}
