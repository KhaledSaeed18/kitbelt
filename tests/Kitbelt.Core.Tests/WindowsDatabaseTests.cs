namespace Kitbelt.Core.Tests;

public sealed class WindowsDatabaseTests : IDisposable
{
    private readonly TemporaryFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Reads_rows_as_text() => Assert.Equal(
        [["1", "Café 😀", null], ["2", "", "2.5"]],
        WindowsDatabase.Read(Empty(), "select 1, 'Café 😀', null union all select 2, '', 2.5"));

    [Fact]
    public void Explains_a_missing_table() =>
        Assert.Contains("no such table", Assert.Throws<IOException>(() => WindowsDatabase.Read(Empty(), "select * from sessions")).Message);

    [Fact]
    public void Never_makes_or_changes_a_file()
    {
        var missing = Path.Combine(_folder.Path, "missing.db");

        Assert.Throws<IOException>(() => WindowsDatabase.Read(missing, "select 1"));
        Assert.False(File.Exists(missing));
        Assert.Throws<IOException>(() => WindowsDatabase.Read(Empty(), "create table t (a)"));
    }

    /// <summary>An empty file is an empty database.</summary>
    private string Empty()
    {
        var path = Path.Combine(_folder.Path, "empty.db");
        File.WriteAllBytes(path, []);
        return path;
    }
}
