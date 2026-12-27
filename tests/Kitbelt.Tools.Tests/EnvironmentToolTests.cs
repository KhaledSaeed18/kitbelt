using Kitbelt.Core;
using Kitbelt.Tools.Admin;
using Kitbelt.Tools.Variables;
using Microsoft.Win32;

namespace Kitbelt.Tools.Tests;

/// <summary>Works on keys of its own, and never on the real variables.</summary>
public sealed class EnvironmentToolTests : IDisposable
{
    private readonly string _key = $@"Software\Kitbelt.Tests\{Guid.NewGuid():N}";
    private readonly VariableStore _user;
    private readonly VariableStore _pc;

    public EnvironmentToolTests()
    {
        using var user = Registry.CurrentUser.CreateSubKey(_key + @"\user");
        using var pc = Registry.CurrentUser.CreateSubKey(_key + @"\pc");
        user.SetValue("Path", @"C:\Tools;%SystemRoot%\Temp;C:\Gone;c:\windows\", RegistryValueKind.ExpandString);
        user.SetValue("EDITOR", "code", RegistryValueKind.String);
        user.SetValue("API_TOKEN", "abc123", RegistryValueKind.String);
        pc.SetValue("Path", @"C:\Windows", RegistryValueKind.ExpandString);

        _user = new(Registry.CurrentUser, _key + @"\user", needsAdmin: false);
        _pc = new(Registry.CurrentUser, _key + @"\pc", needsAdmin: false);
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_key);

        // Another test may still use the key above.
        using var all = Registry.CurrentUser.OpenSubKey(@"Software\Kitbelt.Tests");

        if (all is { SubKeyCount: 0 })
        {
            Registry.CurrentUser.DeleteSubKey(@"Software\Kitbelt.Tests", throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Shows_every_folder_of_the_path_and_what_is_wrong_with_it()
    {
        var path = List()[0];

        Assert.Equal(("Your PATH", "1 folder is missing"), (path.Name, path.Note));
        Assert.Equal(
            [@"C:\Tools ", @"%SystemRoot%\Temp ", @"C:\Gone missing", @"c:\windows\ there twice"],
            path.Rows.Select(row => $"{row.Name} {row.Value}"));
        Assert.EndsWith(@"\Temp", path.Rows[1].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Removes_a_folder_and_brings_it_back()
    {
        var before = PathOfUser();
        var remove = Assert.IsType<DoAction>(List()[0].Rows[2].Main);
        Assert.NotNull(remove.Question);

        var result = remove.Run();
        Assert.True(result.Worked, result.Message);
        Assert.Equal(@"C:\Tools;%SystemRoot%\Temp;c:\windows\", PathOfUser());

        Assert.True(result.Next!.Run().Worked);
        Assert.Equal(before, PathOfUser());
    }

    [Fact]
    public void Moves_and_edits_a_folder()
    {
        var row = List()[0].Rows[1];

        Assert.True(row.More.OfType<DoAction>().Single(action => action.Name == "Move up").Run().Worked);
        Assert.StartsWith(@"%SystemRoot%\Temp;C:\Tools;", PathOfUser(), StringComparison.Ordinal);

        var edit = List()[0].Rows[1].More.OfType<EditAction>().Single(action => action.Name == "Edit").Start();
        Assert.StartsWith("Type the full path", edit.Save("", "Tools"), StringComparison.Ordinal);
        Assert.StartsWith("Type the full path", edit.Save("", @"C:\a;C:\b"), StringComparison.Ordinal);
        Assert.Null(edit.Save("", "\"C:\\New Tools\""));
        Assert.StartsWith(@"%SystemRoot%\Temp;C:\New Tools;", PathOfUser(), StringComparison.Ordinal);
    }

    [Fact]
    public void Keeps_the_kind_that_fills_in_names()
    {
        Assert.Null(_user.Set("Path", PathOfUser(), @"C:\Only"));
        Assert.Null(_user.Set("HOME_BIN", null, @"%USERPROFILE%\bin"));
        Assert.Null(_user.Set("EDITOR", "code", "vim"));

        using var key = Registry.CurrentUser.OpenSubKey(_key + @"\user")!;
        Assert.Equal(
            [RegistryValueKind.ExpandString, RegistryValueKind.ExpandString, RegistryValueKind.String],
            new[] { "Path", "HOME_BIN", "EDITOR" }.Select(key.GetValueKind));
    }

    [Fact]
    public void Changes_nothing_that_is_different_by_now()
    {
        Assert.Equal(AdminChange.OutdatedMessage, _user.Set("EDITOR", "vim", "nano"));
        Assert.Equal(AdminChange.OutdatedMessage, _user.Set("EDITOR", null, "nano"));
        Assert.Contains(new Variable("EDITOR", "code"), _user.Read());
    }

    [Fact]
    public void Hides_the_value_of_a_secret()
    {
        var row = List().Single(section => section.Name == "Your variables").Rows.Single(row => row.Name == "API_TOKEN");

        Assert.DoesNotContain("abc123", $"{row.Detail} {row.Mark} {row.Value} {row.FoundBy}", StringComparison.Ordinal);
        Assert.Equal("abc123", Assert.IsType<CopyAction>(row.More[0]).Text);
    }

    [Theory]
    [InlineData("", "Type a name.")]
    [InlineData("a=b", "A name can't have a = in it.")]
    [InlineData("editor", "There is a variable editor already.")]
    [InlineData("NEW_ONE", null)]
    public void Checks_a_new_name(string name, string? problem) => Assert.Equal(problem, EnvironmentTool.Save(_user, null, name, "x"));

    [Fact]
    public void Deletes_a_variable_and_brings_it_back()
    {
        var row = List().Single(section => section.Name == "Your variables").Rows.Single(row => row.Name == "EDITOR");
        var result = row.More.OfType<DoAction>().Single().Run();

        Assert.DoesNotContain(_user.Read(), variable => variable.Name == "EDITOR");
        Assert.True(result.Next!.Run().Worked);
        Assert.Contains(new Variable("EDITOR", "code"), _user.Read());
    }

    private IReadOnlyList<ListSection> List() =>
        EnvironmentTool.List(_user, _pc, folder => !folder.Contains("Gone", StringComparison.Ordinal));

    private string PathOfUser() => _user.Read().Single(variable => variable.Name == "Path").Value;
}
