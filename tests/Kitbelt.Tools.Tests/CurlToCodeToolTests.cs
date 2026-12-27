using Kitbelt.Tools.Code;

namespace Kitbelt.Tools.Tests;

public class CurlToCodeToolTests
{
    private const string Post = """curl -X POST https://api.example.com/orders -H "Content-Type: application/json" -H "Authorization: Bearer x" -d '{"name": "Tea", "ok": true, "none": null}'""";

    [Fact]
    public void Writes_javascript()
    {
        var code = Code(Post, "JavaScript");

        Assert.Contains("await fetch(\"https://api.example.com/orders\", {", code);
        Assert.Contains("method: \"POST\",", code);
        Assert.Contains("\"Authorization\": \"Bearer x\",", code);
        Assert.Contains("JSON.stringify({", code);
    }

    [Fact]
    public void Writes_python()
    {
        var code = Code(Post, "Python");

        Assert.Contains("\"ok\": True", code);
        Assert.Contains("\"none\": None", code);
        Assert.DoesNotContain("Content-Type", code);
    }

    [Theory]
    [InlineData("C#", "new HttpMethod(\"POST\")")]
    [InlineData("Dart", "Uri.parse('https://api.example.com/orders')")]
    [InlineData(".http", "POST https://api.example.com/orders\nContent-Type: application/json\nAuthorization: Bearer x\n\n{")]
    public void Writes_the_others(string language, string part) => Assert.Contains(part, Code(Post, CurlToCodeTool.Tool.Options[0].Choices.First(choice => choice.Contains(language))));

    [Fact]
    public void Is_short_for_a_simple_one() =>
        Assert.StartsWith("const response = await fetch(\"https://example.com\");\n", Code("curl https://example.com", "JavaScript"));

    [Theory]
    [InlineData("curl https://example.com", true)]
    [InlineData("curl localhost:3000", true)]
    [InlineData("curl to python", false)]
    public void Knows_a_command_when_it_is_copied(string text, bool isOne) => Assert.Equal(isOne, CurlToCodeTool.Tool.Fits!(text));

    [Fact]
    public void Wants_a_curl_command() => Assert.NotNull(CurlToCodeTool.Tool.With("wget https://example.com").Problem);

    private static string Code(string command, string language)
    {
        var result = CurlToCodeTool.Tool.With(command, ("language", language));

        Assert.Null(result.Problem);
        return result.Text;
    }
}
