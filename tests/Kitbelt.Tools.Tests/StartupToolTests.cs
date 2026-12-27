using Kitbelt.Tools.Admin;
using Kitbelt.Tools.Startup;
using Microsoft.Win32;

namespace Kitbelt.Tools.Tests;

public class StartupToolTests
{
    [Fact]
    public void Shows_what_starts_by_the_name_that_people_know()
    {
        StartupEntry[] entries =
        [
            new("abc.xyz", "\"C:\\Apps\\Chat\\chat.exe\" --hidden", "Run", IsForAll: false, IsOn: true),
            new("Notes.lnk", @"C:\Start\Notes.lnk", "StartupFolder", IsForAll: false, IsOn: false),
            new("Driver", "rundll32 driver.dll", "Run", IsForAll: true, IsOn: true),
        ];

        var sections = StartupTool.List(entries, program => program == @"C:\Apps\Chat\chat.exe" ? "Chat" : null);

        Assert.Equal(
            ["Starts with Windows: Chat Turn off, Driver Turn off", "Turned off: Notes Turn on", "Apps from the Microsoft Store: Startup apps in Settings Open"],
            sections.Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => $"{row.Name} {row.Main!.Name}"))}"));
        Assert.Equal("for all users", sections[0].Rows[1].Mark);
    }

    [Theory]
    [InlineData("\"C:\\My Apps\\a.exe\" --x", @"C:\My Apps\a.exe")]
    [InlineData(@"C:\My Apps\a.exe --x", @"C:\My Apps\a.exe")]
    [InlineData("a.exe", null)]
    public void Finds_the_program_in_a_command(string command, string? program) => Assert.Equal(program, StartupTool.ProgramIn(command));

    [Fact]
    public void Switches_in_the_way_of_windows()
    {
        var path = $@"Software\Kitbelt.Tests\{Guid.NewGuid():N}";

        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(path);
            Assert.True(StartupSwitch.IsOn(root, "Run", "Chat"));

            StartupSwitch.Write(root, "Run", "Chat", isOn: false);
            Assert.False(StartupSwitch.IsOn(root, "Run", "Chat"));

            StartupSwitch.Write(root, "Run", "Chat", isOn: true);
            Assert.True(StartupSwitch.IsOn(root, "Run", "Chat"));
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(path);
        }
    }

    [Theory]
    [InlineData]
    [InlineData("format", "C:")]
    [InlineData("startup", "Elsewhere", "Chat", "off")]
    [InlineData("startup", "Run", "", "off")]
    [InlineData("startup", "Run", "Chat", "maybe")]
    [InlineData("hosts", "-", "", "no entry")]
    [InlineData("variable", "Path")]
    public void An_administrator_does_nothing_but_the_known_changes(params string[] words) => Assert.NotEqual(0, AdminChange.Do(words));
}
