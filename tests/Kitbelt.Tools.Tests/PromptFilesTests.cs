using Kitbelt.Tools.Prompts;

namespace Kitbelt.Tools.Tests;

public sealed class PromptFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Directory.CreateTempSubdirectory("kitbelt-").FullName, "prompts");

    private PromptFiles Files => new(_folder);

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_folder)!, recursive: true);

    [Fact]
    public void Without_a_folder_there_are_none_and_none_is_made()
    {
        Assert.Empty(Files.Read());
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void Each_text_file_is_a_prompt_and_other_files_are_not()
    {
        Write("Review.md", "Look at it");
        Write("notes.TXT", "Read them");
        Write("picture.png");
        Write("no ending");
        Write(".md");

        Assert.Equal(["notes", "Review"], Assert.Single(Files.Read()).Prompts.Select(prompt => prompt.Name));
    }

    [Fact]
    public void Folders_are_groups_after_those_in_no_folder()
    {
        Write(@"work\b.md");
        Write(@"home\a.md");
        Write(@"work\deeper\hidden.md");
        Write("z.md");
        Directory.CreateDirectory(Path.Combine(_folder, "empty"));

        Assert.Equal([null, "home", "work"], Files.Read().Select(group => group.Name));
        Assert.Equal(["b"], Files.Read()[2].Prompts.Select(prompt => prompt.Name));
    }

    [Fact]
    public void Lines_end_in_the_same_way_whatever_the_file_has()
    {
        Write("a.md", "one\r\ntwo\rthree\n");

        Assert.Equal("one\ntwo\nthree\n", Files.Read()[0].Prompts[0].Text);
    }

    [Fact]
    public void A_file_that_is_too_large_is_listed_without_its_text()
    {
        Write("huge.md", new string('a', 1024 * 1024 + 1));

        var prompt = Files.Read()[0].Prompts[0];

        Assert.Equal((null, "too large to read"), (prompt.Text, prompt.Problem));
    }

    [Fact]
    public void A_file_that_another_program_keeps_closed_is_listed_too()
    {
        using var held = new FileStream(Write("a.md"), FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Equal("can't be read right now", Files.Read()[0].Prompts[0].Problem);
    }

    [Fact]
    public void A_file_with_letters_of_another_kind_is_not_shown_wrong()
    {
        File.WriteAllBytes(Write("old.txt"), [0x47, 0x72, 0xFC, 0xDF, 0x65]);

        Assert.Equal("not saved as UTF-8 text", Files.Read()[0].Prompts[0].Problem);
    }

    private string Write(string name, string text = "text")
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
