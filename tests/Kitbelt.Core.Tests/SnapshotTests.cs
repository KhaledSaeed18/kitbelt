using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public sealed class SnapshotTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();
    private readonly List<Process> _started = [];

    public void Dispose()
    {
        foreach (var process in _started)
        {
            process.Kill();
            process.WaitForExit();
            process.Dispose();
        }

        _folder.Dispose();
    }

    [Fact]
    public void Describes_a_running_process()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        using var self = Process.GetCurrentProcess();

        var found = Find(Snapshot.Take(), self.Id);

        Assert.Equal(self.ProcessName, found.Name);
        Assert.Equal(self.StartTime.ToUniversalTime(), found.Started);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Environment.CurrentDirectory), found.Folder);
        Assert.InRange(found.Memory, 1, self.PeakWorkingSet64);
        Assert.False(found.IsProtected);
        Assert.Contains(found.Ports, port => port.Number == ((IPEndPoint)server.LocalEndpoint).Port);
    }

    [Theory]
    [InlineData("System32")]
    [InlineData("SysWOW64")]
    public void Finds_the_project_of_64_bit_and_32_bit_programs(string system)
    {
        _folder.Add("shop", ".git");
        var process = StartPrompt(system, _folder.Add("shop", "src"));

        var snapshot = Snapshot.Take();
        var found = Find(snapshot, process.Id);

        Assert.Equal(Path.Combine(_folder.Path, "shop"), found.Project?.Folder);
        Assert.EndsWith("/k rem kitbelt", found.Command);
        Assert.Contains(snapshot.Projects, running => running.Processes.Contains(found));
    }

    [Fact]
    public void Says_which_processes_are_out_of_reach()
    {
        // Windows itself always runs as process 4, and nobody may read it.
        var found = Find(Snapshot.Take(), 4);

        Assert.Equal("System", found.Name);
        Assert.True(found.IsProtected);
        Assert.Null(found.Project);
    }

    [Fact]
    public void Groups_processes_by_project()
    {
        var snapshot = new Snapshot(
        [
            Sample(1, @"C:\code\shop", memory: 10, port: 3000),
            Sample(2, @"C:\code\blog", memory: 5),
            Sample(3, @"c:\code\Shop", memory: 20, port: 5432),
            Sample(4, null, memory: 40),
        ]);

        Assert.Equal(["blog", "shop"], snapshot.Projects.Select(running => running.Project.Name));

        var shop = snapshot.Projects[1];
        Assert.Equal([1, 3], shop.Processes.Select(process => process.Id));
        Assert.Equal(30, shop.Memory);
        Assert.Equal([3000, 5432], shop.Ports.Select(port => port.Number));
    }

    private static RunningProcess Sample(int id, string? project, long memory, int? port = null) =>
        new(id, "node", DateTime.UnixEpoch)
        {
            Memory = memory,
            Project = project is null ? null : new Project(project),
            Ports = port is { } number ? [new OpenPort(number, PortProtocol.Tcp, IPAddress.Loopback, id)] : [],
        };

    private static RunningProcess Find(Snapshot snapshot, int id) =>
        Assert.Single(snapshot.Processes, process => process.Id == id);

    private Process StartPrompt(string system, string folder)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var process = Process.Start(new ProcessStartInfo(Path.Combine(windows, system, "cmd.exe"), "/k rem kitbelt")
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        _started.Add(process);

        // Once it answers, it is fully started.
        process.StandardOutput.Read();

        return process;
    }
}
