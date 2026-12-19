using Kitbelt.Tools.Ports;

namespace Kitbelt.Tools.Tests;

public class CommandTextTests
{
    [Theory]
    [InlineData(@"""C:\Program Files\nodejs\node.exe"" server.js --port 3000", "server.js --port 3000")]
    [InlineData(@"C:\Program Files\App\app.exe -x", "-x")]
    [InlineData(@"C:\Program Files\App\app.exe", @"C:\Program Files\App\app.exe")]
    [InlineData(@"""C:\Program Files\App\app.exe"" ", @"C:\Program Files\App\app.exe")]
    [InlineData(@"""C:\App\app.exe"" """"", @"C:\App\app.exe")]
    [InlineData(@"""C:\App\app.exe"" ""a file.txt""", @"""a file.txt""")]
    [InlineData("npm run dev", "run dev")]
    [InlineData("bash", "bash")]
    [InlineData("python -c \"a\r\nb\"", "-c \"a b\"")]
    [InlineData("\"unfinished", "unfinished")]
    [InlineData(" ", null)]
    public void Shows_what_a_program_was_told(string command, string? expected) =>
        Assert.Equal(expected, CommandText.Short(command));

    [Fact]
    public void Cuts_very_long_commands() =>
        Assert.Equal(400, CommandText.Short("node " + new string('a', 30_000))!.Length);
}
