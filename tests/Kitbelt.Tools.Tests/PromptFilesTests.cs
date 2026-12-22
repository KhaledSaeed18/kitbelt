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

    [Fact]
    public void A_new_prompt_is_a_file_with_its_name()
    {
        Assert.Null(Files.Add(" Review ", "one\rtwo"));

        Assert.Equal("one\r\ntwo", File.ReadAllText(Path.Combine(_folder, "Review.md")));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("\n# Fix: the bug?\nmore", "Fix the bug")]
    [InlineData("Look at the changes of this branch, and tell me what could go wrong", "Look at the changes of this branch, and tell me")]
    [InlineData("???", "Prompt")]
    [InlineData("con", "Prompt")]
    public void Without_a_name_the_first_words_are_the_name(string text, string name)
    {
        Assert.Null(Files.Add("", text));

        Assert.Equal(name, Files.Read()[0].Prompts[0].Name);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData(@"..\a")]
    [InlineData("what?")]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData(".hidden")]
    [InlineData("end.")]
    [InlineData("a\tb")]
    public void A_name_that_windows_cannot_use_is_refused(string name)
    {
        Assert.NotNull(Files.Add(name, "text"));
        Assert.Empty(Files.Read());
    }

    [Fact]
    public void A_name_that_is_too_long_is_refused() => Assert.Contains("too long", Files.Add(new string('a', 81), "text"));

    [Theory]
    [InlineData("")]
    [InlineData(" \r ")]
    public void A_prompt_needs_a_text(string text) => Assert.Equal("There is no text yet.", Files.Add("a", text));

    [Theory]
    [InlineData("Review.md")]
    [InlineData("REVIEW.txt")]
    public void No_prompt_takes_the_place_of_another(string there)
    {
        var path = Write(there, "first");
        Write("other.md", "other");

        Assert.Contains("already", Files.Add("review", "second"));
        Assert.Contains("already", Files.Change(Find("other"), "review", "second"));
        Assert.Equal("first", File.ReadAllText(path));
        Assert.Equal("other", Find("other").Text);
    }

    [Fact]
    public void A_change_keeps_the_kind_of_the_file_and_its_line_ends()
    {
        var windows = Write(@"in\a.txt", "one\r\ntwo");
        var other = Write("b.md", "one\ntwo");

        Assert.Null(Files.Change(Find("a"), "a", "one\rthree"));
        Assert.Null(Files.Change(Find("b"), "b", "one\rthree"));

        Assert.Equal("one\r\nthree", File.ReadAllText(windows));
        Assert.Equal("one\nthree", File.ReadAllText(other));
    }

    [Theory]
    [InlineData("better")]
    [InlineData("A")]
    public void A_prompt_can_get_another_name(string name)
    {
        Write("a.md", "text");

        Assert.Null(Files.Change(Find("a"), name, "new"));

        Assert.Equal([name + ".md"], Directory.GetFiles(_folder).Select(Path.GetFileName));
        Assert.Equal("new", Find(name).Text);
    }

    [Fact]
    public void A_change_by_another_program_is_not_overwritten()
    {
        var path = Write("a.md", "first");
        var before = Find("a");
        File.WriteAllText(path, "by an editor");

        Assert.Contains("Another program", Files.Change(before, "a", "mine"));
        Assert.Equal("by an editor", File.ReadAllText(path));
    }

    [Fact]
    public void A_prompt_that_is_gone_does_not_come_back_by_itself()
    {
        var path = Write("a.md");
        var before = Find("a");
        File.Delete(path);

        Assert.Contains("gone", Files.Change(before, "a", "mine"));
    }

    [Fact]
    public void Half_an_emoji_is_refused_and_leaves_the_old_text()
    {
        var path = Write("a.md", "first");

        Assert.Contains("can't be saved", Files.Change(Find("a"), "b", "x\ud83d"));
        Assert.Equal("first", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void When_an_editor_keeps_the_file_closed_nothing_changes_and_it_works_later()
    {
        var path = Write("a.md", "first");
        var before = Find("a");

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Contains("can't be saved", Files.Change(before, "b", "second"));
            Assert.Contains("can't be saved", Files.Change(before, "a", "second"));
        }

        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.Equal("first", File.ReadAllText(path));
        Assert.Null(Files.Change(before, "b", "second"));
    }

    private Prompt Find(string name) => Files.Read().SelectMany(group => group.Prompts).Single(prompt => prompt.Name == name);

    private string Write(string name, string text = "text")
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
