using System.Diagnostics;
using Kitbelt.Core;
using Kitbelt.Tools.Calculate;

namespace Kitbelt.Tools.Tests;

public class CalculatorToolTests
{
    [Theory]
    [InlineData("(1200 - 15%) / 12", "85")]
    [InlineData("0.1 + 0.2", "0.3")]
    [InlineData("1/3*3", "1")]
    [InlineData("1/3", "0.333333333333333")]
    [InlineData("2 + 3 * 4", "14")]
    [InlineData("10 - 2 - 3", "5")]
    [InlineData("-2^2", "-4")]
    [InlineData("2^-1", "0.5")]
    [InlineData("2**3**2", "512")]
    [InlineData("2^128", "340282366920938463463374607431768211456")]
    [InlineData("0xff + 1", "256")]
    [InlineData("0b101 + 0o17 + 1_000", "1020")]
    [InlineData("1.5e3 + 2E-1", "1500.2")]
    [InlineData("10k * 12", "120000")]
    [InlineData("10 % 3", "1")]
    [InlineData("-10 mod 3", "-1")]
    [InlineData("3 x 4 × 5 ÷ 2 − 1", "29")]
    [InlineData("2(3 + 4)", "14")]
    [InlineData("2 pi", "6.28318530717959")]
    [InlineData("12 * 3 =", "36")]
    [InlineData("sqrt(16) + abs(-2)", "6")]
    [InlineData("sqrt(2)", "1.4142135623731")]
    [InlineData("27^(1/3)", "3")]
    [InlineData("log10(1000) + log2(1024) + ln(1)", "13")]
    [InlineData("round(2.5) + floor(-1.5) + ceil(1.1)", "3")]
    [InlineData("1e-30 * 3", "3e-30")]
    public void Calculates(string sum, string result) => Assert.Equal(result, Run(sum).Text);

    [Theory]
    [InlineData("15% of 80", "12")]
    [InlineData("100 + 15%", "115")]
    [InlineData("100 - 10% - 10%", "81")]
    [InlineData("80 * 15%", "12")]
    [InlineData("10% + 5%", "15%")]
    [InlineData("30 / 120 in %", "25")]
    [InlineData("200 MB + 50%", "300 MB")]
    [InlineData("20% of 50 + 10%", "11")]
    [InlineData("20% -5%", "15%")]
    public void Takes_a_percentage_as_people_mean_it(string sum, string result) => Assert.Equal(result, Run(sum).Text);

    [Theory]
    [InlineData("1.5 GB in MB", "1500")]
    [InlineData("1 KiB in B", "1024")]
    [InlineData("8 mb in Mbit", "64")]
    [InlineData("24 px in rem", "1.5")]
    [InlineData("12 pt in px", "16")]
    [InlineData("90 min in h", "1.5")]
    [InlineData("5 ft 11 in in cm", "180.34")]
    [InlineData("10 cm in in", "3.93700787401575")]
    [InlineData("1 in to mm", "25.4")]
    [InlineData("1 lb in g", "453.59237")]
    [InlineData("20 °C in F", "68")]
    [InlineData("-40 F in C", "-40")]
    [InlineData("0 K in celsius", "-273.15")]
    [InlineData("36 km/h in m/s", "10")]
    public void Converts(string sum, string result) => Assert.Equal(result, Run(sum).Text);

    [Theory]
    [InlineData("1.5 GB + 300 MB", "1.8 GB")]
    [InlineData("1 h 30 min + 45 min", "2.25 h")]
    [InlineData("10 GB / 500 MB", "20")]
    [InlineData("5 GB / 100 Mbit/s", "400 s")]
    [InlineData("90 km / 1.5 h", "60 km/h")]
    [InlineData("3 m * 4 m", "12 m²")]
    [InlineData("(2 + 3) kg * 2", "10 kg")]
    [InlineData("round(3.6 h)", "4 h")]
    [InlineData("12 in", "12 in")]
    public void Keeps_the_unit(string sum, string result) => Assert.Equal(result, Run(sum).Text);

    [Theory]
    [InlineData("1,000 + 1", "1001", "Read 1,000 as 1000")]
    [InlineData("1,5 + 1", "2.5", "Read 1,5 as 1.5")]
    [InlineData("0,125 * 2", "0.25", "Read 0,125 as 0.125")]
    [InlineData("1.000 + 1", "2", "Read 1.000 as 1")]
    [InlineData("1.234 + 1", "2.234", null)]
    [InlineData("1,000.50 * 2", "2001", null)]
    [InlineData("1.000,50 * 2", "2001", null)]
    [InlineData("1.000.000 / 4", "250000", null)]
    [InlineData("1'000 + 1", "1001", null)]
    [InlineData("1\u202F000 + 1", "1001", null)]
    public void Says_how_it_read_a_number(string sum, string result, string? note)
    {
        Assert.Equal(result, Run(sum).Text);
        Assert.Equal(note, Run(sum).Note);
    }

    [Theory]
    [InlineData("1.5 GB in MB", "1430.51 MiB")]
    [InlineData("1 GiB", "1.07 GB")]
    [InlineData("400 s", "6 min 40 s")]
    [InlineData("36 h", "1 d 12 h")]
    [InlineData("2 h", null)]
    [InlineData("24 px in rem", "1 rem is 16 px")]
    [InlineData("1 / 3", "Rounded")]
    [InlineData("1 / 4", null)]
    public void Says_it_in_another_way(string sum, string? note) => Assert.Equal(note, Run(sum).Note);

