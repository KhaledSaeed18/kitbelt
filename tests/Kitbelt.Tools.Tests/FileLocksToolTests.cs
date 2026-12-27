using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Locks;

namespace Kitbelt.Tools.Tests;

public class FileLocksToolTests
{
    private static readonly Snapshot Sample = new(
    [
        new(1, "node", DateTime.UnixEpoch) { Command = "node server.js" },
        new(2, "explorer", DateTime.UnixEpoch),
        new(4, "System", DateTime.UnixEpoch) { IsProtected = true },
    ]);

    [Theory]
    [InlineData("\"C:\\code\\my shop\\\" ", @"C:\code\my shop")]
    [InlineData(@"C:\code\shop\..\blog", @"C:\code\blog")]
    [InlineData(@"D:\", @"D:\")]
    [InlineData("  ", null)]
    public void Reads_a_path_as_it_is_copied(string typed, string? path) => Assert.Equal(path, FileLocksTool.PathIn(typed));

    [Fact]
    public void Shows_what_a_program_holds_and_offers_to_end_it()
    {
        var section = Assert.Single(Answer(new FileUser(1, [@"C:\shop", @"C:\shop\a.log", @"C:\shop\b\c.log"])).Sections);
        var row = Assert.Single(section.Rows);

        Assert.Equal((@"C:\shop", "node"), (section.Note, row.Name));
        Assert.Equal(@"a.log and 1 more", row.Detail);
        Assert.NotNull(Assert.IsType<DoAction>(row.Main).Question);
        Assert.Equal("C:\\shop\nC:\\shop\\a.log\nC:\\shop\\b\\c.log", Assert.IsType<CopyAction>(row.More[0]).Text);
    }

    [Fact]
    public void Never_offers_to_end_windows_or_the_taskbar()
    {
        var sections = Answer(new(2, [@"C:\shop"]), new(4, [@"C:\shop\a.log"])).Sections;

        Assert.Equal(["Programs that use it", "Out of reach"], sections.Select(section => section.Name));
        Assert.All(sections.SelectMany(section => section.Rows), row => Assert.Null(row.Main));
    }

    [Fact]
    public void Leaves_out_a_program_that_has_ended() => Assert.Empty(Answer(new FileUser(99, [@"C:\shop"])).Sections);

    [Theory]
    [InlineData("", "You see which programs")]
    [InlineData(@"C:\there\is\nothing here", "There is no file or folder C:")]
    public void Says_what_to_do_without_a_file(string typed, string start) =>
        Assert.StartsWith(start, FileLocksTool.Tool.Answer!(typed, new Dictionary<string, string>(), CancellationToken.None).Nothing, StringComparison.Ordinal);

    private static ListAnswer Answer(params FileUser[] users) => FileLocksTool.Answer(@"C:\shop", new(users, IsComplete: true), Sample);
}
