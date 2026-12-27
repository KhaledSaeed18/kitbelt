namespace Kitbelt.Core.Tests;

public sealed class FileNamesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("files-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("report", "report.txt", "report 2026.txt", "old-report.txt", "myreport.txt")]
    [InlineData("REPORT.TXT", "report.txt", "old-report.txt", "myreport.txt")]
    [InlineData("shop report")]
    [InlineData("shop plan", "plan.md")]
    [InlineData("shop", "shop")]
    [InlineData("re")]
    [InlineData("%")]
    public void Puts_the_best_name_first(string typed, params string[] names)
    {
        Write("report.txt", "report 2026.txt", "myreport.txt", "old-report.txt", @"shop\plan.md");

        Assert.Equal(names, Names(typed));
    }

    [Fact]
    public void Among_equal_names_the_newest_comes_first()
    {
        Write(@"a\plan.md", @"b\plan.md");
        File.SetLastWriteTimeUtc(Path.Combine(_folder, @"b\plan.md"), DateTime.UtcNow.AddDays(1));

        Assert.EndsWith(@"b\plan.md", FileNames.Read([_folder]).Find("plan", 5)[0].Path);
    }

    [Fact]
    public void Leaves_out_what_programs_make()
    {
        Write(@"node_modules\plan.md", @"bin\plan.md", @".git\plan.md", ".plan.md", "plan.md");

        Assert.Equal(["plan.md"], Names("plan"));
    }

    [Fact]
    public void Reads_every_folder_once_and_stops_when_there_is_too_much()
    {
        Write(@"a\one.md", @"a\two.md");

        Assert.Equal(3, FileNames.Read([_folder, Path.Combine(_folder, "a"), _folder + @"\", @"C:\no such folder"]).Count);
        Assert.Equal(1, FileNames.Read([_folder], most: 1).Count);
    }

    [Fact]
    public void Shows_programs_in_their_folder_and_opens_the_rest()
    {
        Write("tidy.js", "tidy.md", @"tidy\a.txt");
        var found = new CombinedSearch([], [SearchResult.OfProject("tidy", Path.Combine(_folder, @"tidy\"))], FileNames.Read([_folder])).Find("tidy");

        Assert.Equal(["Project", "File", "File"], found.Select(result => result.Kind));
        Assert.True(found.Single(result => result.Name == "tidy.js").IsOnlyShown);
        Assert.False(found.Single(result => result.Name == "tidy.md").IsOnlyShown);
    }

    private IEnumerable<string> Names(string typed) => FileNames.Read([_folder]).Find(typed, 10).Select(file => file.Name);

    private void Write(params string[] files)
    {
        // Each one a little newer than the one before, so the order says something.
        foreach (var (index, file) in files.Index())
        {
            var path = Path.Combine(_folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-index));
        }
    }
}
