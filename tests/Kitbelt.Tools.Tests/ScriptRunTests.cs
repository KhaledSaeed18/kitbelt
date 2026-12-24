using System.Diagnostics;
using Kitbelt.Tools.Own;

namespace Kitbelt.Tools.Tests;

public sealed class ScriptRunTests : IDisposable
{
    // Everything that a terminal, an encoding or a quote could change.
    private const string Hard = "a \"b\" 'c' & echo hacked | %PATH% ^ > x !y! $(z) `n`\nGrüße, 你好 \ud83d\ude80\n\ttab\\";

    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose()
    {
        // A process that was ended may hold its folder for another moment.
        for (var tries = 0; Directory.Exists(_folder); tries++)
        {
            try
            {
                Directory.Delete(_folder, recursive: true);
            }
            catch (IOException) when (tries < 40)
            {
                Thread.Sleep(50);
            }
        }
    }

    [Theory]
    [InlineData("a.ps1", "[Console]::Out.Write([Console]::In.ReadToEnd())")]
    [InlineData("a.js", "process.stdin.pipe(process.stdout)")]
    [InlineData("a.py", "import sys\nsys.stdout.reconfigure(newline='')\nsys.stdin.reconfigure(newline='')\nsys.stdout.write(sys.stdin.read())")]
    public void A_text_comes_back_as_it_was_whatever_is_in_it(string script, string code)
    {
        var program = ScriptRun.WithProgram(script).Split(' ')[0];

        // Not everyone who builds Kitbelt has Node and Python. The build on GitHub has both.
        if (program != "powershell" && Run($"{program} --version", "").Code != 0)
        {
            return;
        }

        File.WriteAllText(Path.Combine(_folder, script), code);

        var result = Run(script, Hard);

        Assert.Equal((ScriptEnd.Done, 0, Hard, ""), (result.End, result.Code, result.Output, result.Errors));
    }

    [Fact]
    public void A_command_works_as_in_a_terminal_and_in_its_folder()
    {
        File.WriteAllText(Path.Combine(_folder, "with space.cmd"), "@echo %1 %KITBELT_KIND%\r\n@cd\r\n@echo oh 1>&2\r\n@exit /b 3");

        var result = ScriptRun.Run("\"with space.cmd\" \"x y\"", _folder, new Dictionary<string, string> { ["KITBELT_KIND"] = "some kind" }, "", null, default);

        Assert.Equal(3, result.Code);
        Assert.Contains("\"x y\" some kind", result.Output);
        Assert.Contains(_folder, result.Output, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("oh", result.Errors.Trim());
    }

    [Fact]
    public async Task Stop_ends_what_the_script_started_too()
    {
        using var stop = new CancellationTokenSource();
        var pid = Path.Combine(_folder, "pid");
        File.WriteAllText(Path.Combine(_folder, "a.ps1"), "(Start-Process ping -ArgumentList '-n 60 127.0.0.1' -WindowStyle Hidden -PassThru).Id | Set-Content pid\nStart-Sleep 60");
        var running = Task.Run(() => Run("a.ps1", "", stop: stop.Token));

        Assert.True(SpinWait.SpinUntil(() => IsWritten(pid), TimeSpan.FromSeconds(20)));
        using var child = Process.GetProcessById(int.Parse(File.ReadAllText(pid)));
        stop.Cancel();

        Assert.Equal(ScriptEnd.Stopped, (await running).End);
        Assert.True(child.WaitForExit(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void After_a_normal_end_what_the_script_opened_stays_and_nobody_waits_for_it()
    {
        var pid = Path.Combine(_folder, "pid");
        File.WriteAllText(Path.Combine(_folder, "a.ps1"), "(Start-Process ping -ArgumentList '-n 30 127.0.0.1' -NoNewWindow -PassThru).Id | Set-Content pid\n'done'");
        var result = Run("a.ps1", "");
        using var child = Process.GetProcessById(int.Parse(File.ReadAllText(pid)));

        try
        {
            Assert.Equal(ScriptEnd.Done, result.End);
            Assert.Contains("done", result.Output);
            Assert.False(child.HasExited);
        }
        finally
        {
            child.Kill();
            child.WaitForExit();
        }
    }

    [Fact]
    public void A_script_that_takes_too_long_is_ended() =>
        Assert.Equal(ScriptEnd.TookTooLong, Run("ping -n 60 127.0.0.1", "", TimeSpan.FromSeconds(1)).End);

    [Fact]
    public void A_script_that_never_stops_writing_is_ended() =>
        Assert.Equal(ScriptEnd.WroteTooMuch, Run("for /l %i in (0,0,1) do @type big", Big()).End);

    [Fact]
    public void A_script_does_not_have_to_read_its_text() =>
        Assert.Equal("hi", Run("echo hi", new string('a', 5_000_000)).Output.Trim());

    [Fact]
    public async Task Nothing_gets_lost_while_the_shared_threads_are_busy()
    {
        using var over = new ManualResetEventSlim();
        var busy = Enumerable.Range(0, ThreadPool.ThreadCount + 100).Select(_ => Task.Run(over.Wait)).ToArray();
        ScriptResult? result = null;
        var running = new Thread(() => result = Run("echo hi", "")) { IsBackground = true };

        running.Start();
        var isDone = running.Join(TimeSpan.FromSeconds(10));
        over.Set();
        await Task.WhenAll(busy);

        Assert.True(isDone);
        Assert.Equal("hi", result?.Output.Trim());
    }

    [Theory]
    [InlineData("a.js", "node a.js")]
    [InlineData("A.PY x", "python A.PY x")]
    [InlineData("\"my a.ps1\" x", "powershell -NoProfile -ExecutionPolicy Bypass -File \"my a.ps1\" x")]
    [InlineData("node a.js", "node a.js")]
    [InlineData("npx a.js", "npx a.js")]
    [InlineData("\"", "\"")]
    public void A_script_alone_gets_its_program(string command, string run) => Assert.Equal(run, ScriptRun.WithProgram(command));

    private string Big()
    {
        File.WriteAllText(Path.Combine(_folder, "big"), new string('a', 1_000_000));
        return "";
    }

    private static bool IsWritten(string path)
    {
        try
        {
            return File.ReadAllText(path).EndsWith('\n');
        }
        catch (IOException)
        {
            return false;
        }
    }

    private ScriptResult Run(string command, string text, TimeSpan? limit = null, CancellationToken stop = default) =>
        ScriptRun.Run(command, _folder, new Dictionary<string, string>(), text, limit, stop);
}
