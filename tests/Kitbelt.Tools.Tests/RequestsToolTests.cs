using System.Net;
using System.Net.Sockets;
using System.Text;
using Kitbelt.Tools.Requests;

namespace Kitbelt.Tools.Tests;

public class RequestsToolTests
{
    [Fact]
    public void Reads_an_address_alone()
    {
        var request = Assert.Single(RequestsTool.Read("example.com/items"));

        Assert.Equal(("GET", "example.com/items", null), (request.Method, request.Address, request.Body));
        Assert.Equal("https://example.com/items", Sender.Compose(request).RequestUri!.ToString());
        Assert.Equal("http://localhost:3000/", Sender.Compose(RequestsTool.Read("localhost:3000")[0]).RequestUri!.ToString());
    }

    [Fact]
    public void Reads_a_file_with_requests_and_variables()
    {
        var requests = RequestsTool.Read("""
            @host = https://example.com
            # a comment

            ### List
            GET {{host}}/items
                ?page=2
                &size=5
            Accept: application/json

            ### 
            # @name create
            post {{host}}/items HTTP/1.1
            Content-Type: application/json
            // not a header

            {
              "name": "Shoe #1"
            }
            """);

        Assert.Equal(["List: GET https://example.com/items?page=2&size=5", "create: POST https://example.com/items"],
            requests.Select(request => $"{request.Name}: {request.Method} {request.Address}"));
        Assert.Equal("application/json", requests[0]["accept"]);
        Assert.Equal("{\n  \"name\": \"Shoe #1\"\n}", requests[1].Body);

        Assert.Equal("create", RequestsTool.Choose(requests, "2").Name);
        Assert.Equal("List", RequestsTool.Choose(requests, "list").Name);
        Assert.Contains("List, create", Assert.Throws<RequestMistake>(() => RequestsTool.Choose(requests, "")).Message, StringComparison.Ordinal);
        Assert.True(Assert.Throws<RequestMistake>(() => RequestsTool.Choose(requests, "3")).InField);
    }

    [Fact]
    public void Says_where_a_file_has_a_mistake()
    {
        Assert.Equal(21, Assert.Throws<RequestMistake>(() => RequestsTool.Read("GET example.com\n\n###\n{{who}}")).Position);
        Assert.Equal(16, Assert.Throws<RequestMistake>(() => RequestsTool.Read("GET example.com\nno header")).Position);
    }

    [Theory]
    [InlineData("curl https://example.com", "GET https://example.com  ")]
    [InlineData("curl -sSL -X put 'https://example.com/a b' -H 'X-One: 1' -d 'it'\\''s'", "PUT https://example.com/a b X-One=1;Content-Type=application/x-www-form-urlencoded it's")]
    [InlineData("curl \"https://example.com\" \\\n  -H \"A: \\\"b\\\"\" --data-raw $'{\"a\":\"\\u0021\\n\"}'", "POST https://example.com A=\"b\";Content-Type=application/x-www-form-urlencoded {\"a\":\"!\n\"}")]
    [InlineData("curl -G example.com -d a=1 --data-urlencode 'b=x y'", "GET example.com?a=1&b=x%20y  ")]
    [InlineData("curl example.com --json '{}' | jq .", "POST example.com Content-Type=application/json;Accept=application/json {}")]
    [InlineData("curl -u me:pass example.com -I", "HEAD example.com Authorization=Basic bWU6cGFzcw== ")]
    // What Chrome writes for the command line of Windows.
    [InlineData("curl ^\"https://example.com/?a=1^&b=2^\" ^\r\n  -H ^\"accept: */*^\" ^\r\n  --data-raw ^\"^{^\\^\"a^\\^\":1^}^\"",
        "POST https://example.com/?a=1&b=2 accept=*/*;Content-Type=application/x-www-form-urlencoded {\"a\":1}")]
    public void Reads_a_cURL_command(string command, string expected)
    {
        var request = Assert.Single(RequestsTool.Read(command));

        Assert.Equal(expected, $"{request.Method} {request.Address} {string.Join(';', request.Headers.Select(header => $"{header.Key}={header.Value}"))} {request.Body}");
    }

    [Theory]
    [InlineData("curl 'https://example.com", "has no end")]
    [InlineData("curl -d @file.json example.com", "in a file")]
    [InlineData("curl -X", "missing")]
    [InlineData("curl --unknown example.com", "--unknown")]
    public void Says_what_it_cant_read_in_a_command(string command, string part) =>
        Assert.Contains(part, Assert.Throws<RequestMistake>(() => RequestsTool.Read(command)).Message, StringComparison.Ordinal);

    [Fact]
    public async Task Sends_what_is_written_and_shows_the_answer()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var port = ((IPEndPoint)server.LocalEndpoint).Port;

        var got = Task.Run(async () =>
        {
            using var client = await server.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            var buffer = new byte[4096];
            var text = "";

            while (!text.EndsWith("{\"a\":1}", StringComparison.Ordinal) && await stream.ReadAsync(buffer) is > 0 and var read)
            {
                text += Encoding.UTF8.GetString(buffer, 0, read);
            }

            await stream.WriteAsync(Encoding.UTF8.GetBytes("HTTP/1.1 422 Nope\r\nContent-Type: application/json\r\nX-Two: 1\r\nX-Two: 2\r\nContent-Length: 13\r\n\r\n{\"ok\": false}"));
            return text;
        });

        var result = RequestsTool.Tool.With($"PATCH localhost:{port}/x?y=1\nCookie: a=b\nContent-Length: 99\n\n{{\"a\":1}}", "");
        var sent = await got;

        Assert.StartsWith("PATCH /x?y=1 HTTP/1.1\r\n", sent, StringComparison.Ordinal);
        Assert.Contains("Cookie: a=b\r\n", sent, StringComparison.Ordinal);
        Assert.Contains("Content-Type: application/json\r\n", sent, StringComparison.Ordinal);
        Assert.Contains("Content-Length: 7\r\n", sent, StringComparison.Ordinal);
        Assert.StartsWith("HTTP/1.1 422 Nope\n", result.Text, StringComparison.Ordinal);
        Assert.Contains("X-Two: 1\nX-Two: 2\n", result.Text, StringComparison.Ordinal);
        Assert.EndsWith("\n\n{\n  \"ok\": false\n}", result.Text, StringComparison.Ordinal);
        Assert.True(result.IsNo);
        Assert.StartsWith("422, ", result.Note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://example.com", false)]
    [InlineData("### One\nGET https://example.com\n", false)]
    [InlineData("@host = a.com\n### One\nGET https://{{host}}\n", false)]
    [InlineData("GET https://example.com\n\n### Two\nGET https://example.com/2", true)]
    public void Asks_for_a_name_only_with_several_requests(string text, bool asks) => Assert.Equal(asks, RequestsTool.Tool.Field!.IsFor!(text));

    [Fact]
    public void Says_that_no_server_runs()
    {
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();

        Assert.Contains($"port {port} of this PC", RequestsTool.Tool.With($"localhost:{port}").Problem!.Message, StringComparison.Ordinal);
    }
}
