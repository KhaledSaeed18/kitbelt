using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools;

namespace Kitbelt.Cli.Tests;

public sealed class TextRunTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("kitbelt-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Gives_the_same_result_as_the_tool_of_the_app()
    {
        const string text = "{\"b\":[1.0,\"é\"],\"a\":null}";

        Assert.All(ToolList.All.OfType<TextTool>().Where(tool => tool.SecondInputHint is null && tool.Field?.Id != "pattern"), tool =>
        {
            var options = tool.Options.ToDictionary(option => option.Id, option => option.Choices[0]);
            var expected = tool.Run(new TextInput(text, "", options));
            var ran = Ran.With(tool.Command, text);

            Assert.Equal(expected.Text.Length == 0 ? "" : expected.Text + "\n", ran.Output);
            Assert.Equal(expected.Problem is null ? 0 : 1, ran.Code);
        });
    }

    [Theory]
    [InlineData("json", "[1]", "[1]", "--indent", "one")]
    [InlineData("url", "a+b", "a b", "--spaces=+")]
    [InlineData("url", "--a", "--", "--a")]
    [InlineData("dates", "-86400", "-86400", "--form", "unix")]
    [InlineData("regex", "b", "abc", "--pattern", "b", "--show", "only")]
    [InlineData("regex", "axc", "abc", "--pattern", "s/b/x/")]
    [InlineData("json", "2", """{"a":2}""", "--PATH", "$.a")]
    public void Takes_a_text_and_options(string tool, string output, params string[] typed) =>
        Assert.Equal(new Ran(0, output + "\n", ""), Ran.With([tool, .. typed]));

    [Theory]
    [InlineData("a b\n", "a%20b")]
    [InlineData("a b\r\n", "a%20b")]
    [InlineData("a b", "a%20b")]
    [InlineData("a\r\nb\n\n", "a%0Ab%0A")]
    [InlineData("\uFEFFé日😀", "%C3%A9%E6%97%A5%F0%9F%98%80")]
    public void Takes_a_pipe_without_its_last_line_break(string pipe, string output) =>
        Assert.Equal(new Ran(0, output + "\n", ""), Ran.Piped(pipe, "url"));

    [Fact]
    public void Reads_a_file_when_there_is_one()
    {
        Assert.Equal("[1]\n", Ran.With("json", Write("data ü.json", "[1]"u8), "--indent", "one").Output);
        Assert.Equal("[2]\n", Ran.With("json", Write("utf16.json", [0xFF, 0xFE, .. Encoding.Unicode.GetBytes("[2]")]), "--indent", "one").Output);
        Assert.Equal("[3]\n", Ran.With("json", Write("mark.json", [0xEF, 0xBB, 0xBF, .. "[3]"u8]), "--indent", "one").Output);
    }

    [Fact]
    public void Reads_a_log_with_colors_that_is_still_written()
    {
        var path = Write("app.log", "\u001b[31merror\u001b[0m\n"u8);
        using var writing = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);

        Assert.Equal("1:6       error\n", Ran.With("regex", path, "--pattern", "error").Output);
    }

    [Fact]
    public void Says_when_a_file_is_missing()
    {
        var missing = Path.Combine(_folder, "none.json");

        Assert.Equal(new Ran(1, "", $"kitbelt json: There is no file {missing}. If it is meant as a text, use a pipe.\n"), Ran.With("json", missing));
        Assert.Contains("is a folder", Ran.With("json", _folder).Notes);
        Assert.Contains("There is no file nothing-here.json", Ran.With("json", "nothing-here.json").Notes);
        Assert.Contains("There is no file nothing-here.iso", Ran.With("hash", "nothing-here.iso").Notes);
        Assert.Empty(Ran.With("url", "example.com").Notes);
    }

    [Fact]
    public void Says_when_something_is_not_text()
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0, 1];

        Assert.Equal(new Ran(1, "", "kitbelt json: The input isn't text, but a PNG image.\n"), Ran.Command(["json"], png));
        Assert.Equal("kitbelt json: a.bin isn't text in UTF-8 or UTF-16.\n", Ran.With("json", Write("a.bin", [0xC3, 0x28])).Notes);
    }

    [Fact]
    public void Hashes_exactly_the_bytes_of_a_file_or_a_pipe()
    {
        byte[] bytes = [0xFF, 0, (byte)'\r', (byte)'\n'];
        var expected = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)) + "\n";

        Assert.Equal(expected, Ran.Command(["hash", "--show", "sha256"], bytes).Output);
        Assert.Equal(expected, Ran.With("hash", Write("a.bin", bytes), "--show", "sha256").Output);
        Assert.Contains("e3b0c44298fc1c149afbf4c8996fb924", Ran.With("hash", "").Output);
    }

    [Fact]
    public void Says_no_when_a_hash_does_not_match()
    {
        var sum = Write("a.sha256", "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824  a.txt\r\n"u8);

        Assert.Equal(0, Ran.With("hash", "hello", "--with", sum).Code);
        Assert.Equal(1, Ran.With("hash", "hallo", "--with", sum).Code);
        Assert.Equal("kitbelt hash: Matches none\n", Ran.With("hash", "hallo", "--with", sum).Notes);
    }

    [Fact]
    public void Takes_a_key_from_its_file()
    {
        const string token = "eyJhbGciOiJIUzI1NiJ9.e30.";
        var data = Encoding.ASCII.GetBytes(token[..^1]);
        var signature = System.Buffers.Text.Base64Url.EncodeToString(System.Security.Cryptography.HMACSHA256.HashData("my secret"u8, data));

        Assert.Equal(0, Ran.With("jwt", token + signature, "--key", Write("key", "my secret\n"u8)).Code);
        Assert.Equal(0, Ran.With("jwt", token + signature, "--key", "my secret").Code);
        Assert.Equal(1, Ran.With("jwt", token + signature, "--key", "other").Code);
        Assert.Equal(0, Ran.With("jwt", token + signature).Code);
    }

    [Fact]
    public void Compares_files_and_what_comes_from_the_pipe()
    {
        var file = Write("a.txt", "a\r\nb\r\n"u8);

        Assert.Equal(0, Ran.Piped("a\nb\n", "compare", file).Code);
        Assert.Equal(0, Ran.Piped("a\nb\n", "compare", "-", file).Code);
        Assert.Contains("+ c", Ran.Piped("a\nc\n", "compare", file).Output);
        Assert.Contains("- c", Ran.Piped("a\nc\n", "compare", "-", file).Output);
        // An editor that left out the last line break made a difference.
        Assert.Equal(1, Ran.Piped("a\nb", "compare", file).Code);
        Assert.Equal(1, Ran.Piped("", "compare", file).Code);
        Assert.Equal(2, Ran.Piped("a", "compare", "-", "-").Code);
    }

    [Fact]
    public void Makes_an_id_without_reading_the_pipe()
    {
        Assert.Matches("^[0-9a-f-]{36}\n$", Ran.With("uuid").Output);
        Assert.Matches("^[0-9a-f-]{36}\n$", Ran.Piped("the rest of a script", "uuid").Output);
        Assert.Equal(3, Ran.With("uuid", "3").Output.Count(letter => letter == '\n'));
        Assert.Contains("version 4", Ran.Piped("6f7c1d2e-1a2b-4c3d-8e4f-5a6b7c8d9e0f\n", "uuid", "-").Output);
    }

    [Fact]
    public void Puts_mistakes_and_notes_apart_from_the_result()
    {
        var broken = Ran.Piped("[1\n,,]", "json");

        Assert.Equal((1, ""), (broken.Code, broken.Output));
        Assert.StartsWith("kitbelt json: Line 2, character ", broken.Notes);
        Assert.Equal("kitbelt json: Valid JSON\n", Ran.Command(["json", "[]"], showsNotes: true).Notes);
        Assert.Empty(Ran.With("json", "[]").Notes);
        Assert.StartsWith("kitbelt regex: Pattern, character 1: ", Ran.With("regex", "a", "--pattern", "(a").Notes);
        Assert.Equal(new Ran(1, "", "kitbelt regex: Nothing found\n"), Ran.With("regex", "a", "--pattern", "b"));
    }

    [Fact]
    public void An_empty_pipe_gives_an_empty_result() => Assert.Equal(new Ran(0, "", ""), Ran.Piped("", "url"));

    private string Write(string name, ReadOnlySpan<byte> bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
