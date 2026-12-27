using Kitbelt.Core;
using Kitbelt.Tools.Json;
using Kitbelt.Tools.Toml;
using Kitbelt.Tools.Yaml;

namespace Kitbelt.Tools.Tests;

public class JsonYamlToolTests
{
    [Theory]
    [InlineData("""{"a": 1.0, "b": [true, null, 12345678901234567890.10]}""", "a: 1.0\nb:\n  - true\n  - null\n  - 12345678901234567890.10")]
    [InlineData("""[[1, 2], {"a": 1, "b": {"c": 2}}]""", "- - 1\n  - 2\n- a: 1\n  b:\n    c: 2")]
    [InlineData("""{"empty": {}, "none": []}""", "empty: {}\nnone: []")]
    [InlineData("""{"text": "one\ntwo\n\nthree\n"}""", "text: |\n  one\n  two\n\n  three\n")]
    [InlineData("""{"text": "one\ntwo"}""", "text: |-\n  one\n  two")]
    [InlineData("""{"a": 1, "b": 2, "a": 3}""", "b: 2\na: 3")]
    [InlineData("\"hello\"", "hello")]
    public void Turns_json_into_yaml(string json, string yaml) => Assert.Equal(yaml, Convert(json).Text);

    [Theory]
    [InlineData("yes")]
    [InlineData("No")]
    [InlineData("null")]
    [InlineData("1.0")]
    [InlineData("0x1F")]
    [InlineData("2026-12-20")]
    [InlineData("12:30:45")]
    [InlineData("1_000")]
    [InlineData("- item")]
    [InlineData("key: value")]
    [InlineData("a #comment")]
    [InlineData("ends:")]
    [InlineData(" space")]
    [InlineData("")]
    [InlineData("<<")]
    [InlineData(".inf")]
    public void Quotes_a_text_that_yaml_would_misread(string text) =>
        Assert.Equal($"a: \"{text}\"", Convert($$"""{"a": "{{text}}"}""").Text);

    [Theory]
    [InlineData("0x8000000000000000", "9223372036854775808")]
    [InlineData("0xFFFFFFFFFFFFFFFFFF", "4722366482869645213695")]
    [InlineData("0o7777777777777777777777777", "37778931862957161709567")]
    public void Reads_large_hex_and_octal_numbers(string number, string expected) =>
        Assert.Equal(expected, YamlScalar.Read(number).Written);

    [Theory]
    [InlineData("0x")]
    [InlineData("0o")]
    public void Keeps_a_far_too_long_number_as_a_text(string start)
    {
        var number = start + new string('7', 1_000_000);
        var item = YamlScalar.Read(number);

        Assert.Equal(JsonKind.Text, item.Kind);
        Assert.Equal(number, item.Text);
    }

    [Theory]
    [InlineData("hello world")]
    [InlineData("https://example.com/a?b=c#d")]
    [InlineData("C:/code/shop")]
    [InlineData("it's 5 o'clock")]
    [InlineData("v1.2.3")]
    [InlineData("grüße 😀")]
    public void Leaves_an_ordinary_text_without_quotes(string text) =>
        Assert.Equal($"a: {text}", Convert($$"""{"a": "{{text}}"}""").Text);

    [Theory]
    [InlineData("a: 1\nb: [x, 2.50]", """{"a":1,"b":["x",2.50]}""")]
    [InlineData("- yes\n- True\n- ~\n-\n- 0x1F\n- 0o17\n- +7\n- .5\n- 1e3\n- .inf", """["yes",true,null,null,31,15,7,0.5,1e3,".inf"]""")]
    [InlineData("a: '1'\nb: !!str 2\nc: 2026-12-20", """{"a":"1","b":"2","c":"2026-12-20"}""")]
    [InlineData("text: >\n  one\n  two\nmore: |\n  one\n  two", """{"text":"one two\n","more":"one\ntwo"}""")]
    [InlineData("1: a\ntrue: b", """{"1":"a","true":"b"}""")]
    [InlineData("{a: 1, 'b': 2}", """{"a":1,"b":2}""")]
    [InlineData("a: \"tab\\t \\\" \\\\\"", """{"a":"tab\t \" \\"}""")]
    [InlineData("a: &x {b: 1}\nc: *x", """{"a":{"b":1},"c":{"b":1}}""")]
    [InlineData("\uFEFFa: 1\nb: 2", """{"a":1,"b":2}""")]
    public void Turns_yaml_into_json(string yaml, string json) => Assert.Equal(json, OneLine(Convert(yaml).Text));