    [Fact]
    public void Adds_up_the_lines_above()
    {
        var result = Run("# this month\nRent: 800\nFood: 12.50 * 4\n\nsum\nsum / 2\nDiscount: -10%\nTotal: total\n");

        Assert.Equal("\n800\n50\n\n850\n425\n-10%\n765", result.Text);
        Assert.Equal("6 results", result.Note);
        Assert.Equal("0", Run("sum").Text);
    }

    [Fact]
    public void Only_the_total_needs_lines_that_fit_together()
    {
        Assert.Equal("1 GB\n3 min", Run("1 GB\n3 min").Text);
        Assert.Equal(new TextProblem("GB and min can't be added up.", 11), Run("1 GB\n3 min\nsum").Problem);
    }

    [Theory]
    [InlineData("12 +", "Something is missing at the end.", 4)]
    [InlineData("* 3", "A number is missing here.", 0)]
    [InlineData("3 4", "A sign such as + is missing here.", 2)]
    [InlineData("(1 + 2", "This bracket is never closed.", 0)]
    [InlineData("1 + 2)", "This bracket was never opened.", 5)]
    [InlineData("1 / 0", "Nothing can be divided by 0.", 2)]
    [InlineData("0^-1", "Nothing can be divided by 0.", 1)]
    [InlineData("10 % 0", "Nothing can be divided by 0.", 3)]
    [InlineData("sqrt(-1)", "This has no result.", 0)]
    [InlineData("ln(0)", "The result is too long to calculate with.", 0)]
    [InlineData("sqrt 4", "Put the number in brackets, such as sqrt(2).", 5)]
    [InlineData("5 GB + 300", "One has the unit GB, and the other has none.", 5)]
    [InlineData("5 GB in min", "GB can't be shown in min.", 8)]
    [InlineData("5 in MB", "A number without a unit can't be shown in MB.", 5)]
    [InlineData("20 °C + 5", "Temperatures can only be converted, as in 20 °C in °F.", 6)]
    [InlineData("3 $", "\"$\" can't be in a sum.", 2)]
    [InlineData("1.2.3.4", "1.2.3.4 isn't a number.", 0)]
    [InlineData("0x + 1", "The digits after 0x are missing.", 0)]
    [InlineData("0b12", "\"2\" can't be in a number that starts with 0b.", 3)]
    [InlineData("2 apples", "\"apples\" isn't a unit or a word that Kitbelt can calculate with.", 2)]
    public void Says_what_is_wrong_and_where(string sum, string message, int position)
    {
        Assert.Equal(new TextProblem(message, position), Run(sum).Problem);

        // The place is counted from the start of the text, also behind a name.
        Assert.Equal(new TextProblem(message, position + 9), Run("1\nRent:  " + sum).Problem);
    }

    [Theory]
    [InlineData("9^9^9")]
    [InlineData("9^9^9^9")]
    [InlineData("2^(2^40)")]
    [InlineData("1e999999999999")]
    [InlineData("0.5^100000")]
    [InlineData("m*", 200, "m")]
    [InlineData("(", 5000, "1")]
    [InlineData("-", 5000, "1")]
    [InlineData("2^", 4000, "2")]
    [InlineData("9^2000*", 1200, "1")]
    [InlineData("1", 50_000, "")]
    public void Neither_hangs_nor_ends_with_too_much(string sum, int times = 1, string end = "")
    {
        var watch = Stopwatch.StartNew();
        var result = Run(string.Concat(Enumerable.Repeat(sum, times)) + end);

        Assert.NotNull(result.Problem);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"It took {watch.Elapsed}.");
    }

    [Theory]
    [InlineData("15% of 80")]
    [InlineData("1200/12 + 1")]
    [InlineData("1.5 GB in MB")]
    [InlineData("24px in rem")]
    [InlineData("3*4")]
    [InlineData("12 / 4")]
    [InlineData("Rent: 800\nFood: 50\nsum")]
    public void Is_offered_for_a_sum(string text) => Assert.True(CalculatorTool.Tool.Fits!(text));

    [Theory]
    [InlineData("")]
    [InlineData("3000")]
    [InlineData("2026-12-27")]
    [InlineData("27/12/2026")]
    [InlineData("2026-12-27T10:30:00+01:00")]
    [InlineData("+49 30 1234567")]
    [InlineData("030-1234567")]
    [InlineData("192.168.0.1")]
    [InlineData("127.0.0.1:3000")]
    [InlineData("1.2.3-4")]
    [InlineData("#ff8800")]
    [InlineData("100%")]
    [InlineData("24px")]
    [InlineData("a + b")]
    [InlineData("SGVsbG8+/w==")]
    [InlineData("0190163d-8694-739b-aea5-966c26f8ad91")]
    [InlineData("{ \"a\": 1 + 2 }")]
    public void Is_not_offered_for_anything_else(string text) => Assert.False(CalculatorTool.Tool.Fits!(text));

    private static TextResult Run(string text) =>
        CalculatorTool.Tool.Run(new(text, "", CalculatorTool.Tool.Options.ToDictionary(option => option.Id, option => option.Choices[0])));
}
