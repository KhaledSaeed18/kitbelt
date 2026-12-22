using Kitbelt.Core;
using Kitbelt.Tools.Json;

namespace Kitbelt.Tools.Tests;

public class JsonToolTests
{
    [Fact]
    public void Formats_with_two_spaces_at_first() => Assert.Equal(
        """
        {
          "name": "Ada",
          "tags": [
            "a",
            1
          ],
          "none": {},
          "empty": []
        }
        """.ReplaceLineEndings("\n"),
        Format("""{"name":"Ada","tags":["a",1],"none":{ },"empty":[ ]}"""));

    [Theory]
    [InlineData("4 spaces", "[\n    1\n]")]
    [InlineData("Tabs", "[\n\t1\n]")]
    [InlineData("One line", "[1]")]
    public void Uses_the_chosen_indent(string indent, string expected) =>
        Assert.Equal(expected, Format("[ 1 ]", indent: indent));

    [Theory]
    [InlineData("12345678901234567890.1234567890")]
    [InlineData("1.0")]
    [InlineData("1E400")]
    [InlineData("\"caf\\u00e9 \\ud83d\\ude00 \\/ é 😀 <b> +\"")]
    [InlineData("\"\\ud83d\"")]
    [InlineData("null")]
    public void Never_changes_a_value(string value) => Assert.Equal(value, Format(value));

    [Fact]
    public void Keeps_a_name_that_is_there_twice() =>
        Assert.Equal("""{"a":1,"a":2}""", Format("""{"a": 1, "a": 2}""", indent: "One line"));

    [Fact]
    public void Sorts_names_on_every_level() => Assert.Equal(
        """{"a":[{"x":2,"y":1}],"B":1,"c":2}""",
        Format("""{"c":2,"B":1,"a":[{"y":1,"x":2}]}""", indent: "One line", order: "Sort from A to Z"));

    [Theory]
    [InlineData("")]
    [InlineData("$.a")]
    public void Explains_that_a_comment_alone_is_no_json(string path) =>
        Assert.Contains("only a comment", Run("// nothing yet", path).Problem?.Message);

    [Fact]
    public void Keeps_comments_where_they_are()
    {
        var text = """
            // top
            {
              // above
              "a": 1, // behind
              "b": [
                /* inside */
              ],
              "c": 2 // last
              // end
            }
            // bottom
            """.ReplaceLineEndings("\n");

        var result = Run(text);

        Assert.Equal(text, result.Text);
        Assert.Contains("comments", result.Note);
    }

    [Fact]
    public void Keeps_a_comment_with_its_entry_when_sorting() => Assert.Equal(
        "{\n  \"a\": 2, // two\n  \"b\": 1 // one\n}",
        Format("{\n\"b\": 1, // one\n\"a\": 2 // two\n}", order: "Sort from A to Z"));

    [Fact]
    public void Leaves_comments_out_on_one_line() =>
        Assert.Equal("""{"a":[1]}""", Format("{ // x\n\"a\": [1 /* y */] // z\n}", indent: "One line"));

    [Fact]
    public void Says_when_json_is_valid() => Assert.Equal("Valid JSON", Run("[1, 2]").Note);

