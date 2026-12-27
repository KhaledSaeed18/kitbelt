using Kitbelt.Core;
using Kitbelt.Tools.StatusCodes;

namespace Kitbelt.Tools.Tests;

public class StatusCodesToolTests
{
    [Fact]
    public void Every_code_is_there_once_and_in_order()
    {
        var sections = StatusCodesTool.Tool.Read(new Dictionary<string, string>());
        var codes = sections.SelectMany(section => section.Rows).Select(row => row.Numbers[0]).ToArray();

        Assert.Equal(codes.Distinct(), codes);
        Assert.All(sections, section => Assert.Single(section.Rows.Select(row => row.Numbers[0] / 100).Distinct()));
        Assert.All(sections, section => Assert.Equal(section.Rows.OrderBy(row => row.Numbers[0]), section.Rows));
        Assert.Equal("404 Not Found", Assert.IsType<CopyAction>(sections.SelectMany(section => section.Rows).Single(row => row.Numbers[0] == 404).Main).Text);
    }
}