    [Fact]
    public void Takes_over_what_is_merged()
    {
        const string yaml = """
            base: &base {image: node, port: 1}
            other: &other {port: 2, tag: x}
            web:
              <<: [*base, *other]
              image: own
            """;

        Assert.EndsWith(""""web":{"port":1,"tag":"x","image":"own"}}"""", OneLine(Convert(yaml).Text));
    }

    [Theory]
    [InlineData("a = 1", """{"a":1}""")]
    [InlineData("a = 1.0\nb = \"x\"\nc = true", """{"a":1.0,"b":"x","c":true}""")]
    [InlineData("# hi\n[package]\nname = \"kit\"\n\n[package.more]\nlist = [1, 2]", """{"package":{"name":"kit","more":{"list":[1,2]}}}""")]
    [InlineData("[[bin]]\nname = \"a\"\n[[bin]]\nname = \"b\"", """{"bin":[{"name":"a"},{"name":"b"}]}""")]
    [InlineData("day = 2026-12-27\ntime = 07:32:00", """{"day":"2026-12-27","time":"07:32:00"}""")]
    public void Turns_toml_into_json(string toml, string json) => Assert.Equal(json, OneLine(Convert(toml).Text));

    [Theory]
    [InlineData("""{"a": 1, "b": "x", "c": [1, 2]}""", "a = 1\nb = \"x\"\nc = [1, 2]")]
    [InlineData("""{"t": {"x": 1}, "a": 1}""", "a = 1\n\n[t]\nx = 1")]
    [InlineData("""{"a": {"b": {"c": 1}}}""", "[a.b]\nc = 1")]
    [InlineData("""{"bin": [{"n": 1}, {"n": 2}]}""", "[[bin]]\nn = 1\n\n[[bin]]\nn = 2")]
    [InlineData("""{"two words": "C:\\x", "q": "a\"b"}""", "\"two words\" = 'C:\\x'\nq = \"a\\\"b\"")]
    [InlineData("""{"m": [{"x": 1}, 2]}""", "m = [{ x = 1 }, 2]")]
    [InlineData("""{"n": 123456789012345678901}""", "n = \"123456789012345678901\"")]
    [InlineData("""{"t": "one\ntwo"}""", "t = \"\"\"\none\ntwo\"\"\"")]
    public void Turns_json_into_toml(string json, string toml) => Assert.Equal(toml, Convert(json, ("make", "TOML")).Text);

    [Theory]
    [InlineData("a: 1\nb:\n  c: x", "TOML", "a = 1\n\n[b]\nc = \"x\"")]
    [InlineData("a = 1\n\n[b]\nc = \"x\"", "YAML", "a: 1\nb:\n  c: x")]
    public void Turns_yaml_and_toml_into_each_other(string input, string make, string expected) => Assert.Equal(expected, Convert(input, ("make", make)).Text);

    [Fact]
    public void Leaves_out_what_toml_does_not_have()
    {
        var result = Convert("""{"a": null, "b": 1}""", ("make", "TOML"));

        Assert.Equal(("b = 1", "Values that are null left out"), (result.Text, result.Note));
        Assert.Equal(0, Convert("[1]", ("make", "TOML")).Problem?.Position);
    }

    [Fact]
    public void Says_where_toml_is_wrong()
    {
        var problem = Convert("a = 1\nb = [1, 2\nc = 3").Problem!;

        Assert.InRange(problem.Position, 6, 21);
        Assert.StartsWith("This isn't TOML.", problem.Message);
    }

    [Theory]
    [InlineData("a = 1")]
    [InlineData("[tool]\nname = \"x\"")]
    public void Knows_toml_when_it_is_copied(string text) => Assert.True(JsonYamlTool.Tool.Fits!(text));

    [Theory]
    [InlineData("NAME=value")]
    [InlineData("const a = b;")]
    [InlineData("url: https://x.com/?a=1")]
    public void Takes_nothing_else_for_toml(string text) => Assert.DoesNotContain("TOML", Convert(text).Note ?? "");

    [Fact]
    public void Gives_a_list_for_several_documents()
    {
        var result = Convert("a: 1\n---\nb: 2\n");

        Assert.Equal("""[{"a":1},{"b":2}]""", OneLine(result.Text));
        Assert.Equal("2 documents, as a list", result.Note);
    }

    [Theory]
    [InlineData("{\"a\": 1}", "JSON to YAML")]
    [InlineData("// hi\n{\"a\": 1}", "Comments left out")]
    [InlineData("a: 1", "YAML to JSON")]
    [InlineData("a = 1", "TOML to JSON")]
    [InlineData("a = 1 # hi", "Comments left out")]
    [InlineData("a: 1 # hi", "Comments left out")]
    [InlineData("a: !Ref x", "Tags left out")]
    [InlineData("a: !Ref x # hi", "Comments, tags left out")]
    [InlineData("a: 'b # c'", "YAML to JSON")]
    public void Says_what_it_did(string input, string note) => Assert.Equal(note, Convert(input).Note);

    [Theory]
    [InlineData("{\"a\": 1 \"b\": 2}", 8, "A comma is missing before this.")]
    [InlineData("[1, 2", null, null)]
    [InlineData("a: 1\n\tb: 2", 5, "YAML doesn't allow tabs at the start of a line. Use spaces.")]
    [InlineData("a: 1\na: 2", 5, "The name \"a\" is already there in the same object.")]
    [InlineData("a: *x", 3, "Nothing above is named &x, or it isn't finished yet.")]
    [InlineData("a: &x [*x]", 7, "Nothing above is named &x, or it isn't finished yet.")]
    [InlineData("? [1, 2]\n: 3", 2, "Names in JSON can only be a text, not a list or an object.")]
    [InlineData("a: b: c", 4, "This colon doesn't fit here. Check the spaces at the start of the line, or put the value in quotes.")]
    [InlineData("a: @x", 3, "A value can't start with @. Put it in quotes.")]
    [InlineData("a: - b", 3, "This can't start here. Put it on a line of its own.")]
    [InlineData("a: ]", 3, "A value is missing before this.")]
    [InlineData("a: | b", null, "After | or >, the text has to start on the next line.")]
    [InlineData("a: [1, 2", 8, "A [ is never closed.")]
    [InlineData("a:\n  - 1\nb", 9, "A colon is missing after the name.")]
    [InlineData("a:\n    b: 1\n  c: 2", 14, "This doesn't fit what is above it. Check the quotes, and the spaces at the start of the line.")]
    [InlineData("\uFEFFa: *x", 4, "Nothing above is named &x, or it isn't finished yet.")]
    public void Explains_a_mistake(string input, int? position, string? message)
    {
        var problem = Convert(input).Problem;

        Assert.NotNull(problem);
        Assert.Equal(position ?? problem.Position, problem.Position);
        Assert.Equal(message ?? problem.Message, problem.Message);
    }

    [Fact]
    public void Refuses_a_few_lines_that_stand_for_billions()
    {
        var yaml = "a0: &a0 [1,1,1,1,1,1,1,1,1,1]\n" + string.Join('\n', Enumerable.Range(1, 12)
            .Select(i => $"a{i}: &a{i} [{string.Join(',', Enumerable.Repeat($"*a{i - 1}", 10))}]"));

        Assert.Contains("far too large", Convert(yaml).Problem?.Message);
    }

    [Fact]
    public void Refuses_endless_levels_without_crashing()
    {
        var repeated = "a0: &a0 [1]\n"
            + string.Join('\n', Enumerable.Range(1, 5000).Select(i => $"a{i}: &a{i} [*a{i - 1}]"));
        var nested = string.Concat(Enumerable.Repeat("[a, ", 5000)) + new string(']', 5000);

        Assert.NotNull(Convert(repeated).Problem);
        Assert.NotNull(Convert(nested).Problem);
    }

    [Fact]
    public void Uses_the_chosen_indent()
    {
        Assert.Equal(
            "a:\n    b:\n        - c: 1\n          d: 2",
            Convert("""{"a":{"b":[{"c":1,"d":2}]}}""", "4 spaces").Text);
        Assert.Equal("{\n    \"a\": 1\n}", Convert("a: 1", "4 spaces").Text);
    }

    [Fact]
    public void Writes_very_long_names()
    {
        var json = $$$"""{"{{{new string('a', 3000)}}}":{"b":1}}""";

        Assert.Equal(json, OneLine(Convert(Convert(json).Text).Text));
    }

    /// <summary>Random JSON has to survive the way to YAML and back, with the same digits and letters.</summary>
    [Fact]
    public void Gives_the_same_json_back()
    {
        var random = new Random(7);

        for (var round = 0; round < 5000; round++)
        {
            var json = Value(JsonSource.Read("[" + RandomJson(random, 3) + "]").Root);
            var yaml = Convert(json, round % 2 == 0 ? "2 spaces" : "4 spaces").Text;
            var back = Convert(yaml);

            Assert.True(back.Problem is null, $"{json}\n{yaml}\n{back.Problem?.Message}");
            Assert.True(json == Value(JsonSource.Read(back.Text).Root), $"{json}\n{yaml}\n{back.Text}");
        }
    }

    /// <summary>The same for TOML, which has no null and wants names at the start.</summary>
    [Fact]
    public void Gives_the_same_json_back_from_toml()
    {
        var random = new Random(9);

        for (var round = 0; round < 3000; round++)
        {
            var first = Convert($$"""{"x": {{RandomJson(random, 3)}}, "y": {{RandomJson(random, 3)}}}""", ("make", "TOML")).Text;
            // The first time, single values move in front of the tables.
            var second = new TomlWriter().Write(TomlSource.Read(first).Root);
            var third = new TomlWriter().Write(TomlSource.Read(second).Root);

            Assert.Equal(second, third);
        }
    }

    [Theory]
    [InlineData("[{a: 1}, {b: 2}]")]
    [InlineData("{a: [{b: 1}]}")]
    public void Reads_short_yaml_that_looks_like_json(string yaml) => Assert.Equal("YAML to JSON", Convert(yaml).Note);

    [Theory]
    [InlineData("!!str$---/*09:300+1")]
    [InlineData("...\ta---x!!str=={->..")]
    public void Explains_a_mistake_that_the_library_does_not_expect(string yaml)
    {
        var problem = Convert(yaml).Problem;

        Assert.NotNull(problem);
        Assert.InRange(problem.Position, 0, yaml.Length);
    }

    private static string RandomJson(Random random, int depth) =>
        random.Next(depth > 0 ? 6 : 4) switch
        {
            0 or 1 => RandomText(random),
            2 => new[] { "true", "false", "null", "{}", "[]" }[random.Next(5)],
            3 => new[] { "0", "-0", "1.50", "-12.0e+5", "1E400", "98765432109876543210" }[random.Next(6)],
            4 => "[" + string.Join(',', Some(random).Select(_ => RandomJson(random, depth - 1))) + "]",
            _ => "{" + string.Join(',', Some(random).Select(
                i => RandomText(random)[..^1] + new string('k', i) + "\":" + RandomJson(random, depth - 1))) + "}",
        };

    private static IEnumerable<int> Some(Random random) => Enumerable.Range(1, random.Next(1, 4));

    private static string RandomText(Random random)
    {
        string[] parts =
        [
            "a", "b c", " ", "  ", ":", ": ", "#", " #", "-", "- ", "?", "'", "\\\"", "\\\\", "\\n", "\\n\\n", "\\t",
            "\\r", "\\u0001", "{", "}", "[", "]", ",", "&", "*", "!", "|", ">", "%", "@", "`", "1", "0", ".", "+", "e",
            "yes", "null", "~", "---", "...", "<<", "=", "😀", "é", "\u2028", "\u0085", "\uFEFF", "/",
        ];

        return $"\"{string.Concat(Some(random).Skip(1).Append(0).Select(_ => parts[random.Next(parts.Length)]))}\"";
    }

    /// <summary>JSON in which every text is escaped the same way, with one value for each name.</summary>
    private static string Value(JsonItem item) => item.Kind switch
    {
        JsonKind.Text => $"\"{YamlScalar.Escape(item.Text)}\"",
        JsonKind.Array => $"[{string.Join(',', item.Entries.Select(entry => Value(entry.Value)))}]",
        JsonKind.Object => "{" + string.Join(',', item.Entries.AsEnumerable().Reverse().DistinctBy(entry => entry.Name)
            .Reverse().Select(entry => $"\"{YamlScalar.Escape(entry.Name!)}\":{Value(entry.Value)}")) + "}",
        _ => new JsonWriter(indent: null, sort: false).Write(item),
    };

    [Theory]
    [InlineData("""line\nx \ud83d""", "line\nx \\ud83d")]
    [InlineData("""\udE00\t\"\\\/\u0041\ud83d\ude00 \uD83Dx""", "\\udE00\t\"\\/A😀 \\uD83Dx")]
    public void Reads_everything_around_half_an_emoji(string written, string expected) =>
        Assert.Equal(expected, JsonSource.Read($"\"{written}\"").Root.Text);

    private static TextResult Convert(string text, string indent = "2 spaces") => Convert(text, ("indent", indent));

    private static TextResult Convert(string text, params (string Id, string Choice)[] chosen) => JsonYamlTool.Tool.With(text, chosen);

    private static string OneLine(string json) =>
        new JsonWriter(indent: null, sort: false).Write(JsonSource.Read(json));
}
