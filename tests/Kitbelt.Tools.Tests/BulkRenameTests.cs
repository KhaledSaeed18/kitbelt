using Kitbelt.Core;
using Kitbelt.Tools.Rename;

namespace Kitbelt.Tools.Tests;

/// <summary>They work on real files, in a folder of their own.</summary>
public sealed class BulkRenameTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-rename-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("IMG", "Trip", "Trip_1.JPG Trip_2.JPG notes.txt")]
    [InlineData("img_", "", "1.JPG 2.JPG notes.txt")]
    [InlineData("", "Trip {n}", "Trip 1.JPG Trip 2.JPG Trip 3.txt")]
    [InlineData("", "Trip {n:009}", "Trip 009.JPG Trip 010.JPG Trip 011.txt")]
    [InlineData("", "{date} {name}", "2026-03-04 IMG_1.JPG 2026-03-04 IMG_2.JPG 2026-03-04 notes.txt")]
    [InlineData("_", " {N:10} ", "IMG 10 1.JPG IMG 11 2.JPG notes.txt")]
    [InlineData("o", "$0", "IMG_1.JPG IMG_2.JPG n$0tes.txt")]
    [InlineData("", "", "IMG_1.JPG IMG_2.JPG notes.txt")]
    public void Shows_the_new_names(string find, string replace, string expected)
    {
        Make("IMG_1.JPG", "IMG_2.JPG", "notes.txt");

        Assert.Equal(expected, Names(Plan(find, replace)));
    }

    [Theory]
    [InlineData(@"(\w+)_(\d)", "$2-$1", "1-IMG.JPG notes.txt")]
    [InlineData(@"(?<name>\w+)_", "${name} {n} ", "IMG 1 1.JPG notes.txt")]
    [InlineData(@"_(\d)", "$1{n}", "IMG11.JPG notes.txt")]
    [InlineData(".*", "x{n}", "x1.JPG x2.txt")]
    [InlineData("^", "a ", "a IMG_1.JPG a notes.txt")]
    [InlineData("img", "a", "IMG_1.JPG notes.txt")]
    public void Understands_patterns(string find, string replace, string expected)
    {
        Make("IMG_1.JPG", "notes.txt");

        Assert.Equal(expected, Names(Plan(find, replace, ("find", "As a pattern (regex)"))));
    }

    [Fact]
    public void Changes_the_letters_and_the_ending_when_asked()
    {
        Make("IMG_1.JPG", "Notes.txt", ".Hidden");

        Assert.Equal(".hidden img_1.JPG notes.txt", Names(Plan("", "", ("letters", "all lowercase"))));
        Assert.Equal(".Hidden img_1.JPG Notes.txt", Names(Plan("img", "img", ("letters", "all lowercase"))));
        Assert.Equal(".hidden img_1.jpg notes.txt", Names(Plan("", "", ("letters", "all lowercase"), ("ending", "Changes too"))));
        Assert.Equal(".Hidden IMG_1.png Notes.txt", Names(Plan(".JPG", ".png", ("ending", "Changes too"))));
    }

    [Theory]
    [InlineData("", "same", "Two files would have this name.")]
    [InlineData("a", "taken", "There is already something with this name.")]
    [InlineData("a", @"..\a", @"A name can't hold \")]
    [InlineData("a", "a:b", "A name can't hold :")]
    [InlineData("a", "", "Nothing is left of the name.")]
    [InlineData("a", "con", "Windows keeps this name for itself.")]
    public void Says_what_is_wrong_with_a_name(string find, string replace, string problem)
    {
        Make("a", "b");
        File.WriteAllText(In("taken"), "");
        var plan = Plan([In("a"), In("b")], find, replace);

        Assert.Equal(problem, plan.Names[0].Problem);
        Assert.False(plan.CanRun);
    }

    [Theory]
    [InlineData("a", "a.")]
    [InlineData("a", "a ")]
    public void Refuses_an_end_that_Windows_cuts_off(string find, string replace)
    {
        Make("a");
        Assert.Equal("Windows doesn't allow a dot or a space at the end.", Plan(find, replace).Names[0].Problem);
    }

    [Fact]
    public void Refuses_a_name_that_is_too_long()
    {
        Make("a");
        Assert.Equal("The name is too long.", Plan("a", new string('b', 256)).Names[0].Problem);
        Assert.Null(Plan("a", new string('b', 255)).Names[0].Problem);
    }

    [Fact]
    public void Says_where_a_pattern_is_wrong()
    {
        Make("a");
        var plan = Plan("(a", "b", ("find", "As a pattern (regex)"));

        Assert.StartsWith("The pattern has a mistake at character", plan.Problem);
        Assert.False(plan.CanRun);
    }

    [Fact]
    public void Gives_up_on_a_pattern_that_takes_forever()
    {
        Make(new string('a', 40) + "!");
        Assert.Equal("The pattern takes too long for these names.", Plan("^(a+)+$", "b", ("find", "As a pattern (regex)")).Problem);
    }

    [Fact]
    public void Renames_and_takes_it_back()
    {
        Make("IMG_1.JPG", "IMG_2.JPG", "notes.txt");
        var done = Run(Plan("IMG", "Trip"));

        Assert.Null(done.Problem);
        Assert.Equal("notes.txt=notes.txt Trip_1.JPG=IMG_1.JPG Trip_2.JPG=IMG_2.JPG", Content());

        Assert.Null(BulkRenameTool.Tool.Run(done.Undo).Problem);
        Assert.Equal("IMG_1.JPG=IMG_1.JPG IMG_2.JPG=IMG_2.JPG notes.txt=notes.txt", Content());
    }

    [Fact]
    public void Can_pass_names_on_and_swap_them()
    {
        Make("1", "2", "3");
        var done = Run(Plan("", "{n:2}"));
        Assert.Equal("2=1 3=2 4=3", Content());

        BulkRenameTool.Tool.Run(done.Undo);
        Assert.Equal("1=1 2=2 3=3", Content());

        Run(new([new(In("1"), "2"), new(In("2"), "1")]));
        Assert.Equal("1=2 2=1 3=3", Content());
    }

    [Fact]
    public void Changes_only_the_case()
    {
        Make("A.txt");
        Assert.Null(Run(Plan("", "", ("letters", "all lowercase"))).Problem);
        Assert.Equal("a.txt=A.txt", Content());
    }

    [Theory]
    [InlineData("{n:2}")]
    [InlineData("new {n}")]
    public void Renames_nothing_when_one_file_cant_be(string replace)
    {
        Make("1", "2", "3");
        var plan = Plan("", replace);

        using (File.Open(In("3"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.StartsWith("Nothing was renamed.", Run(plan).Problem);
        }

        Assert.Equal("1=1 2=2 3=3", Content());
    }

    [Fact]
    public void Never_replaces_a_file_that_came_in_the_meantime()
    {
        Make("a", "b");
        var plan = Plan("", "new {n}");
        File.WriteAllText(In("new 2"), "precious");

        Assert.StartsWith("Nothing was renamed.", Run(plan).Problem);
        Assert.Equal("a=a b=b new 2=precious", Content());
    }

    [Fact]
    public void A_file_that_is_gone_stops_it()
    {
        Make("a", "b");
        var plan = Plan("", "new {n}");
        File.Delete(In("b"));

        Assert.NotNull(Run(plan).Problem);
        Assert.Equal("a=a", Content());
    }

    [Fact]
    public void A_folder_stands_for_its_files_in_the_order_of_Explorer()
    {
        Make("10", "9", "1");
        File.WriteAllText(In("desktop.ini"), "");
        File.SetAttributes(In("desktop.ini"), FileAttributes.Hidden | FileAttributes.System);
        Directory.CreateDirectory(In("inside"));
        File.WriteAllText(Path.Combine(In("inside"), "deep"), "");

        Assert.Equal(["1", "9", "10"], BulkRenameTool.FilesIn([_folder, In("9"), In("gone")]).Select(Path.GetFileName));
    }

    private string In(string name) => Path.Combine(_folder, name);

    /// <summary>Each file holds its first name, so it can be told where it went.</summary>
    private void Make(params string[] names)
    {
        foreach (var name in names)
        {
            File.WriteAllText(In(name), name);
            File.SetLastWriteTime(In(name), new DateTime(2026, 3, 4, 12, 0, 0));
        }
    }

    private RenamePlan Plan(string find, string replace, params (string Id, string Choice)[] chosen) =>
        Plan(BulkRenameTool.FilesIn([_folder]), find, replace, chosen);

    private static RenamePlan Plan(
        IReadOnlyList<string> files, string find, string replace, params (string Id, string Choice)[] chosen)
    {
        var options = BulkRenameTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);

        foreach (var (id, choice) in chosen)
        {
            Assert.Contains(choice, BulkRenameTool.Tool.Options.Single(option => option.Id == id).Choices);
            options[id] = choice;
        }

        return BulkRenameTool.Tool.Plan(new(files, find, replace, options));
    }

    private static RenameResult Run(RenamePlan plan) => BulkRenameTool.Tool.Run(plan.Names);

    private static string Names(RenamePlan plan) => string.Join(' ', plan.Names.Select(name => name.Name));

    private string Content() => string.Join(
        ' ', BulkRenameTool.FilesIn([_folder]).Select(file => $"{Path.GetFileName(file)}={File.ReadAllText(file)}"));
}
