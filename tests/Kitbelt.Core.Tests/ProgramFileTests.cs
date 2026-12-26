using Kitbelt.Core.Processes;

namespace Kitbelt.Core.Tests;

public class ProgramFileTests
{
    [Fact]
    public void Looks_only_where_the_path_says()
    {
        using var first = new TemporaryFolder();
        using var second = new TemporaryFolder();
        File.WriteAllText(Path.Combine(second.Path, "tool.exe"), "");
        var expected = Path.Combine(second.Path, "tool.exe");

        Assert.Equal(expected, ProgramFile.Find("tool.exe", $"{first.Path};;\"{second.Path}\""));
        Assert.Null(ProgramFile.Find("tool.exe", first.Path));
        Assert.Null(ProgramFile.Find("tool.exe", ""));
    }

    [Fact]
    public void Never_takes_a_program_from_the_current_folder()
    {
        var here = Path.GetFileName(Directory.EnumerateFiles(Environment.CurrentDirectory).First());

        Assert.Null(ProgramFile.Find(here, @".;;\;C:"));
    }

    [Fact]
    public void Keeps_a_semicolon_in_a_folder_for_the_terminal() =>
        Assert.Equal(@"C:\a\;b", TerminalWindow.ForTerminal("C:\\a;b"));
}
