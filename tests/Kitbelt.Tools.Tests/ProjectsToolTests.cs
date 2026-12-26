using System.Net;
using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Projects;

namespace Kitbelt.Tools.Tests;

public class ProjectsToolTests
{
    private const string Shop = @"C:\code\shop";
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Snapshot Sample = new(
    [
        Running(1, "bash", @"C:\code\api", 10),
        Running(2, "claude", Shop, 200),
        Running(3, "claude", Shop, 100),
        Running(4, "node", Shop, 80, 3000, 3000, 9229),
        Running(5, "explorer", null, 50),
    ]);

    private static readonly FoundProject[] Found =
    [
        new(new Project(@"C:\CODE\shop"), Now),
        new(new Project(@"C:\code\old"), null),
        new(new Project(@"C:\code\wiki"), Now.AddDays(-3)),
        new(new Project(@"D:\wiki"), Now.AddDays(1)),
    ];

    [Fact]
    public void Shows_running_projects_first_and_the_last_used_ones_after() =>
        Assert.Equal(
            [@"Running: C:\code\shop, C:\code\api", @"Nothing running: D:\wiki, C:\code\wiki, C:\code\old"],
            List().Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => row.Id))}"));

    [Fact]
    public void Tells_what_runs()
    {
        var shop = Row(Shop);

        Assert.Equal("shop", shop.Name);
        Assert.Equal("Ports 3000, 9229", shop.Mark);
        Assert.Equal(@"node, claude (2) in C:\code\shop", shop.Detail);
        Assert.Equal("380 MB", shop.Value);
        Assert.Equal([3000, 9229], shop.Numbers);
    }

    [Fact]
    public void Shortens_a_long_list_of_programs()
    {
        static string? Detail(int count) =>
            ProjectsTool.List(new([.. Enumerable.Range(1, count).Select(i => Running(i, $"p{i}", Shop, 100 - i))]), [], Now, Start)[0].Rows[0].Detail;

        Assert.Equal(@"p1, p2, p3, p4, p5 in C:\code\shop", Detail(5));
        Assert.Equal(@"p1, p2, p3, p4 and 2 more in C:\code\shop", Detail(6));
    }

    [Fact]
    public void Tells_when_an_idle_project_was_used()
    {
        Assert.Equal("3 days ago", Row(@"C:\code\wiki").Value);
        Assert.Equal("now", Row(@"D:\wiki").Value);
        Assert.Null(Row(@"C:\code\old").Value);
    }

    [Fact]
    public void Offers_what_fits_a_project()
    {
        Assert.Equal(new OpenAction("Open folder", Shop + @"\"), Row(Shop).Main);
        Assert.Equal(
            ["Start it", "Show its processes", "Open localhost:3000", "Open localhost:9229", "Copy its path"],
            Row(Shop).More.Select(action => action.Name));
        Assert.Equal(new ShowAction("Show its processes", "ports", "shop"), Row(Shop).More[1]);
        Assert.Equal(["Start it", "Copy its path"], Row(@"C:\code\old").More.Select(action => action.Name));
    }

    [Theory]
    [InlineData("3000", 1)]
    [InlineData("claude", 1)]
    [InlineData("wiki", 2)]
    [InlineData(@"d:\", 1)]
    [InlineData("explorer", 0)]
    public void Finds_projects_by_what_is_shown(string typed, int count) =>
        Assert.Equal(count, ListSearch.Find(List(), typed).Sum(section => section.Rows.Count));

    [Fact]
    public void Reads_this_pc() =>
        Assert.Distinct(ProjectsTool.Tool.Read(new ToolOptions().Of(ProjectsTool.Tool))
            .SelectMany(section => section.Rows)
            .Select(row => row.Id.ToUpperInvariant()));

    private static IReadOnlyList<ListSection> List() => ProjectsTool.List(Sample, Found, Now, Start);

    private static IReadOnlyList<RowAction> Start(Project project) => [new CopyAction("Start it", project.Folder)];

    private static ListRow Row(string folder) =>
        List().SelectMany(section => section.Rows).Single(row => row.Id == folder);

    private static RunningProcess Running(int id, string name, string? project, long memory, params int[] ports) =>
        new(id, name, DateTime.UnixEpoch)
        {
            Memory = memory << 20,
            Project = project is null ? null : new Project(project),
            Ports = [.. ports.Select(port => new OpenPort(port, PortProtocol.Tcp, IPAddress.Loopback, id))],
        };
}
