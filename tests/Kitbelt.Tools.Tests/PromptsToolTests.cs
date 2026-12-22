using Kitbelt.Core;
using Kitbelt.Tools.Prompts;

namespace Kitbelt.Tools.Tests;

public sealed class PromptsToolTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void A_row_copies_the_text_without_line_breaks_at_the_end()
    {
        Write("Review.md", "Look at it\nand tell me\r\n\n");

        var row = Row();

        Assert.Equal(("Review", "Look at it and tell me"), (row.Name, row.Detail));
        Assert.Equal(new CopyAction("Copy", "Look at it\r\nand tell me"), row.Main);
        Assert.Equal(["Edit", "Open folder", "Delete"], row.More.Select(action => action.Name));
    }

    [Fact]
    public void Edit_starts_with_the_whole_text_and_saves_it()
    {
        var path = Write("a.md", "one\ntwo\n");
        var draft = Row().More.OfType<EditAction>().Single().Start();

        Assert.Equal(("a", "one\ntwo\n"), (draft.Name, draft.Text));
        Assert.NotNull(draft.Save("a?", "new"));
        Assert.Null(draft.Save("b", "new"));
        Assert.False(File.Exists(path));
        Assert.Equal("b", Row().Name);
    }

    [Fact]
    public void A_file_without_a_readable_text_cannot_be_copied_or_changed()
    {
        Write("huge.md", new string('a', 1024 * 1024 + 1));

        Assert.Equal("Open folder", Assert.IsType<OpenAction>(Row().Main).Name);
        Assert.DoesNotContain(Row().More, action => action is EditAction);
    }

    [Fact]
    public void A_folder_named_like_the_first_section_is_its_own_section()
    {
        Write("a.md");
        Write(@"own\a.md");

        var sections = PromptsTool.List(new(_folder));

        Assert.Equal(["Your prompts", "own"], sections.Select(section => section.Name));
        Assert.Equal(2, sections.Select(section => section.Id).Distinct().Count());
    }

    private ListRow Row() => PromptsTool.List(new(_folder))[0].Rows[0];

    private string Write(string name, string text = "text")
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
