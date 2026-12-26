using Kitbelt.Core;
using Kitbelt.Core.Processes;
using Kitbelt.Tools.Notes;
using Kitbelt.Tools.Texts;

namespace Kitbelt.Tools.Tests;

public sealed class NotesToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;
    private readonly DateTime _now = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    private TextFiles Files => new(_folder, "note");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_newest_is_first_and_folders_follow()
    {
        Write("old.md", "a", daysAgo: 9);
        Write("new.md", "a", daysAgo: 2);
        Write(@"shop\last.md", "a", daysAgo: 5);
        Write(@"blog\last.md", "a", daysAgo: 3);

        Assert.Equal(["Your notes: new, old", "blog: last", "shop: last"],
            List().Select(section => $"{section.Name}: {string.Join(", ", section.Rows.Select(row => row.Name))}"));
        Assert.Equal("2 days ago", List()[0].Rows[0].Value);
    }

    [Fact]
    public void A_row_opens_the_note()
    {
        Write("Buy.md", "Buy\nmilk\nbread\n");
        var row = List()[0].Rows[0];

        Assert.Equal(("Buy", "milk bread"), (row.Name, row.Detail));
        Assert.Equal(["Copy", "Open folder", "Delete"], row.More.Select(action => action.Name));
        Assert.Equal(new CopyAction("Copy", "Buy\r\nmilk\r\nbread"), row.More[0]);

        var draft = Assert.IsType<EditAction>(row.Main).Start();
        Assert.Equal(("Buy", "Buy\nmilk\nbread\n"), (draft.Name, draft.Text));
        Assert.Null(draft.Save("Buy", "Buy\neggs"));
        Assert.Equal("eggs", List()[0].Rows[0].Detail);
    }

    [Theory]
    [InlineData("# Plan: do it\nsoon", "Plan do it", "Plan: do it soon")]
    [InlineData("- milk", "milk", "")]
    [InlineData("milkshake", "milk", "milkshake")]
    [InlineData("another text", "milk", "another text")]
    public void The_name_is_not_repeated(string text, string name, string detail)
    {
        Write(name + ".md", text);

        Assert.EndsWith(detail, List()[0].Rows[0].Detail);
        Assert.Equal(detail.Length == 0, List()[0].Rows[0].Detail!.Length == 0);
    }

    [Fact]
    public void A_search_looks_into_the_whole_text()
    {
        Write("a.md", new string('x', 5000) + "\nthe Password of the printer, 4711");
        Write("b.md", "something else");

        Assert.Equal("a", ListSearch.Find(List(), "printer password")[0].Rows.Single().Name);
        Assert.Equal("a", ListSearch.FindWhole(List(), "4711")[0].Rows.Single().Name);
        Assert.Empty(ListSearch.Find(List(), "scanner"));
    }

    [Fact]
    public void A_note_for_a_project_goes_into_a_folder_with_its_name()
    {
        var draft = Assert.IsType<EditAction>(NotesTool.NewFor(new Project(@"C:\code\shop"))).Start();
        Assert.Equal("New note for shop", draft.Title);

        var title = TextRows.New("New note", Files, "shop");
        Assert.Null(title.Save("", "remember the milk"));
        Assert.Contains("already a note", title.Save("Remember the milk", "again"));

        Assert.Equal("shop", List().Single().Name);
        Assert.True(File.Exists(Path.Combine(_folder, "shop", "remember the milk.md")));
    }

    [Fact]
    public void A_file_that_cannot_be_read_is_still_listed()
    {
        File.WriteAllBytes(Path.Combine(_folder, "old.txt"), [0x47, 0xFC, 0xDF]);

        var row = List()[0].Rows[0];
        Assert.Equal("not saved as UTF-8 text", row.Detail);
        Assert.IsType<OpenAction>(row.Main);
    }

    private IReadOnlyList<ListSection> List() => NotesTool.List(Files, _now);

    private void Write(string name, string text, int daysAgo = 0)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, _now.AddDays(-daysAgo));
    }
}
