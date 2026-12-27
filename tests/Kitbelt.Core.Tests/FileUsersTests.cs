using System.Diagnostics;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class FileUsersTests
{
    [Theory]
    [InlineData(60)]
    // Without time for single files it looks at all programs, as in a very large folder.
    [InlineData(0)]
    public void Finds_a_program_by_its_folder_and_by_its_open_file(int seconds)
    {
        using var folder = new TemporaryFolder();
        var inside = folder.Add("shop", "node_modules");
        var file = Path.Combine(inside, "locked.txt");
        File.WriteAllText(file, "");

        // It works in the folder, and writes to the file until its input ends.
        using var other = Process.Start(new ProcessStartInfo("cmd.exe", ["/d", "/c", "echo ready & sort > locked.txt"])
        {
            WorkingDirectory = inside,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;

        try
        {
            other.StandardOutput.ReadLine();

            // The file is opened right after that.
            Assert.True(SpinWait.SpinUntil(() => IdsOf(file).Contains(other.Id), TimeSpan.FromSeconds(10)));

            Assert.Equal(seconds > 0, FileUsers.Of(folder.Path, TimeSpan.FromSeconds(seconds), CancellationToken.None).IsComplete);

            var user = Assert.Single(
                FileUsers.Of(folder.Path, TimeSpan.FromSeconds(seconds), CancellationToken.None).Users,
                user => user.ProcessId == other.Id);
            Assert.Contains(inside, user.Paths);
            Assert.Contains(file, user.Paths);
        }
        finally
        {
            other.StandardInput.Close();
            other.WaitForExit();
        }

        Assert.DoesNotContain(other.Id, IdsOf(folder.Path));

        static IEnumerable<int> IdsOf(string path) => FileUsers.Of(path, CancellationToken.None).Users.Select(user => user.ProcessId);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(0)]
    public void Finds_a_program_that_runs_from_the_folder(int seconds)
    {
        using var folder = new TemporaryFolder();
        var copy = Path.Combine(folder.Path, "copy.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "sort.exe"), copy);

        using var other = Process.Start(new ProcessStartInfo(copy)
        {
            WorkingDirectory = Environment.SystemDirectory,
            CreateNoWindow = true,
            RedirectStandardInput = true,
        })!;

        try
        {
            Assert.True(SpinWait.SpinUntil(
                () => FileUsers.Of(folder.Path, TimeSpan.FromSeconds(seconds), CancellationToken.None).Users.Any(user => user.ProcessId == other.Id),
                TimeSpan.FromSeconds(10)));
        }
        finally
        {
            other.StandardInput.Close();
            other.WaitForExit();
        }
    }

    [Fact]
    public void Leaves_out_what_only_this_program_uses()
    {
        using var folder = new TemporaryFolder();
        using var own = File.Create(Path.Combine(folder.Path, "own.txt"));

        Assert.DoesNotContain(FileUsers.Of(own.Name, CancellationToken.None).Users, user => user.ProcessId == Environment.ProcessId);
    }

    [Fact]
    public void Stops_when_told()
    {
        using var folder = new TemporaryFolder();
        Assert.ThrowsAny<OperationCanceledException>(() => FileUsers.Of(folder.Path, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void A_missing_file_has_no_users() =>
        Assert.Empty(FileUsers.Of(@"C:\there\is\nothing here", CancellationToken.None).Users);
}
