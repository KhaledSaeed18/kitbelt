using Kitbelt.Tools.Csv;

namespace Kitbelt.Tools.Tests;

public class JsonCsvToolTests
{
    private const string People = """[{"name": "Ann", "home": {"city": "Oslo"}, "tags": ["a", 1]}, {"age": 30, "name": "Bo \"B\"; x, y"}]""";

    [Fact]
    public void Turns_objects_into_rows()
    {
        var ran = JsonCsvTool.Tool.With(People);

        Assert.Equal("name,home.city,tags,age\nAnn,Oslo,\"[\"\"a\"\",1]\",\n\"Bo \"\"B\"\"; x, y\",,,30", ran.Text);
        Assert.Equal("2 rows, 4 columns", ran.Note);
    }

    [Theory]
    [InlineData("CSV with semi", "a;b\n1,5;2")]
    [InlineData("Tabs", "a\tb\n1,5\t2")]
    [InlineData("Markdown", "| a   | b   |\n| --- | --- |\n| 1,5 | 2   |")]
    public void Writes_other_tables(string make, string result)
    {
        Assert.Equal(result, JsonCsvTool.Tool.With("""{"a": "1,5", "b": 2}""", ("make", make)).Text);
        Assert.Equal(result, JsonCsvTool.Tool.With("a;b\r\n1,5;2\r\n", ("make", make)).Text);
    }

    [Fact]
    public void Markdown_keeps_a_cell_in_its_place() => Assert.Equal(
        "| a         |\n| --------- |\n| x\\|y<br>z |",
        JsonCsvTool.Tool.With("""[{"a": "x|y\nz"}]""", ("make", "Markdown")).Text);

    [Theory]
    [InlineData("[[1, 2], [3]]", "1,2\n3,")]
    [InlineData("[1, null, \"x\"]", "value\n1\n\"\"\nx")]
    [InlineData("{\"a\": 1}\n{\"a\": 2}", "a\n1\n2")]
    [InlineData("[{\"a\": {}, \"b\": true, \"c\": 1.50}]", "a,b,c\n{},true,1.50")]
    public void Reads_other_forms_of_json(string json, string table) => Assert.Equal(table, JsonCsvTool.Tool.With(json).Text);

    [Fact]
    public void Turns_a_table_into_json() => Assert.Equal(
        """
        [
          {
            "id": "007",
            "price": 1.50,
            "is new": true,
            "phone": "4915112345678901"
          },
          {
            "id": "12E4",
            "price": "1,5",
            "is new": "",
            "phone": "two\nlines \"q\""
          }
        ]
        """.ReplaceLineEndings("\n"),
        JsonCsvTool.Tool.With("\uFEFFid;price;is new;phone\r\n007;1.50;TRUE;4915112345678901\r\n12E4;1,5;;\"two\nlines \"\"q\"\"\"\r\n").Text);

    [Fact]
    public void Leaves_everything_as_text_when_asked() =>
        Assert.Contains("\"a\": \"1\"", JsonCsvTool.Tool.With("a,b\n1,true", ("values", "Everything")).Text);

    [Theory]
    [InlineData("a,b\n1,2", ',')]
    [InlineData("a;b\n1,5;2,5", ';')]
    [InlineData("a, b\tc\n1\t2", '\t')]
    [InlineData("a|b\n1|2", '|')]
    [InlineData("\"a;b\",c\n1,2", ',')]
    [InlineData("a,b,c\n1", ',')]
    [InlineData("a\n1", ',')]
    public void Sees_what_is_between_the_values(string text, char separator) => Assert.Equal(separator, CsvTable.SeparatorOf(text));

    [Fact]
    public void Gives_every_column_a_name() =>
        Assert.Equal(["a", "column 2", "a 2", "a 3"], CsvTable.Names(new(["a", " ", "a", "a "], 0)));

    [Fact]
    public void Fills_short_rows_and_ignores_empty_ends() =>
        Assert.Equal("a,b\n1,\n2,3", JsonCsvTool.Tool.With("a,b\n1\n\n2,3,,", ("make", "CSV with commas")).Text);

    [Theory]
    [InlineData("a,b\n1,2,3", "This row has 3 values, but the first one has 2.", 4)]
    [InlineData("a,b\n\"1,2", "This quote is never closed.", 4)]
    [InlineData("[1, {\"a\": 1}]", "This has no rows. A table comes from a list of objects or a list of lists.", 0)]
    [InlineData("[]", "This has no rows. A table comes from a list of objects or a list of lists.", 0)]
    [InlineData("[{\"a\" 1}]", "A colon is missing after the name.", 6)]
    public void Says_what_is_wrong(string text, string problem, int position)
    {
        var ran = JsonCsvTool.Tool.With(text);

        Assert.Equal((problem, position), (ran.Problem?.Message, ran.Problem?.Position));
    }

    [Fact]
    public void Gives_the_same_table_back()
    {
        const string table = "a,b\n\" x\",\"1\n2\"\n\"q\"\"\",\"c,d\"";

        Assert.Equal(table, JsonCsvTool.Tool.With(JsonCsvTool.Tool.With(table).Text).Text);
    }

    [Fact]
    public void Is_quick_with_a_large_table()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var table = "a,b,c\n" + string.Concat(Enumerable.Repeat("1,two,\"three\"\n", 100_000));

        Assert.Equal("100,000 rows, 3 columns", JsonCsvTool.Tool.With(table).Note);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"It took {clock.Elapsed}.");
    }
}
