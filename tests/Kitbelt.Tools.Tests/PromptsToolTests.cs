using Kitbelt.Core;
using Kitbelt.Tools.Prompts;
using Kitbelt.Tools.Texts;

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
    public void Delete_moves_the_file_to_the_recycle_bin()
    {
        var path = Write("a.md");
        var moved = new List<string>();

        var result = Delete(file => { moved.Add(file); return true; });

        Assert.Equal([path], moved);
        Assert.Equal((true, null), (result.Worked, result.Next));
        Assert.Contains("is in the Recycle Bin", result.Message);
    }

    [Fact]
    public void Without_a_recycle_bin_a_prompt_is_only_deleted_when_asked_again()
    {
        var path = Write("a.md");

        var result = Delete(_ => false);

        Assert.False(result.Worked);
        Assert.Contains("still there", result.Message);
        Assert.True(File.Exists(path));

        Assert.True(result.Next!.Run().Worked);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void A_file_that_is_gone_is_not_said_to_be_in_the_recycle_bin()
    {
        var path = Write("a.md");
        File.Delete(path);

        Assert.Throws<FileNotFoundException>(() => RecycleBin.TryMove(path));
    }

    [Fact]
    public void A_file_in_use_stays_and_is_not_said_to_be_in_the_recycle_bin()
    {
        var path = Write("a.md");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<IOException>(() => RecycleBin.TryMove(path));
        }

        Assert.True(File.Exists(path));
    }

    [Fact]
    public void A_folder_named_like_the_first_section_is_its_own_section()
    {
        Write("a.md");
        Write(@"own\a.md");

        var sections = PromptsTool.List(new(_folder, "prompt"));

        Assert.Equal(["Your prompts", "own"], sections.Select(section => section.Name));
        Assert.Equal(2, sections.Select(section => section.Id).Distinct().Count());
    }

    private ActionResult Delete(Func<string, bool> recycle) =>
        PromptsTool.List(new(_folder, "prompt", recycle))[0].Rows[0].More.OfType<DoAction>().Single().Run();

    private ListRow Row() => PromptsTool.List(new(_folder, "prompt"))[0].Rows[0];

    private string Write(string name, string text = "text")
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
