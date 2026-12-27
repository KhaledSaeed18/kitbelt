using Kitbelt.Core;
using Kitbelt.Tools.Recorder;

namespace Kitbelt.Tools.Tests;

public class RunRecorderToolTests
{
    private static readonly DateTime Start = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Shows_what_is_left_running_first_and_then_what_worked_most()
    {
        Recorded recording = new(1, "npm run build", @"C:\code\shop", Start, Start.AddSeconds(12.4), 1,
        [
            Process(10, "npm", busy: 1, seconds: 12),
            Process(11, "esbuild", busy: 30, seconds: 8),
            Process(12, "node", busy: 2, seconds: null),
        ]);

        var section = Assert.Single(RunRecorderTool.List([recording], Start.AddSeconds(60), TimeSpan.Zero));

        Assert.StartsWith("shop, ", section.Name, StringComparison.Ordinal);
        Assert.Equal("3 programs, 1 still running", section.Note);
        Assert.Equal(
            [
                "npm run build, ended with 1, 12 s",
                "node, still running, 2 s of work in 1 min 0 s",
                "esbuild, , 30 s of work in 8 s",
                "npm, , 1 s of work in 12 s",
            ],
            section.Rows.Select(row => $"{row.Name}, {row.Mark}, {row.Value}"));
        Assert.NotNull(Assert.IsType<DoAction>(section.Rows[1].Main).Question);
        Assert.Null(section.Rows[2].Main);
    }

    [Fact]
    public void Counts_what_is_too_much_to_show()
    {
        var many = Enumerable.Range(1, 40).Select(id => Process(id, id % 2 == 0 ? "git" : "node", busy: 100 - id, seconds: 1)).ToArray();
        var rows = RunRecorderTool.List([new(1, "make", @"C:\code", Start, Start, 0, many)], Start, TimeSpan.Zero)[0].Rows;

        Assert.Equal(("28 more", "node (14), git (14)"), (rows[^1].Name, rows[^1].Detail));
        Assert.Equal(14, rows.Count);
    }

    [Fact]
    public void Records_all_that_a_real_command_starts_and_leaves_running()
    {
        var recordings = new Recordings();
        var folder = Path.TrimEndingDirectorySeparator(Path.GetTempPath());

        // Quotes and & belong to the command, and must not reach the command line around it.
        Assert.Null(recordings.Start("start \"\" /b ping -n 4 127.0.0.1 >nul & cmd /c \"exit 0\" & sort <nul & exit 7", folder, isShown: false));

        Assert.True(SpinWait.SpinUntil(() => recordings.Read()[0].Ended is not null, TimeSpan.FromSeconds(20)));
        var recorded = recordings.Read()[0];

        Assert.Equal(7, recorded.Code);
        Assert.Equal(["cmd", "ping", "sort"], recorded.Processes.Select(process => process.Name!.ToLowerInvariant()).Order());
        Assert.Equal("ping", Assert.Single(recorded.Processes, process => process.Ended is null).Name, ignoreCase: true);

        Assert.True(SpinWait.SpinUntil(() => recordings.Read()[0].Processes.All(process => process.Ended is not null), TimeSpan.FromSeconds(20)));
        Assert.All(recordings.Read()[0].Processes, process => Assert.True(process.Ended >= process.Started));

        recordings.Forget(recorded.Id);
        Assert.Empty(recordings.Read());
    }

    [Theory]
    [InlineData(0.42, "0.4 s")]
    [InlineData(12.4, "12 s")]
    [InlineData(185, "3 min 5 s")]
    [InlineData(7800, "2 hours 10 minutes")]
    public void Writes_a_short_time(double seconds, string text) => Assert.Equal(text, RunRecorderTool.Time(TimeSpan.FromSeconds(seconds)));

    private static RecordedProcess Process(int id, string name, double busy, double? seconds) =>
        new(id, name, $"{name} --some", 1, Start) { Busy = TimeSpan.FromSeconds(busy), Ended = seconds is { } time ? Start.AddSeconds(time) : null };
}
