using Kitbelt.Tools.Agents;

namespace Kitbelt.Tools.Tests;

public class WithoutSecretsTests
{
    private const string Hidden = "starts a program";
    private const string Nowhere = "at an address";

    [Theory]
    [InlineData("npx", "starts npx")]
    [InlineData("npx -y some-server --key SECRET-1", "starts npx")]
    [InlineData(@"C:\tools\run.cmd --key SECRET-1", "starts run.cmd")]
    [InlineData("/usr/bin/python3 \"$(git rev-parse --show-toplevel)/SECRET-1.py\"", "starts python3")]
    [InlineData("\"$CLAUDE_PROJECT_DIR\"/.claude/hooks/check.sh SECRET-1", "starts check.sh")]
    [InlineData("${CLAUDE_PROJECT_DIR}/check.sh", "starts check.sh")]
    [InlineData(@"%APPDATA%\npm\server.cmd", "starts server.cmd")]
    [InlineData("  node\tSECRET-1", "starts node")]
    public void Names_only_the_program(string command, string expected) => Assert.Equal(expected, WithoutSecrets.Program(command));

    // Each of these has the secret where a name would be looked for.
    [Theory]
    [InlineData("API_KEY=SECRET-1 npx server")]
    [InlineData("API_KEY=ab/SECRET-1 npx server")]
    [InlineData("API_KEY=\"SECRET-0 SECRET-1\" npx server")]
    [InlineData("$env:API_KEY='SECRET-1'; npx server")]
    [InlineData("\"npx --key SECRET-1\"")]
    [InlineData("\"C:\\tools\\npx --key a\\SECRET-1\"")]
    [InlineData("'/tools/run --key a/SECRET-1' x")]
    [InlineData("\"SECRET-1")]
    [InlineData("https://user:SECRET-1@example.com/SECRET-1")]
    [InlineData("user:SECRET-1")]
    [InlineData("${API_KEY:-SECRET-1}")]
    [InlineData("{env:SECRET-1}")]
    [InlineData("--key=SECRET-1")]
    [InlineData("--SECRET-1")]
    [InlineData("npx;SECRET-1")]
    [InlineData("run@SECRET-1")]
    [InlineData("a/b?key/SECRET-1")]
    [InlineData(@"C:\Program Files\that is not there\SECRET-1.exe")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"C:\")]
    public void Names_no_program_when_it_is_not_sure(string command) => Assert.Equal(Hidden, WithoutSecrets.Program(command));

    [Fact]
    public void Names_a_program_that_is_there_although_its_path_has_spaces()
    {
        var folder = Directory.CreateTempSubdirectory("kitbelt ").FullName;

        try
        {
            var path = Path.Combine(folder, "my server.exe");
            File.WriteAllText(path, "");

            Assert.Equal("starts my server.exe", WithoutSecrets.Program(path));
            Assert.Equal("starts my server.exe", WithoutSecrets.Program($"{path} --key SECRET-1"));
            Assert.Equal("starts my server.exe", WithoutSecrets.Program($"\"{path}\" --key SECRET-1"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("https://mcp.example.com", "at mcp.example.com")]
    [InlineData("https://mcp.example.com/SECRET-1/mcp?key=SECRET-1#SECRET-1", "at mcp.example.com")]
    [InlineData("https://user:SECRET-1@mcp.example.com:8443/mcp", "at mcp.example.com")]
    [InlineData("wss://SECRET-1@mcp.example.com/socket", "at mcp.example.com")]
    [InlineData("https://mcp.example.com/@owner/server", "at mcp.example.com")]
    [InlineData("http://localhost:3000/mcp", "at localhost")]
    [InlineData("http://127.0.0.1:3000/mcp", "at 127.0.0.1")]
    public void Names_only_the_host(string address, string expected) => Assert.Equal(expected, WithoutSecrets.Address(address));

    // A / or a ? in a password makes the start of it look like the host.
    [Theory]
    [InlineData("https://SECRET-1/x@mcp.example.com/mcp")]
    [InlineData("https://SECRET-1?x@mcp.example.com/mcp")]
    [InlineData("https://SECRET-1#x@mcp.example.com/mcp")]
    [InlineData(@"https://SECRET-1\x@mcp.example.com/mcp")]
    [InlineData("https://SECRET-1/@mcp.example.com/mcp")]
    [InlineData("https://user:SECRET-1/x@mcp.example.com/mcp")]
    [InlineData("https://SECRET-1/mcp")]
    [InlineData("https://SECRET-1#mcp.example.com/mcp")]
    [InlineData("https://${SECRET-1}/mcp")]
    [InlineData("{env:SECRET-1}")]
    [InlineData("SECRET-1")]
    [InlineData("file:///c:/SECRET-1")]
    [InlineData("SECRET-1://SECRET-1/")]
    [InlineData("")]
    public void Names_no_host_when_it_is_not_sure(string address) => Assert.Equal(Nowhere, WithoutSecrets.Address(address));

    [Theory]
    [InlineData("Bash", "Bash")]
    [InlineData("Edit|Write", "Edit|Write")]
    [InlineData("^(Edit|Write)$", "^(Edit|Write)$")]
    [InlineData("mcp__github__.*", "mcp__github__.*")]
    [InlineData("Edit, Write", "Edit, Write")]
    [InlineData("*", null)]
    [InlineData("", null)]
    [InlineData("Bash(curl -H SECRET-1)", null)]
    [InlineData("Bash(SECRET-1)", null)]
    [InlineData("curl SECRET-1", null)]
    [InlineData("https://SECRET-1", null)]
    [InlineData("key=SECRET-1", null)]
    public void Shows_only_plain_names_of_tools(string matcher, string? expected) => Assert.Equal(expected, WithoutSecrets.Matcher(matcher));

    [Fact]
    public void Never_lets_a_secret_through_whatever_is_around_it()
    {
        // The first word is the name of the program and the host is shown, so the secret is anywhere but there.
        const string secret = "SECRET-1";
        string[] pieces = [" ", "\"", "'", "/", "\\", "=", ":", "@", "?", "#", "&", ";", "$", "{", "}", "%", "(", ")", "-", "\t", "a", "KEY"];
        var random = new Random(20261222);

        for (var round = 0; round < 200_000; round++)
        {
            string Some() => string.Concat(Enumerable.Range(0, random.Next(5)).Select(_ => pieces[random.Next(pieces.Length)]));

            var command = $"KEY={Some()}{secret}{Some()} npx";
            var argument = $"npx {Some()}{secret}{Some()}";
            var address = $"https://user:{Some()}{secret}{Some()}@mcp.example.com/{Some()}{secret}{Some()}";

            Assert.DoesNotContain(secret, WithoutSecrets.Program(command), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(secret, WithoutSecrets.Program(argument), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(secret, WithoutSecrets.Address(address), StringComparison.OrdinalIgnoreCase);
        }
    }
}
