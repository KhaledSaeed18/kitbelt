using Kitbelt.Core;

namespace Kitbelt.Cli.Tests;

public class RowsTests
{
    private static readonly ListSection[] Sections =
    [
        new("shop", "shop", [new("1", "node") { Mark = "Port 3000", Value = "85 MB", Detail = "server.js\n--now", ExactNumber = 4120, Numbers = [3000] }])
        {
            Note = @"C:\shop",
        },
        new("other", "Other programs", [new("2", "explorer") { Value = "9 MB", ExactNumber = 12 }]),
    ];

    [Fact]
    public void Writes_a_line_for_each_row() =>
        Assert.Equal(
            """
            shop  C:\shop
              Port 3000  node      4120  85 MB  server.js --now

            Other programs
                         explorer    12   9 MB

            """.ReplaceLineEndings("\n"),
            Rows.Write(Sections, width: null));

    [Fact]
    public void Cuts_lines_only_for_a_window() =>
        Assert.All(Rows.Write(Sections, width: 30).Split('\n'), line => Assert.InRange(line.Length, 0, 29));

    [Fact]
    public void Leaves_out_columns_nobody_fills() =>
        Assert.Equal("a\n  b\n", Rows.Write([new("a", "a", [new("b", "b")])], width: null));

    [Fact]
    public void Searches_the_list_and_says_when_nothing_is_there()
    {
        var ports = new ListTool
        {
            Id = "ports",
            Name = "Ports",
            Description = "What runs",
            Group = ToolGroups.Projects,
            Icon = "\uE8A5",
            SearchHint = "Search",
            Read = _ => Sections,
            NothingFound = typed => $"Nothing on {typed}.",
        };

        Ran Run(params string[] typed) => Ran.Command(["ports", .. typed], tools: [ports]);

        Assert.Equal(0, Run().Code);
        Assert.Contains("node", Run("3000").Output);
        Assert.Contains("node", Run("port", "3000").Output);
        Assert.Equal(new Ran(1, "", "kitbelt ports: Nothing on 300.\n"), Run("300"));
    }

    [Fact]
    public void Leaves_out_the_command_itself()
    {
        var left = OwnProcess.Without(Sections, 12);

        Assert.Equal("shop", Assert.Single(left).Name);
    }
}
