using System.Diagnostics;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class ProgramsTests
{
    private static readonly DateTime Noon = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Programs Sample = new(
        [
            new(1, "explorer", Noon, 0),
            new(2, "WindowsTerminal", Noon.AddMinutes(1), 1),
            new(3, "pwsh", Noon.AddMinutes(2), 2),
            new(4, "codex", Noon.AddMinutes(3), 3),
            new(5, "codex", Noon.AddMinutes(4), 3),
            new(6, "claude", Noon.AddMinutes(5), 1),
            // Its parent ended, and a younger program has the number now.
            new(7, "claude", Noon.AddMinutes(-1), 2),
        ],
        id => id is 4 or 5 ? @"C:\code\shop" : null,
        () => new Dictionary<int, nint> { [1] = 100, [2] = 200 });

    [Theory]
    [InlineData(4, 200)]
    [InlineData(2, 200)]
    [InlineData(6, 0)]
    [InlineData(7, 0)]
    [InlineData(99, 0)]
    public void Finds_the_window_a_program_is_shown_in(int id, int window) => Assert.Equal(window, Sample.WindowOf(id));

    [Fact]
    public void Finds_the_newest_program_in_a_folder()
    {
        Assert.Equal(5, Sample.Find("Codex", @"c:\CODE\shop")?.Id);
        Assert.Equal(2, Sample.Count("Codex", @"c:\CODE\shop"));
        Assert.Null(Sample.Find("codex", @"C:\code"));
        Assert.Null(Sample.Find("claude", @"C:\code\shop"));
    }

    [Fact]
    public void Reads_what_runs_now()
    {
        using var self = Process.GetCurrentProcess();
        var programs = Programs.Take();
        var found = programs.Find(self.Id);

        Assert.Equal(self.StartTime.ToUniversalTime(), found?.Started);
        Assert.Contains("dotnet", programs.Find(found!.Parent)?.Name ?? "dotnet", StringComparison.OrdinalIgnoreCase);
        Assert.Equal(self.Id, programs.Find(self.ProcessName, Environment.CurrentDirectory)?.Id);
    }
}
