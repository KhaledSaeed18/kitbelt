using Kitbelt.Core;
using Kitbelt.Tools.Copied;

namespace Kitbelt.Tools.Tests;

public class CopiedToolTests
{
    private static readonly DateTime Now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_newest_is_first()
    {
        var rows = Rows(new("1", Now.AddMinutes(-5), "older"), new("2", Now.AddMinutes(-1), "newer"));

        Assert.Equal(["newer", "older"], rows.Select(row => row.Name));
        Assert.Equal("1 minute ago", rows[0].Value);
    }

    [Theory]
    [InlineData("short", "short", null)]
    [InlineData("  one\r\n\ttwo\r\n", "one two", "2 lines, 13 characters")]
    [InlineData(" \r\n ", "Only spaces and line breaks", null)]
    public void A_text_is_one_line(string text, string name, string? size)
    {
        var row = Rows(new CopiedThing("1", Now, text)).Single();

        Assert.Equal((name, size, text), (row.Name, row.Detail, row.FoundBy));
    }

    [Fact]
    public void The_size_tells_that_there_is_more() =>
        Assert.Equal("1,500 characters", Rows(new CopiedThing("1", Now, new string('a', 1500))).Single().Detail);

    [Fact]
    public void A_search_looks_into_the_whole_text()
    {
        var source = new Copied(new("1", Now, new string('a', 5000) + " needle"), new("2", Now, "else"), new("3", Now, null));

        Assert.Equal("1", ListSearch.Find(CopiedTool.List(source, Now), "NEEDLE").Single().Rows.Single().Id);
    }

    [Fact]
    public async Task Pastes_copies_and_removes()
    {
        var source = new Copied(new CopiedThing("1", Now, "text"));
        var row = CopiedTool.List(source, Now)[0].Rows[0];

        Assert.Equal(["Paste as plain text", "Copy", "Remove from the history"], row.More.Select(action => action.Name));

        var paste = Assert.IsType<PutAction>(row.Main);
        var plain = Assert.IsType<PutAction>(row.More[0]);
        var copy = Assert.IsType<PutAction>(row.More[1]);
        Assert.Equal([true, true, false], [paste.IsPasted, plain.IsPasted, copy.IsPasted]);

        await paste.Put();
        await plain.Put();
        await copy.Put();
        Assert.True(((DoAction)row.More[2]).Run().Worked);
        Assert.Equal(["put 1", "put 1 plain", "put 1", "remove 1"], source.Asked);
    }

    [Fact]
    public void A_picture_has_no_plain_text()
    {
        var row = Rows(new CopiedThing("1", Now, null)).Single();

        Assert.Equal("Picture", row.Name);
        Assert.Equal(["Copy", "Remove from the history"], row.More.Select(action => action.Name));
    }

    [Fact]
    public void Says_when_windows_has_no_history()
    {
        var row = CopiedTool.List(new Copied(null), Now).Single().Rows.Single();

        Assert.Equal(new OpenAction("Open settings", "ms-settings:clipboard"), row.Main);
        Assert.Empty(CopiedTool.List(new Copied(), Now));
    }

    private static IReadOnlyList<ListRow> Rows(params CopiedThing[] things) => CopiedTool.List(new Copied(things), Now).Single().Rows;

    private sealed class Copied(params CopiedThing[]? things) : ICopiedThings
    {
        public List<string> Asked { get; } = [];

        public IReadOnlyList<CopiedThing>? Read() => things;

        public Task<string?> Put(CopiedThing thing, bool isPlain)
        {
            Asked.Add($"put {thing.Id}{(isPlain ? " plain" : "")}");
            return Task.FromResult<string?>(null);
        }

        public void Remove(CopiedThing thing) => Asked.Add($"remove {thing.Id}");
    }
}
