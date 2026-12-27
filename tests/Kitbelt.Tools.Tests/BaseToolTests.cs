using Kitbelt.Tools.Bases;

namespace Kitbelt.Tools.Tests;

public class BaseToolTests
{
    [Fact]
    public void Shows_a_number_in_every_base() => Assert.Equal(
        """
        Decimal    1,000
        Hex        0x3E8
        Binary     0b11_1110_1000
        Octal      0o1750
        Bits       10
        Character  Ϩ  U+03E8
        """.ReplaceLineEndings("\n"),
        BaseTool.Tool.With("1000").Text);

    [Theory]
    [InlineData("0xFF", "255")]
    [InlineData("ff", "255")]
    [InlineData("#ff", "255")]
    [InlineData("0b1111_1111", "255")]
    [InlineData("0o377", "255")]
    [InlineData("1,000,000", "1,000,000")]
    [InlineData("1 000 000", "1,000,000")]
    [InlineData("0xFFul", "255")]
    [InlineData("42n", "42")]
    [InlineData("007", "7")]
    [InlineData("-0x10", "-16")]
    [InlineData("+5", "5")]
    [InlineData("0", "0")]
    [InlineData("0xFFFFFFFFFFFFFFFFFF", "4,722,366,482,869,645,213,695")]
    public void Reads_what_code_writes(string typed, string number) => Assert.Equal(number, Line(typed, "Decimal"));

    [Theory]
    [InlineData("1010", "Binary", "10")]
    [InlineData("17", "Octal", "15")]
    [InlineData("0b1", "Hex", "177")]
    [InlineData("10", "Hex", "16")]
    public void Reads_it_as_chosen(string typed, string from, string number) => Assert.Equal(number, Line(typed, "Decimal", from));

    [Theory]
    [InlineData("-1", "As 8 bits", "0xFF")]
    [InlineData("-128", "As 8 bits", "0x80")]
    [InlineData("-129", "As 16 bits", "0xFF7F")]
    [InlineData("0xFFFFFFFE", "Signed, 32 bits", "-2")]
    [InlineData("0x80", "Signed, 8 bits", "-128")]
    [InlineData("0x7F", "Signed, 8 bits", null)]
    [InlineData("255", "Signed, 8 bits", null)]
    [InlineData("128512", "Character", "😀  U+1F600")]
    [InlineData("10", "Character", null)]
    public void Tells_what_else_it_can_be(string typed, string name, string? value) => Assert.Equal(value, Line(typed, name));

    [Theory]
    [InlineData("1.5", "This only works with whole numbers.", 0)]
    [InlineData("1\n 0b12", "A binary number only has 0 and 1.", 3)]
    [InlineData("hello", "This isn't a number. Hex has 0 to 9 and A to F.", 0)]
    [InlineData("0x", "This isn't a number. Hex has 0 to 9 and A to F.", 0)]
    public void Says_what_is_wrong(string typed, string problem, int position)
    {
        var ran = BaseTool.Tool.With(typed);

        Assert.Equal((problem, position), (ran.Problem?.Message, ran.Problem?.Position));
    }

    [Fact]
    public void Takes_a_list()
    {
        var ran = BaseTool.Tool.With("1\n\n2\n");

        Assert.Equal("2 numbers", ran.Note);
        Assert.Equal(2, ran.Text.Split("\n\n").Length);
    }

    private static string? Line(string typed, string name, string from = "Decide") =>
        BaseTool.Tool.With(typed, ("from", from)).Text.Split('\n').FirstOrDefault(line => line.StartsWith(name, StringComparison.Ordinal))?[name.Length..].Trim();
}