    [Fact]
    public void Repairs_an_extra_comma_and_says_so()
    {
        var result = Run("[1, 2, ]");

        Assert.Equal("[\n  1,\n  2\n]", result.Text);
        Assert.Contains("comma", result.Note);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n ")]
    public void Says_nothing_about_an_empty_input(string text) => Assert.Equal(TextResult.Empty, Run(text));

    [Fact]
    public void Reads_a_file_that_starts_with_a_byte_order_mark() => Assert.Equal("[]", Format("\uFEFF[]"));

    // The position of the mistake is marked with a ^ in front of it.
    [Theory]
    [InlineData("{\"a\": 1 ^\"b\": 2}", "comma is missing")]
    [InlineData("{\n  \"a\": 1\n  ^\"b\": 2\n}", "comma is missing")]
    [InlineData("{\"a\": \"x\" ^\"b\": 2}", "comma is missing")]
    [InlineData("[1 ^2]", "comma is missing")]
    [InlineData("[{} ^{}]", "comma is missing")]
    [InlineData("{\"a\" ^1}", "colon is missing")]
    [InlineData("{\"a\": ^}", "value is missing")]
    [InlineData("[1, ^, 2]", "comma too many")]
    [InlineData("[^, 2]", "comma too many")]
    [InlineData("{\"a\": ^undefined}", "undefined isn't a JSON value")]
    [InlineData("{\"a\": ^nul}", "nul isn't a JSON value")]
    [InlineData("[^True]", "True isn't a JSON value")]
    [InlineData("{^name: 1}", "name isn't a JSON value")]
    [InlineData("{^'a': 1}", "Single quotes")]
    [InlineData("{\"é\": ^“a”}", "Curly quotes")]
    [InlineData("{\"a\": [1, 2^}", "doesn't fit the [")]
    [InlineData("^{\"a\": 1", "{ is never closed")]
    [InlineData("{\"a\": ^[1, 2", "[ is never closed")]
    [InlineData("{\"a\": ^\"b", "never closed with a \"")]
    [InlineData("{\"a\": ^\"b\n}", "isn't closed with a \" on the same line")]
    [InlineData("[\"a^\tb\"]", "escaped")]
    [InlineData("[\"C:^\\dir\"]", "\\d isn't an escape")]
    [InlineData("{} ^{}", "ends before this")]
    [InlineData("1 ^2", "ends before this")]
    [InlineData("[0^1]", "This isn't a number")]
    [InlineData("-^-x", "This isn't a number")]
    [InlineData("[^+1]", "This isn't a number")]
    [InlineData("[^.5]", "This isn't a number")]
    [InlineData("2026^-12-20", "This isn't a number")]
    [InlineData("^hello", "hello isn't a JSON value")]
    public void Explains_a_mistake_and_where_it_is(string marked, string expected)
    {
        var position = marked.IndexOf('^');
        var result = Run(marked.Remove(position, 1));

        Assert.NotNull(result.Problem);
        Assert.Contains(expected, result.Problem.Message);
        Assert.Equal(position, result.Problem.Position);
        Assert.DoesNotContain("LineNumber", result.Problem.Message);
        Assert.Empty(result.Text);
    }

    [Fact]
    public void Reads_very_deep_json() => Assert.Null(Run(new string('[', 900) + new string(']', 900)).Problem);

    [Fact]
    public void Survives_json_that_is_too_deep()
    {
        var problem = Run(new string('[', 100_000) + new string(']', 100_000)).Problem;

        Assert.StartsWith("There are more than 1,000 brackets", problem?.Message);
        Assert.Equal(1000, problem?.Position);
    }

    [Fact]
    public void Gives_a_single_value_for_a_path_to_one() =>
        Assert.Equal("\"Ada\"", Run("""{"users":[{"name":"Ada"}]}""", "$.users[0].name").Text);

    [Fact]
    public void Gives_a_list_for_any_other_path()
    {
        var result = Run("""{"users":[{"name":"Ada"},{"name":"Bo"}]}""", "$..name");

        Assert.Equal("[\n  \"Ada\",\n  \"Bo\"\n]", result.Text);
        Assert.Equal("2 found", result.Note);
    }

    [Fact]
    public void Says_when_nothing_is_found() => Assert.Equal("Nothing found", Run("{}", "$.name").Note);

    [Fact]
    public void Says_what_is_wrong_with_a_path()
    {
        var problem = Run("{}", " users[").Problem;

        Assert.Equal(7, problem?.Position);
        Assert.True(problem?.InField);
    }

    private static string Format(string text, string indent = "2 spaces", string order = "Keep their order")
    {
        var result = Run(text, "", indent, order);
        Assert.Null(result.Problem);
        return result.Text;
    }

    [Theory]
    [InlineData("2 spaces", "{\n  \"a\": 1\n}\n[\n  2\n]")]
    [InlineData("One line", "{\"a\":1}\n[2]")]
    public void Formats_json_lines(string indent, string expected)
    {
        var result = Run("{\"a\": 1}\n\n[2]\n", indent: indent);

        Assert.Equal(expected, result.Text);
        Assert.Equal("JSON Lines, 2 values", result.Note);
    }

    [Fact]
    public void Searches_json_lines_as_one_list() =>
        Assert.Equal("[2]", Run("{\"a\": 1}\n{\"a\": 2}", "$[?@.a > 1].a", indent: "One line").Text);

    [Fact]
    public void Shows_the_broken_line_of_json_lines() =>
        Assert.Equal(15, Run("{\"a\": 1}\n{\"a\": }").Problem?.Position);

    [Fact]
    public void Answers_no_when_a_path_finds_nothing()
    {
        Assert.True(Run("{}", "$.a").IsNo);
        Assert.False(Run("""{"a":null}""", "$.a").IsNo);
    }

    private static TextResult Run(
        string text, string path = "", string indent = "2 spaces", string order = "Keep their order") =>
        JsonTool.Tool.Run(new(text, path, new Dictionary<string, string> { ["indent"] = indent, ["order"] = order }));
}
