using System.Collections.Specialized;

namespace Kitbelt.Core.Tests;

public class ListLinesTests
{
    private readonly ListLines _lines = [];

    [Theory]
    [InlineData("a:1,2 b:3", "a:1,2 b:3")]
    [InlineData("a:1,2 b:3", "a:2 b:3")]
    [InlineData("a:1,2 b:3", "b:3")]
    [InlineData("a:1,2 b:3", "a:2,1,4 c:5 b:3")]
    [InlineData("a:1,2 b:3", "b:2 a:3,1")]
    [InlineData("a:1,2 b:3", "")]
    [InlineData("", "a:1")]
    public void Always_shows_the_latest_list(string before, string after)
    {
        _lines.Show(List(before));
        var kept = _lines.ToDictionary(line => line.Key);

        _lines.Show(List(after));

        Assert.Equal(after, Text());
        Assert.All(_lines, line => Assert.Same(kept.GetValueOrDefault(line.Key, line), line));
    }

    [Fact]
    public void Changes_only_the_text_of_a_line_that_stays()
    {
        _lines.Show([new("a", "shop", [new("1", "node") { Value = "10 MB" }])]);
        var moves = new List<NotifyCollectionChangedAction>();
        _lines.CollectionChanged += (_, change) => moves.Add(change.Action);
        var changed = 0;
        _lines[1].PropertyChanged += (_, _) => changed++;

        _lines.Show([new("a", "shop", [new("1", "node") { Value = "20 MB" }])]);
        _lines.Show([new("a", "shop", [new("1", "node") { Value = "20 MB", Numbers = [3000] }])]);

        Assert.Empty(moves);
        Assert.Equal(1, changed);
        Assert.Equal("20 MB", _lines[1].Row!.Value);
        Assert.Equal([3000], _lines[1].Row!.Numbers);
    }

    [Fact]
    public void Reads_a_line_out_loud()
    {
        _lines.Show([new("a", "shop", [new("1", "node") { Mark = "Port 3000", Value = "10 MB" }, new("2", "git")])]);

        Assert.Equal(["shop", "node, Port 3000, 10 MB", "git"], _lines.Select(line => line.ToString()));
    }

    private static ListSection[] List(string text) =>
    [
        .. text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(section => section.Split(':'))
            .Select(parts => new ListSection(
                parts[0], parts[0], [.. parts[1].Split(',').Select(id => new ListRow(id, id))])),
    ];

    private string Text() => string.Concat(_lines.Select((line, i) =>
        line.Section is { } section ? (i > 0 ? " " : "") + section.Id + ":"
        : (_lines[i - 1].Row is null ? "" : ",") + line.Row!.Id));
}
