using System.Diagnostics;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public sealed class ProcessEnderTests : IDisposable
{
    private readonly Process _process = Process.Start(new ProcessStartInfo("cmd.exe", "/k rem kitbelt")
    {
        CreateNoWindow = true,
        RedirectStandardInput = true,
    })!;

    public void Dispose()
    {
        _process.Kill();
        _process.WaitForExit();
        _process.Dispose();
    }

    [Fact]
    public void Ends_a_program_without_a_window_at_once()
    {
        Assert.Equal(EndResult.Ended, ProcessEnder.Close(Running()));
        Assert.True(_process.HasExited);
    }

    [Fact]
    public void Stops_a_program()
    {
        Assert.Equal(EndResult.Ended, ProcessEnder.Stop(Running()));
        Assert.True(_process.HasExited);
    }

    [Fact]
    public void Notices_that_it_has_ended_already()
    {
        var running = Running();
        _process.Kill();
        _process.WaitForExit();

        Assert.Equal(EndResult.AlreadyGone, ProcessEnder.Close(running));
    }

    [Fact]
    public void Leaves_a_newer_process_with_the_same_number_alone()
    {
        var older = Running() with { Started = DateTime.UnixEpoch };

        Assert.Equal(EndResult.AlreadyGone, ProcessEnder.Stop(older));
        Assert.False(_process.HasExited);
    }

    [Fact]
    public void Says_when_windows_does_not_allow_it()
    {
        // Windows itself always runs as process 4, and not even an administrator may end it.
        var windows = Snapshot.Take().Processes.Single(process => process.Id == 4);

        Assert.Equal(EndResult.Denied, ProcessEnder.Close(windows));
    }

    private RunningProcess Running() =>
        new(_process.Id, _process.ProcessName, _process.StartTime.ToUniversalTime());
}
