using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Kitbelt.Core;
using Kitbelt.Tools.Webhooks;

namespace Kitbelt.Tools.Tests;

public class WebhooksToolTests
{
    [Fact]
    public async Task Catches_what_is_sent_and_sends_it_on_unchanged()
    {
        using var catcher = new RequestCatcher(0, tries: 1);
        using var server = new RequestCatcher(0, tries: 1);
        using var client = new HttpClient();
        var body = "{ \"paid\":  true, \"by\": \"Zoë\" }";

        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://localhost:{catcher.Port}/hook?x=1") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add("X-Signature", "abc");
        using var answer = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var caught = Assert.Single(catcher.Caught());
        Assert.Equal(("POST", "/hook?x=1", "abc", body), (caught.Method, caught.Target, caught["x-signature"], Encoding.UTF8.GetString(caught.Body)));

        Assert.Null(WebhooksTool.SendOn(caught, $"http://localhost:{server.Port}/hook?x=1"));
        var again = Assert.Single(server.Caught());
        Assert.Equal(("POST", "/hook?x=1", "abc", "application/json; charset=utf-8"), (again.Method, again.Target, again["X-Signature"], again["Content-Type"]));
        Assert.Equal(caught.Body, again.Body);
        Assert.Equal($"localhost:{server.Port}", again["Host"]);

        server.Status = 500;
        Assert.StartsWith("Your server answered 500", WebhooksTool.SendOn(caught, $"localhost:{server.Port}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Takes_a_body_in_pieces_and_cuts_one_that_is_too_large()
    {
        using var catcher = new RequestCatcher(0, tries: 1);
        using var client = new HttpClient();

        using var pieces = new HttpRequestMessage(HttpMethod.Put, $"http://localhost:{catcher.Port}/") { Content = new StringContent(new string('a', 100_000)) };
        pieces.Headers.TransferEncodingChunked = true;
        pieces.Headers.ExpectContinue = true;
        (await client.SendAsync(pieces)).Dispose();
        Assert.Equal(100_000, catcher.Caught()[0].Body.Length);

        using var large = new ByteArrayContent(new byte[RequestCatcher.MostBytes + 1]);
        large.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        catcher.Status = 204;
        using var answer = await client.PostAsync(new Uri($"http://localhost:{catcher.Port}/"), large);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        Assert.True(catcher.Caught()[0].IsCut);
        Assert.NotNull(WebhooksTool.SendOn(catcher.Caught()[0], "localhost:1"));
        catcher.Forget(null);
        Assert.Empty(catcher.Caught());
    }

    [Fact]
    public void Shows_the_address_and_what_came()
    {
        var time = new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);
        CaughtRequest request = new(1, time, "POST", "/hook", [new("Content-Type", "application/json")], "{\"a\":1}"u8.ToArray(), IsCut: false);

        Assert.Equal("Off", Assert.Single(WebhooksTool.List(null, [], time)).Rows[0].Name);

        var sections = WebhooksTool.List(4567, [request], time);
        Assert.Equal("http://localhost:4567", sections[0].Rows[0].Name);
        Assert.Equal(("POST /hook", "{ \"a\": 1 }"), (sections[1].Rows[0].Name, sections[1].Rows[0].Detail));
        Assert.Equal("POST /hook\nContent-Type: application/json\n\n{\n  \"a\": 1\n}", Assert.IsType<CopyAction>(sections[1].Rows[0].Main).Text);
    }
}
