using Kitbelt.Core;
using Kitbelt.Tools.Versions;

namespace Kitbelt.Tools.Tests;

public sealed class ToolVersionsToolTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("v24.1.0", "24.1.0")]
    [InlineData("Python 3.13.2", "3.13.2")]
    [InlineData("openjdk version \"1.8.0_392\"", "1.8.0_392")]
    [InlineData("11.0.100-rc.1.26123.4", "11.0.100-rc.1.26123.4")]
    [InlineData("ffmpeg version 7.1-full_build-www.example.com", "7.1")]
    [InlineData("go version go1.26.1 windows/amd64", "1.26.1")]
    [InlineData("git version 2.56.1.windows.1", "2.56.1")]
    [InlineData("gcc.exe (x86_64-posix-seh-rev0) 13.1.0", "13.1.0")]
    [InlineData("no number", null)]
    public void Finds_the_version(string text, string? version) => Assert.Equal(version, VersionText.In(text));

    [Fact]
    public void Shows_the_first_one_on_the_path_as_the_one_that_runs()
    {
        var first = Add("one", "node.exe");
        var second = Add("two", "node.exe");
        var manager = Add("two", "npm.cmd");

        var sections = List([.. new[] { first, second }.Select(file => Path.GetDirectoryName(file)!)], []);

        Assert.Equal(
            [$"Languages: Node.js {first}", $"Package managers and other tools: npm {manager}", $"Also installed: Node.js {second}"],
            sections.Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => $"{row.Name} {row.Detail}"))}"));
    }

    [Fact]
    public void Names_a_version_only_once()
    {
        var running = Add("v24", "node.exe");
        var folder = Path.GetDirectoryName(running)!;
        InstalledVersion[] others = [new("Node.js", "24.1.0", folder), new("Node.js", "22.3.0", Path.Combine(_root, "v22"))];

        var also = List([folder], others).Single(section => section.Name == "Also installed");
        Assert.Equal(["22.3.0"], also.Rows.Select(row => row.Mark));
    }

    [Fact]
    public void Tells_when_a_link_to_the_store_hides_a_real_program()
    {
        var link = Add(@"Microsoft\WindowsApps", "python.exe");
        var folder = Path.GetDirectoryName(link)!;

        Assert.Empty(ToolVersionsTool.List([folder], [], (_, _) => null));
        Assert.Equal(
            ["opens the Microsoft Store", "3.13.2"],
            ToolVersionsTool.List([folder], [new("Python", "3.13.2", @"C:\Python313")], (_, _) => null)
                .SelectMany(section => section.Rows).Select(row => row.Mark));
    }

    [Fact]
    public void Reads_the_path_in_order_and_without_missing_folders()
    {
        var one = Directory.CreateDirectory(Path.Combine(_root, "one")).FullName;
        var two = Directory.CreateDirectory(Path.Combine(_root, "two")).FullName;

        Assert.Equal([one, two], ProgramPlaces.Folders($@"{one}\;""{two}"";relative;", null, $@"{_root}\missing;{one.ToUpperInvariant()}"));
    }

    [Fact]
    public void Finds_what_a_version_manager_keeps_with_the_newest_first()
    {
        foreach (var name in new[] { "v9.1.0", "v22.3.0", "v10.0.0" })
        {
            Add(name, "node.exe");
        }

        Directory.CreateDirectory(Path.Combine(_root, "v30.0.0"));

        Assert.Equal(["22.3.0", "10.0.0", "9.1.0"], ProgramPlaces.Versions("Node.js", _root, "node.exe").Select(version => version.Version));
    }

    [Fact]
    public void Asks_a_real_program_and_gives_up_on_a_file_that_is_none()
    {
        var script = Add("tools", "deno.cmd");
        File.WriteAllText(script, "@echo deno 2.9.1 (stable) %1");
        Assert.Equal("2.9.1", VersionReader.Read(script, "--version"));

        Assert.Null(VersionReader.Read(Add("tools", "bun.exe"), "--version"));
    }

    private static IReadOnlyList<ListSection> List(IReadOnlyList<string> folders, IReadOnlyList<InstalledVersion> others) =>
        ToolVersionsTool.List(folders, others, (_, _) => "24.1.0");

    private string Add(string folder, string name)
    {
        var file = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, folder)).FullName, name);
        File.WriteAllText(file, "");
        return file;
    }
}
