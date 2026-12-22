namespace Kitbelt.Cli.Tests;

public class InputTextTests
{
    [Theory]
    [InlineData("//example.com/share/a.txt")]
    [InlineData("https://example.com/a.json")]
    [InlineData("a text")]
    [InlineData("")]
    [InlineData("a\nb.txt")]
    [InlineData("nul")]
    public void Takes_these_as_texts(string text) => Assert.Null(InputText.FileNamed(text));

    [Theory]
    [InlineData(@"C:\none\a.txt")]
    [InlineData("C:/none/a.txt")]
    [InlineData(@".\none.txt")]
    [InlineData("../none.txt")]
    [InlineData("~/none.txt")]
    public void Takes_these_as_files(string path) => Assert.Throws<InputMistake>(() => InputText.FileNamed(path));

    [Fact]
    public void Says_that_a_folder_is_no_file()
    {
        var folder = Directory.CreateDirectory($"{Guid.NewGuid():N}.json");

        try
        {
            Assert.Contains("is a folder", Assert.Throws<InputMistake>(() => InputText.FileNamed(folder.Name)).Message);
        }
        finally
        {
            folder.Delete();
        }
    }

    [Theory]
    [InlineData("data.json", true)]
    [InlineData("src/data.json", true)]
    [InlineData("https://example.com", false)]
    [InlineData("12.5", false)]
    [InlineData("One sentence. Another.", false)]
    public void Knows_what_looks_like_a_file(string text, bool expected) => Assert.Equal(expected, InputText.MayBeFile(text));

    [Fact]
    public void Refuses_too_much_text()
    {
        var mistake = Assert.Throws<InputMistake>(() => InputText.Read(new Endless(), "The input"));

        Assert.Equal("The input is too large. Kitbelt takes texts of up to 100 MB.", mistake.Message);
    }

    private sealed class Endless : MemoryStream
    {
        public override int Read(Span<byte> buffer)
        {
            buffer.Fill((byte)'a');
            return buffer.Length;
        }
    }
}
